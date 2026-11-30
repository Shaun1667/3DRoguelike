using System;
using System.Collections.Generic;
using Game.Rules;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game
{
    /// <summary>
    /// E 스킬 미사일 한 발(<see cref="PlayerMissile"/>가 코드로 만든다): 착탄 예정 지점 바닥에 예고 원을 띄우고 곧게 날아가,
    /// 무언가에 닿거나 지점에 이르면 폭발한다. 폭발 반경 안의 맞을 수 있는 대상(적 · 보스)마다 거리에 따라 줄어드는 피해(<see cref="MissileSpec.DamageAt"/>), 쏜 사람은 빼고.
    /// </summary>
    public sealed class MissileProjectile : MonoBehaviour
    {
        private const float HitRadius = 0.25f;
        private const float MaxLife = 6f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Collider[] Overlaps = new Collider[64];
        private static readonly RaycastHit[] Casts = new RaycastHit[16];
        private static Material fallbackMissile;

        private Transform owner;
        private Vector3 target;
        private MissileSpec spec;
        private float damageScale;
        private HumanWeaponTable look;
        private GameObject warning;
        private float bornAt;

        /// <summary>폭발한 순간(자리, 맞힌 대상 수, 준 피해 합) — 확인용.</summary>
        public static event Action<Vector3, int, int> Exploded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Exploded = null;

        public static MissileProjectile Launch(Transform owner, Vector3 start, Vector3 target, MissileSpec spec, float damageScale, HumanWeaponTable look)
        {
            GameObject body = look != null && look.missileModel != null ? Instantiate(look.missileModel) : FallbackBody();
            body.name = "[Missile]";
            body.transform.SetPositionAndRotation(start, Quaternion.LookRotation((target - start).sqrMagnitude > 0.0001f ? target - start : owner.forward));
            var missile = body.AddComponent<MissileProjectile>();
            missile.owner = owner;
            missile.target = target;
            missile.spec = spec;
            missile.damageScale = damageScale;
            missile.look = look;
            missile.bornAt = PlayerTime.Now; // 플레이어가 쏜 것 — 고속화 중에도 원래 빠르기(3-11)
            missile.warning = missile.MakeWarning(target);
            return missile;
        }

        private void Update()
        {
            Vector3 position = transform.position;
            Vector3 toTarget = target - position;
            float step = spec.speed * PlayerTime.Delta;
            float left = toTarget.magnitude;
            if (left <= step || PlayerTime.Now - bornAt > MaxLife)
            {
                Explode(target);
                return;
            }
            Vector3 direction = toTarget / left;
            int count = Physics.SphereCastNonAlloc(position, HitRadius, direction, Casts, step, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (Casts[i].collider.transform.IsChildOf(owner) || Casts[i].collider.transform.IsChildOf(transform)) continue;
                if (Casts[i].distance < nearest) nearest = Casts[i].distance;
            }
            if (nearest < float.MaxValue)
            {
                Explode(position + direction * Mathf.Max(0f, nearest));
                return;
            }
            transform.position = position + direction * step;
            transform.rotation = Quaternion.LookRotation(direction);
        }

        private void Explode(Vector3 point)
        {
            var struck = new HashSet<IDamageable>();
            int total = 0;
            int count = Physics.OverlapSphereNonAlloc(point, spec.radius, Overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider collider = Overlaps[i];
                if (owner != null && collider.transform.IsChildOf(owner)) continue;
                IDamageable damageable = collider.GetComponentInParent<IDamageable>();
                if (damageable == null || !struck.Add(damageable)) continue;
                float distance = Vector3.Distance(point, collider.bounds.ClosestPoint(point));
                int damage = spec.DamageAt(distance, damageScale);
                if (damage <= 0) continue;
                if (damageable is Health health) health.TakeDamage(damage, spec.displayName); else damageable.TakeDamage(damage);
                total += damage;
            }
            Debug.Log($"[MissileProjectile] 폭발 {point} · 맞힘 {struck.Count} · 피해 합 {total}");
            Exploded?.Invoke(point, struck.Count, total);
            ShowExplosion(point);
            if (warning != null) Destroy(warning);
            Destroy(gameObject);
        }

        private GameObject MakeWarning(Vector3 point)
        {
            // 바닥: 아래로 내려가며 맞을 수 있는 대상(적 몸) · 쏜 사람은 건너뛴 첫 바닥
            Vector3 ground = point;
            int count = Physics.RaycastNonAlloc(point + Vector3.up * 0.5f, Vector3.down, Casts, 30f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider collider = Casts[i].collider;
                if (Casts[i].distance >= nearest || collider.transform.IsChildOf(owner) || collider.GetComponentInParent<IDamageable>() != null) continue;
                nearest = Casts[i].distance;
                ground = Casts[i].point;
            }
            GameObject ring = Shape(PrimitiveType.Cylinder, "[MissileWarning]", look != null ? look.warningMaterial : null, look != null ? look.warningColor : new Color(1f, 0.2f, 0.15f));
            ring.transform.position = ground + Vector3.up * 0.03f;
            ring.transform.localScale = new Vector3(spec.radius * 2f, 0.01f, spec.radius * 2f);
            return ring;
        }

        private void ShowExplosion(Vector3 point)
        {
            GameObject ball = Shape(PrimitiveType.Sphere, "[MissileExplosion]", look != null ? look.explosionMaterial : null, look != null ? look.explosionColor : new Color(1f, 0.55f, 0.15f));
            ball.transform.position = point;
            ball.AddComponent<ExplosionFlash>().Play(spec.radius * 2f, look != null ? look.explosionTime : 0.35f);
        }

        private static GameObject Shape(PrimitiveType type, string name, Material material, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Destroy(shape.GetComponent<Collider>());
            shape.name = name;
            var renderer = shape.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (material != null) renderer.sharedMaterial = material;
            else
            {
                renderer.sharedMaterial = Fallback();
                var block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, color);
                renderer.SetPropertyBlock(block);
            }
            return shape;
        }

        /// <summary>모델이 없을 때: 길쭉한 캡슐(앞 = +z).</summary>
        private static GameObject FallbackBody()
        {
            var root = new GameObject();
            GameObject body = Shape(PrimitiveType.Capsule, "Body", null, new Color(0.85f, 0.85f, 0.8f));
            body.transform.SetParent(root.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.18f, 0.35f, 0.18f);
            return root;
        }

        private static Material Fallback()
        {
            if (fallbackMissile == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                fallbackMissile = new Material(shader != null ? shader : Shader.Find("Unlit/Color")) { name = "MissileFallback" };
            }
            return fallbackMissile;
        }

        private void OnDestroy()
        {
            if (warning != null) Destroy(warning);
        }

        /// <summary>폭발 구: 잠깐 커졌다가 사라진다.</summary>
        private sealed class ExplosionFlash : MonoBehaviour
        {
            private float size;
            private float duration;
            private float start;

            public void Play(float diameter, float time)
            {
                size = diameter;
                duration = Mathf.Max(0.05f, time);
                start = PlayerTime.Now;
                transform.localScale = Vector3.one * size * 0.3f;
            }

            private void Update()
            {
                float t = (PlayerTime.Now - start) / duration;
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }
                transform.localScale = Vector3.one * size * Mathf.Lerp(0.3f, 1f, Mathf.Sqrt(t));
            }
        }
    }
}

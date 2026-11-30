using UnityEngine;

namespace Game
{
    /// <summary>
    /// 사격 적(<see cref="Shooter"/>) · E-06 보스의 총알 한 발(3-14). 정한 방향으로 곧장 날아가고, 플레이어 몸 가운데와 거리로 맞았는지 본다(콜라이더 없음 — 까치 깃털과 같은 방식).
    /// 구르기 무적 · 맞은 뒤 무적이면 체력이 줄지 않아 그대로 지나간다(구르기로 피함). 벽 · 엄폐물(체력이 없는 충돌체)에 닿으면 사라진다.
    /// 시간은 <c>Time.deltaTime</c> — Q 고속화(timeScale) 때 같이 느려진다. 쏜 적이 죽어도 날아가던 총알은 그대로 간다.
    /// </summary>
    public sealed class EnemyBullet : MonoBehaviour
    {
        /// <summary>한 발에 필요한 값. 쏘는 쪽이 수치 에셋에서 채운다.</summary>
        public struct Shot
        {
            public Vector3 from;
            public Vector3 direction;
            public float speed;
            public float range;
            public Health target;
            public int damage;
            public float hitRadius;
            /// <summary>플레이어 발밑에서 몸 가운데까지(m).</summary>
            public float targetCenterHeight;
            public string source;
        }

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private Shot shot;
        private float travelled;
        private bool launched;

        /// <summary>맞힌 횟수(확인용, 판 전체).</summary>
        public static int HitCount { get; private set; }
        /// <summary>쏜 횟수(확인용, 판 전체).</summary>
        public static int FiredCount { get; private set; }

        public void Launch(Shot value)
        {
            shot = value;
            shot.direction = value.direction.sqrMagnitude > 0.0001f ? value.direction.normalized : Vector3.forward;
            transform.SetPositionAndRotation(shot.from, Quaternion.LookRotation(shot.direction));
            travelled = 0f;
            launched = true;
            FiredCount++;
        }

        private void Update()
        {
            if (!launched) return;
            float step = shot.speed * Time.deltaTime;
            Vector3 from = transform.position;
            Vector3 to = from + shot.direction * step;

            // 벽 · 엄폐물: 체력이 없는 충돌체(트리거 빼고)에 닿으면 멈춘다
            int count = Physics.RaycastNonAlloc(from, shot.direction, Hits, step, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float wall = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Collider c = Hits[i].collider;
                if (c is CharacterController || c.GetComponentInParent<Health>() != null) continue;
                wall = Mathf.Min(wall, Hits[i].distance);
            }

            Health target = shot.target;
            if (target != null && !target.IsDead && !SafeZone.Protects(target.transform.position))
            {
                Vector3 center = target.transform.position + Vector3.up * shot.targetCenterHeight;
                float along = Mathf.Clamp(Vector3.Dot(center - from, shot.direction), 0f, Mathf.Min(step, wall));
                Vector3 nearest = from + shot.direction * along;
                if ((center - nearest).sqrMagnitude <= shot.hitRadius * shot.hitRadius)
                {
                    int before = target.Current;
                    target.TakeDamage(shot.damage, shot.source);
                    if (target.Current < before)
                    {
                        HitCount++;
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            if (wall < float.PositiveInfinity)
            {
                Destroy(gameObject);
                return;
            }
            transform.position = to;
            travelled += step;
            if (travelled >= shot.range) Destroy(gameObject);
        }

        /// <summary>확인용 셈을 0으로(코드 호출 플레이 앞).</summary>
        public static void ResetCounts()
        {
            HitCount = 0;
            FiredCount = 0;
        }
    }
}

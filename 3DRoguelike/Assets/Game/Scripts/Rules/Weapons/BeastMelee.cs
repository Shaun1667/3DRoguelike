using System;
using System.Collections.Generic;

namespace Game.Rules
{
    /// <summary>Beast 성향이 여는 평타 단계(3-11). 끝에만 추가한다. 순서 = 열리는 순서, 앞 단계 효과는 그대로 쌓인다.</summary>
    public enum BeastStage
    {
        /// <summary>아직 아무 단계도 안 열림(맨손 평타).</summary>
        None,
        /// <summary>평타 공격 속도(동작 · 판정 · 다음 공격까지 간격이 빨라짐).</summary>
        Swift,
        /// <summary>평타 범위(사거리 · 각도 · 이펙트가 커짐).</summary>
        Reach,
        /// <summary>평타 돌진(적이 멀면 앞으로 돌진해 지나간 길의 적을 모두 때림).</summary>
        Dash,
        /// <summary>Q 스킬 고속화(일정 시간 세상이 느려짐).</summary>
        Haste,
    }

    /// <summary>단계 한 줄: 무엇이 · 이름 · Beast 몇 이상 · 열릴 때 알림.</summary>
    [Serializable]
    public struct BeastStageSpec
    {
        public BeastStage stage;
        public string displayName;
        /// <summary>Beast가 이 값 이상이면 열린다.</summary>
        public int beastRequired;
        /// <summary>열리는 순간 화면 알림(비면 "{이름} 열림").</summary>
        public string unlockMessage;

        public string Message => string.IsNullOrEmpty(unlockMessage) ? $"{displayName} 열림" : unlockMessage;
    }

    /// <summary>평타 속도 단계 값. 동작 재생 · 명중 시점 · 잠금(다음 공격까지)이 모두 이 배율로 빨라진다.</summary>
    [Serializable]
    public struct MeleeSwiftSpec
    {
        /// <summary>공격 빠르기 배율(1.4 = 40% 빠름).</summary>
        public float attackSpeed;
    }

    /// <summary>평타 범위 단계 값.</summary>
    [Serializable]
    public struct MeleeReachSpec
    {
        /// <summary>사거리(판정 반경) 배율.</summary>
        public float rangeMultiplier;
        /// <summary>부채꼴 각도에 더하는 값(도). 합은 360을 넘지 않는다.</summary>
        public float angleBonus;
        /// <summary>할퀴기 이펙트 크기 배율.</summary>
        public float effectScaleMultiplier;
    }

    /// <summary>평타 돌진 단계 값. 평타를 누를 때 앞쪽 원뿔 안 가장 가까운 적이 평타 사거리 밖 · triggerRange 안이면 돌진한다.</summary>
    [Serializable]
    public struct MeleeDashSpec
    {
        /// <summary>적이 이 거리(m, 수평) 안이어야 돌진한다.</summary>
        public float triggerRange;
        /// <summary>앞쪽 원뿔 전체 각도(도). 이 안의 적만 돌진 대상.</summary>
        public float coneAngle;
        /// <summary>한 번에 가는 최대 거리(m).</summary>
        public float maxDistance;
        /// <summary>적을 지나쳐 더 가는 거리(m) — 적을 뚫고 지나간다.</summary>
        public float overshoot;
        /// <summary>돌진 빠르기(m/s).</summary>
        public float speed;
        /// <summary>지나간 길을 쓰는 캡슐 반지름(m).</summary>
        public float sweepRadius;
        /// <summary>한 대 피해 = 평타 피해(근접 강화 포함) × 이 값.</summary>
        public float damageMultiplier;
        /// <summary>돌진이 끝난 뒤 움직일 수 없는 시간(초).</summary>
        public float recovery;

        /// <summary>그 거리의 적에게 돌진하나(평타 사거리 밖, 돌진 거리 안).</summary>
        public bool ShouldDash(float targetDistance, float meleeRange) => targetDistance > meleeRange && targetDistance <= triggerRange;

        /// <summary>그 거리의 적에게 돌진할 때 갈 거리(적 뒤로 overshoot만큼, 최대 maxDistance).</summary>
        public float DistanceFor(float targetDistance) => Math.Max(0f, Math.Min(maxDistance, targetDistance + overshoot));

        /// <summary>그 거리를 가는 시간(초).</summary>
        public float DurationFor(float distance) => speed > 0f ? distance / speed : 0f;
    }

    /// <summary>
    /// Q 스킬 고속화 값. 쓰면 duration(플레이어 시간) 동안 플레이어 말고 모든 것의 빠르기가 worldScale이 된다(처음 fadeIn · 끝 fadeOut 동안 부드럽게).
    /// 재사용 대기는 쓴 순간부터 cooldown.
    /// </summary>
    [Serializable]
    public struct HasteSpec
    {
        public string displayName;
        /// <summary>지속(초, 플레이어 기준 — 플레이어는 원래 빠르기라 실제 시간과 같음).</summary>
        public float duration;
        /// <summary>세상 빠르기(0.35 = 적 · 투사체 · 보스가 35%로).</summary>
        public float worldScale;
        /// <summary>재사용 대기(초, 쓴 순간부터).</summary>
        public float cooldown;
        /// <summary>시작할 때 1 → worldScale로 내려가는 시간(초).</summary>
        public float fadeIn;
        /// <summary>끝날 때 worldScale → 1로 돌아오는 시간(초, duration 안).</summary>
        public float fadeOut;
    }

    /// <summary>
    /// Beast 성향 → 평타 단계(엔진 모름, 3-11). 속도 → 범위 → 돌진 → Q 고속화, 단계마다 Beast가 정해진 값 이상이어야 한다.
    /// Human 총 단계(<see cref="HumanWeaponLadder"/>)와 짝. 단계는 Beast에서 늘 다시 계산하므로 판 저장(형식 3)에 담지 않는다.
    /// 근접 강화(보상 · 진화의 근접 피해)는 그대로 곱해진다(피해는 강화 쪽, 여기는 빠르기 · 범위 · 돌진 · 스킬만).
    /// </summary>
    public sealed class BeastMeleeLadder
    {
        static readonly BeastStage[] Order = { BeastStage.Swift, BeastStage.Reach, BeastStage.Dash, BeastStage.Haste };

        readonly BeastStageSpec[] stages;

        public BeastMeleeLadder(IReadOnlyList<BeastStageSpec> stageSpecs, MeleeSwiftSpec swift, MeleeReachSpec reach, MeleeDashSpec dash, HasteSpec haste)
        {
            if (stageSpecs == null) throw new ArgumentNullException(nameof(stageSpecs));
            if (stageSpecs.Count != Order.Length) throw new ArgumentException($"Need {Order.Length} stages (Swift, Reach, Dash, Haste).", nameof(stageSpecs));
            stages = new BeastStageSpec[stageSpecs.Count];
            for (int i = 0; i < stageSpecs.Count; i++)
            {
                BeastStageSpec s = stageSpecs[i];
                if (s.stage != Order[i]) throw new ArgumentException($"Stage {i} must be {Order[i]}.", nameof(stageSpecs));
                if (s.beastRequired < 1) throw new ArgumentOutOfRangeException(nameof(stageSpecs), $"Stage {i} needs Beast 1 or more.");
                if (i > 0 && s.beastRequired <= stages[i - 1].beastRequired) throw new ArgumentException($"Stage {i} must need more Beast than stage {i - 1}.", nameof(stageSpecs));
                if (string.IsNullOrEmpty(s.displayName)) throw new ArgumentException($"Stage {i} has no name.", nameof(stageSpecs));
                stages[i] = s;
            }
            if (swift.attackSpeed < 1f) throw new ArgumentOutOfRangeException(nameof(swift), "Attack speed must be 1 or more.");
            if (reach.rangeMultiplier < 1f || reach.angleBonus < 0f || reach.effectScaleMultiplier <= 0f) throw new ArgumentOutOfRangeException(nameof(reach));
            if (dash.triggerRange <= 0f || dash.coneAngle <= 0f || dash.coneAngle > 360f || dash.maxDistance <= 0f || dash.overshoot < 0f || dash.speed <= 0f
                || dash.sweepRadius <= 0f || dash.damageMultiplier <= 0f || dash.recovery < 0f)
                throw new ArgumentOutOfRangeException(nameof(dash));
            if (haste.duration <= 0f || haste.worldScale <= 0f || haste.worldScale >= 1f || haste.cooldown < haste.duration
                || haste.fadeIn < 0f || haste.fadeOut < 0f || haste.fadeIn + haste.fadeOut > haste.duration)
                throw new ArgumentOutOfRangeException(nameof(haste), "Haste needs 0 < worldScale < 1, cooldown ≥ duration and fades inside the duration.");
            Swift = swift;
            Reach = reach;
            Dash = dash;
            Haste = haste;
        }

        public int Count => stages.Length;
        public BeastStageSpec this[int index] => stages[index];
        public MeleeSwiftSpec Swift { get; }
        public MeleeReachSpec Reach { get; }
        public MeleeDashSpec Dash { get; }
        public HasteSpec Haste { get; }

        /// <summary>그 단계의 줄 번호.</summary>
        public static int IndexOf(BeastStage stage) => Array.IndexOf(Order, stage);

        /// <summary>열린 단계 수(0 = 아무것도, Count = 다 열림).</summary>
        public int StageFor(int beast)
        {
            int count = 0;
            for (int i = 0; i < stages.Length; i++) if (beast >= stages[i].beastRequired) count = i + 1;
            return count;
        }

        /// <summary>그 단계가 열렸나(열린 단계 수 기준 — 디버그 지정도 같은 수로 넘긴다).</summary>
        public static bool Has(int openedStages, BeastStage stage) => stage != BeastStage.None && openedStages > IndexOf(stage);

        /// <summary>공격 빠르기 배율(속도 단계 전이면 1).</summary>
        public float AttackSpeed(int openedStages) => Has(openedStages, BeastStage.Swift) ? Swift.attackSpeed : 1f;

        /// <summary>사거리 배율(범위 단계 전이면 1).</summary>
        public float RangeMultiplier(int openedStages) => Has(openedStages, BeastStage.Reach) ? Reach.rangeMultiplier : 1f;

        /// <summary>각도(도): 기본 + 범위 단계 보너스, 360을 넘지 않음.</summary>
        public float Angle(int openedStages, float baseAngle) => Math.Min(360f, baseAngle + (Has(openedStages, BeastStage.Reach) ? Reach.angleBonus : 0f));

        /// <summary>이펙트 크기 배율.</summary>
        public float EffectScale(int openedStages) => Has(openedStages, BeastStage.Reach) ? Reach.effectScaleMultiplier : 1f;

        /// <summary>다음에 열릴 단계와 남은 Beast. 다 열렸으면 false.</summary>
        public bool TryNext(int openedStages, int beast, out string nextName, out int remaining)
        {
            if (openedStages >= stages.Length)
            {
                nextName = null;
                remaining = 0;
                return false;
            }
            int next = Math.Max(0, openedStages);
            nextName = stages[next].displayName;
            remaining = Math.Max(0, stages[next].beastRequired - beast);
            return true;
        }

        /// <summary>
        /// HUD 한 줄: "평타 가속 · 범위 강화까지 Beast 3". 아무것도 안 열렸으면 "맨손 평타 · 평타 가속까지 Beast 3", 다 열리면 "돌진 할퀴기 · Q 고속화".
        /// </summary>
        public string Describe(int openedStages, int beast)
        {
            string current = openedStages <= 0 ? "맨손 평타" : stages[Math.Min(openedStages, stages.Length) - 1].displayName;
            if (openedStages >= stages.Length) return $"{stages[stages.Length - 2].displayName} · Q {Haste.displayName}";
            if (!TryNext(openedStages, beast, out string next, out int remaining)) return current;
            return remaining > 0 ? $"{current} · {next}까지 Beast {remaining}" : current;
        }
    }

    /// <summary>
    /// 고속화 한 번의 흐름(시계는 화면 쪽이 넘긴다 — 플레이어 시간). 세상 빠르기는 1 → worldScale(fadeIn) → 유지 → 1(마지막 fadeOut).
    /// 재사용 대기는 <see cref="SkillCooldown"/>. 싸우는 중 상태라 판 저장에 넣지 않는다.
    /// </summary>
    public sealed class HasteClock
    {
        double startedAt = double.NegativeInfinity;
        double endsAt = double.NegativeInfinity;
        HasteSpec spec;

        public bool IsActive(double now) => now >= startedAt && now < endsAt;

        /// <summary>남은 지속(초, 0 이상).</summary>
        public float Remaining(double now) => (float)Math.Max(0.0, endsAt - now);

        public void Start(double now, HasteSpec haste)
        {
            if (haste.duration <= 0f) throw new ArgumentOutOfRangeException(nameof(haste));
            spec = haste;
            startedAt = now;
            endsAt = now + haste.duration;
        }

        /// <summary>바로 끝낸다(보스 등장 연출 · 화면이 막을 때). 세상 빠르기는 바로 1.</summary>
        public void Stop() => endsAt = startedAt = double.NegativeInfinity;

        /// <summary>지금 세상 빠르기(1 = 보통). 쓰는 중이 아니면 1.</summary>
        public float WorldScale(double now)
        {
            if (!IsActive(now)) return 1f;
            float t = (float)(now - startedAt);
            float left = (float)(endsAt - now);
            float scale = spec.worldScale;
            if (spec.fadeIn > 0f && t < spec.fadeIn) scale = Lerp(1f, spec.worldScale, Smooth(t / spec.fadeIn));
            if (spec.fadeOut > 0f && left < spec.fadeOut) scale = Math.Max(scale, Lerp(1f, spec.worldScale, Smooth(left / spec.fadeOut)));
            return scale;
        }

        /// <summary>연출 세기(0 = 없음, 1 = 가장 셈): 세상 빠르기가 얼마나 내려갔나.</summary>
        public float EffectWeight(double now)
        {
            if (!IsActive(now) || spec.worldScale >= 1f) return 0f;
            return Clamp01((1f - WorldScale(now)) / (1f - spec.worldScale));
        }

        static float Smooth(float x)
        {
            x = Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    }
}

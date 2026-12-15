using System;
using UnityEngine;

namespace FateRogue.Enemy
{
    /// <summary>
    /// 苔冠守卫的全部可调数值。阶段阈值、招式时间与冷却都集中在这里，便于试玩后只改资产。
    /// 运行时状态（当前阶段、冷却是否就绪、当前招式）全部留在 BossAttackDriver，不写回本资产。
    /// </summary>
    [CreateAssetMenu(menuName = "FateRogue/Boss/苔冠守卫配置", fileName = "BossConfig")]
    public sealed class BossConfig : ScriptableObject
    {
        public const int AttackCount = 6;

        [Header("阶段")]
        [SerializeField, Range(0f, 1f)] private float phaseTwoThreshold = .70f;
        [SerializeField, Range(0f, 1f)] private float phaseThreeThreshold = .35f;
        [SerializeField, Min(0f)] private float phaseShiftDuration = .80f;

        [Header("走位与出手间隔")]
        [SerializeField] private PhaseTuning[] phases =
        {
            new PhaseTuning(2.2f, .90f, 1.20f),
            new PhaseTuning(2.5f, .80f, 1.10f),
            new PhaseTuning(2.9f, .55f, .80f)
        };
        [SerializeField, Min(0f)] private float baseSpacing = 4.2f;
        [SerializeField, Min(0f)] private float closeRange = 3.0f;
        [SerializeField, Min(0f)] private float midRange = 5.0f;
        [SerializeField, Min(0f)] private float meleeLookahead = 6.5f;
        [SerializeField, Min(0f)] private float meleeApproachTimeout = 2.2f;
        [SerializeField, Min(0f)] private float meleeApproachBlock = .75f;
        [SerializeField, Min(0f)] private float sweepStartRange = 2.75f;
        [SerializeField, Min(0f)] private float comboStartRange = 2.65f;
        [SerializeField, Min(0f)] private float chargeMinRange = 2.2f;
        [SerializeField, Min(0f)] private float chargeMaxRange = 6.8f;
        [SerializeField, Min(0f)] private float ringMaxRange = 7.0f;
        [SerializeField, Min(0f)] private float comboGapMin = .35f;
        [SerializeField, Min(0f)] private float comboGapMax = .45f;
        [SerializeField, Min(0f)] private float weaknessMinRecovery = .85f;
        [SerializeField, Min(0f)] private float weaknessRadius = 1.45f;
        [SerializeField, Min(0f)] private float cameraMargin = .06f;

        [Header("枝刃横扫")]
        [SerializeField] private SweepTuning sweep = new SweepTuning();
        [Header("古树坠击")]
        [SerializeField] private SlamTuning slam = new SlamTuning();
        [Header("孢灵扇射")]
        [SerializeField] private FanTuning fan = new FanTuning();
        [Header("根须冲撞")]
        [SerializeField] private ChargeTuning charge = new ChargeTuning();
        [Header("灵火环潮")]
        [SerializeField] private RingTuning ring = new RingTuning();
        [Header("三叠枝刃")]
        [SerializeField] private TripleTuning triple = new TripleTuning();

        private static readonly PhaseTuning FallbackPhase = new PhaseTuning(2.4f, .9f, 1.1f);
        private static readonly SweepTuning FallbackSweep = new SweepTuning();
        private static readonly SlamTuning FallbackSlam = new SlamTuning();
        private static readonly FanTuning FallbackFan = new FanTuning();
        private static readonly ChargeTuning FallbackCharge = new ChargeTuning();
        private static readonly RingTuning FallbackRing = new RingTuning();
        private static readonly TripleTuning FallbackTriple = new TripleTuning();

        public float PhaseTwoThreshold => phaseTwoThreshold;
        public float PhaseThreeThreshold => phaseThreeThreshold;
        public float PhaseShiftDuration => Mathf.Max(0f, phaseShiftDuration);
        public float BaseSpacing => Mathf.Max(0f, baseSpacing);
        public float CloseRange => Mathf.Max(0f, closeRange);
        public float MidRange => Mathf.Max(0f, midRange);
        public float MeleeLookahead => Mathf.Max(0f, meleeLookahead);
        public float MeleeApproachTimeout => Mathf.Max(0f, meleeApproachTimeout);
        public float MeleeApproachBlock => Mathf.Max(0f, meleeApproachBlock);
        public float SweepStartRange => Mathf.Max(0f, sweepStartRange);
        public float ComboStartRange => Mathf.Max(0f, comboStartRange);
        public float ChargeMinRange => Mathf.Max(0f, chargeMinRange);
        public float ChargeMaxRange => Mathf.Max(0f, chargeMaxRange);
        public float RingMaxRange => Mathf.Max(0f, ringMaxRange);
        public float ComboGapMin => Mathf.Max(0f, comboGapMin);
        public float ComboGapMax => Mathf.Max(ComboGapMin, comboGapMax);
        public float WeaknessMinRecovery => Mathf.Max(0f, weaknessMinRecovery);
        public float WeaknessRadius => Mathf.Max(0f, weaknessRadius);
        public float CameraMargin => Mathf.Clamp(cameraMargin, 0f, .45f);

        public SweepTuning Sweep => sweep ?? FallbackSweep;
        public SlamTuning Slam => slam ?? FallbackSlam;
        public FanTuning Fan => fan ?? FallbackFan;
        public ChargeTuning Charge => charge ?? FallbackCharge;
        public RingTuning Ring => ring ?? FallbackRing;
        public TripleTuning Triple => triple ?? FallbackTriple;

        public PhaseTuning Phase(int phase)
        {
            if (phases == null || phases.Length == 0)
                return FallbackPhase;
            int index = Mathf.Clamp(phase - 1, 0, phases.Length - 1);
            return phases[index] ?? FallbackPhase;
        }
    }

    [Serializable]
    public sealed class PhaseTuning
    {
        [SerializeField, Min(0f)] private float moveSpeed = 2.4f;
        [SerializeField, Min(0f)] private float restMin = .9f;
        [SerializeField, Min(0f)] private float restMax = 1.1f;

        public PhaseTuning()
        {
        }

        public PhaseTuning(float speed, float minRest, float maxRest)
        {
            moveSpeed = Mathf.Max(0f, speed);
            restMin = Mathf.Max(0f, minRest);
            restMax = Mathf.Max(restMin, maxRest);
        }

        public float MoveSpeed => moveSpeed;
        public float RestMin => restMin;
        public float RestMax => Mathf.Max(restMin, restMax);
    }

    [Serializable]
    public sealed class SweepTuning
    {
        [SerializeField, Min(0f)] private float damage = 18f;
        [SerializeField, Min(0.01f)] private float windup = .60f;
        [SerializeField, Min(0f)] private float lockTime = .20f;
        [SerializeField, Min(0f)] private float recovery = .70f;
        [SerializeField, Min(0f)] private float cooldown = 2.6f;
        [SerializeField, Min(0f)] private float range = 3f;
        [SerializeField, Range(1f, 360f)] private float angle = 160f;

        public float Damage => damage;
        public float Windup => Mathf.Max(.01f, windup);
        public float LockTime => Mathf.Min(Mathf.Max(0f, lockTime), Windup);
        public float Recovery => Mathf.Max(0f, recovery);
        public float Cooldown => Mathf.Max(0f, cooldown);
        public float Range => Mathf.Max(0f, range);
        public float Angle => Mathf.Clamp(angle, 1f, 360f);
    }

    [Serializable]
    public sealed class SlamTuning
    {
        [SerializeField, Min(0f)] private float damage = 28f;
        [SerializeField, Min(0.01f)] private float windup = 1.10f;
        [SerializeField, Min(0f)] private float lockTime = .30f;
        [SerializeField, Min(0f)] private float recovery = 1.20f;
        [SerializeField, Min(0f)] private float cooldown = 4.2f;
        [SerializeField, Min(0f)] private float radius = 2.4f;

        public float Damage => damage;
        public float Windup => Mathf.Max(.01f, windup);
        public float LockTime => Mathf.Min(Mathf.Max(0f, lockTime), Windup);
        public float Recovery => Mathf.Max(0f, recovery);
        public float Cooldown => Mathf.Max(0f, cooldown);
        public float Radius => Mathf.Max(0f, radius);
    }

    [Serializable]
    public sealed class FanTuning
    {
        [SerializeField, Min(0f)] private float damage = 12f;
        [SerializeField, Min(0.01f)] private float windup = .80f;
        [SerializeField, Min(0f)] private float lockTime = .35f;
        [SerializeField, Min(0f)] private float recovery = .65f;
        [SerializeField, Min(0f)] private float cooldown = 3.6f;
        [SerializeField, Range(1, 12)] private int count = 5;
        [SerializeField, Range(0f, 180f)] private float spreadDegrees = 88f;
        [SerializeField, Min(0f)] private float speed = 8f;
        [SerializeField, Min(0f)] private float range = 9.5f;
        [SerializeField, Min(0f)] private float orbRadius = .22f;
        [SerializeField, Min(0f)] private float height = .86f;

        public float Damage => damage;
        public float Windup => Mathf.Max(.01f, windup);
        public float LockTime => Mathf.Min(Mathf.Max(0f, lockTime), Windup);
        public float Recovery => Mathf.Max(0f, recovery);
        public float Cooldown => Mathf.Max(0f, cooldown);
        public int Count => Mathf.Clamp(count, 1, 12);
        public float SpreadDegrees => Mathf.Clamp(spreadDegrees, 0f, 180f);
        public float Speed => Mathf.Max(0f, speed);
        public float Range => Mathf.Max(0f, range);
        public float OrbRadius => Mathf.Max(0f, orbRadius);
        public float Height => Mathf.Max(0f, height);
    }

    [Serializable]
    public sealed class ChargeTuning
    {
        [SerializeField, Min(0f)] private float damage = 24f;
        [SerializeField, Min(0.01f)] private float windup = .85f;
        [SerializeField, Min(0f)] private float lockTime = .45f;
        [SerializeField, Min(0f)] private float recovery = 1.15f;
        [SerializeField, Min(0f)] private float wallRecovery = 1.45f;
        [SerializeField, Min(0f)] private float cooldown = 5.0f;
        [SerializeField, Min(0f)] private float halfWidth = .70f;
        [SerializeField, Min(0f)] private float distance = 7.0f;
        [SerializeField, Min(0f)] private float speed = 12f;

        public float Damage => damage;
        public float Windup => Mathf.Max(.01f, windup);
        public float LockTime => Mathf.Min(Mathf.Max(0f, lockTime), Windup);
        public float Recovery => Mathf.Max(0f, recovery);
        public float WallRecovery => Mathf.Max(Recovery, wallRecovery);
        public float Cooldown => Mathf.Max(0f, cooldown);
        public float HalfWidth => Mathf.Max(0f, halfWidth);
        public float Distance => Mathf.Max(0f, distance);
        public float Speed => Mathf.Max(0f, speed);
    }

    [Serializable]
    public sealed class RingTuning
    {
        [SerializeField, Min(0f)] private float damage = 14f;
        [SerializeField, Min(0.01f)] private float windup = .95f;
        [SerializeField, Min(0f)] private float lockTime = .30f;
        [SerializeField, Min(0f)] private float recovery = .90f;
        [SerializeField, Min(0f)] private float cooldown = 6.5f;
        [SerializeField, Range(1, 3)] private int groupCount = 3;
        [SerializeField, Range(1, 6)] private int orbsPerGroup = 3;
        [SerializeField, Min(0f)] private float orbSpacingDegrees = 30f;
        [SerializeField, Min(0f)] private float groupSpacingDegrees = 120f;
        [SerializeField, Min(0f)] private float startRadius = 1.2f;
        [SerializeField, Min(0f)] private float maxRadius = 7.5f;
        [SerializeField, Min(0f)] private float speed = 5f;
        [SerializeField, Min(0f)] private float orbRadius = .22f;
        [SerializeField, Min(0f)] private float height = .86f;

        public float Damage => damage;
        public float Windup => Mathf.Max(.01f, windup);
        public float LockTime => Mathf.Min(Mathf.Max(0f, lockTime), Windup);
        public float Recovery => Mathf.Max(0f, recovery);
        public float Cooldown => Mathf.Max(0f, cooldown);
        public int GroupCount => Mathf.Clamp(groupCount, 1, 3);
        public int OrbsPerGroup => Mathf.Clamp(orbsPerGroup, 1, 3);
        public float OrbSpacingDegrees => Mathf.Max(0f, orbSpacingDegrees);
        public float GroupSpacingDegrees => Mathf.Max(0f, groupSpacingDegrees);
        public float StartRadius => Mathf.Max(0f, startRadius);
        public float MaxRadius => Mathf.Max(StartRadius, maxRadius);
        public float Speed => Mathf.Max(0f, speed);
        public float OrbRadius => Mathf.Max(0f, orbRadius);
        public float Height => Mathf.Max(0f, height);
    }

    [Serializable]
    public sealed class TripleTuning
    {
        [SerializeField] private float[] damage = { 14f, 14f, 26f };
        [SerializeField] private float[] windup = { .45f, .40f, .65f };
        [SerializeField] private float[] lockTime = { .15f, .12f, .20f };
        [SerializeField] private float[] recovery = { .25f, .30f, 1.25f };
        [SerializeField] private float[] range = { 2.9f, 2.9f, 3.1f };
        [SerializeField] private float[] angle = { 150f, 150f, 90f };
        [SerializeField, Min(0f)] private float cooldown = 5.5f;

        private static float At(float[] values, int index, float fallback)
        {
            return values != null && index >= 0 && index < values.Length ? values[index] : fallback;
        }

        public float Cooldown => Mathf.Max(0f, cooldown);
        public float DamageAt(int stage) => At(damage, stage, stage == 2 ? 26f : 14f);
        public float WindupAt(int stage) => Mathf.Max(.01f, At(windup, stage, stage == 2 ? .65f : .40f));
        public float LockTimeAt(int stage) => Mathf.Min(Mathf.Max(0f, At(lockTime, stage, .15f)), WindupAt(stage));
        public float RecoveryAt(int stage) => Mathf.Max(0f, At(recovery, stage, stage == 2 ? 1.25f : .30f));
        public float RangeAt(int stage) => Mathf.Max(0f, At(range, stage, 2.9f));
        public float AngleAt(int stage) => Mathf.Clamp(At(angle, stage, 150f), 1f, 360f);
    }
}

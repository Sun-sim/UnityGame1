using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Enemy
{
    /// <summary>
    /// 苔冠守卫的战斗驱动。由 EnemyController 统一 Tick / Clear，不自行实现 Update 循环。
    /// 第一阶段固定展示基础招式，后续阶段按距离、上一招与冷却选择攻击；每次攻击在锁向之后
    /// 不再追踪。所有时间使用缩放时间，时停与顿帧期间不会推进。
    /// </summary>
    public sealed class BossAttackDriver : MonoBehaviour, IEnemyAttackDriver
    {
        private enum State
        {
            Idle,
            Windup,
            Charging,
            Recover,
            ComboPause,
            PhaseShift
        }

        private static readonly BossAttackKind[] PhaseOneCycle =
        {
            BossAttackKind.Sweep,
            BossAttackKind.Slam,
            BossAttackKind.Fan
        };

        [SerializeField] private BossConfig config;
        [SerializeField] private Material warmSignal;
        [SerializeField] private Material sporeSignal;
        [SerializeField] private Material tealSignal;
        [SerializeField] private Material goldSignal;
        [SerializeField] private GameObject orbPrefab;

        private CharacterController body;
        private Health health;
        private EnemyVisual visual;
        private BossTelegraph telegraph;
        private BossProjectileField projectiles;
        private Camera arenaCamera;
        private readonly RaycastHit[] obstacleHits = new RaycastHit[16];
        private readonly double[] nextCastAt = new double[BossConfig.AttackCount];
        private readonly BossAttackKind[] pattern = new BossAttackKind[2];

        private State state;
        private int phase = 1;
        private int patternLength;
        private int patternIndex;
        private int tripleStage;
        private byte phaseOneCursor;
        private bool hasLastAttack;
        private BossAttackKind lastAttackKind;
        private BossAttackKind currentKind;

        private double stateStarted;
        private double idleReadyAt;
        private double comboReadyAt;
        private double planStartedAt;
        private double meleeBlockedUntil;
        private double previousNow;

        private Vector3 heading;
        private Vector3 lockedHeading;
        private Vector3 lockedTarget;
        private bool directionLocked;
        private float windupDuration;
        private float lockDuration;
        private float recoveryDuration;
        private bool recoveryStrong;
        private float chargeDistance;
        private float chargeRemaining;
        private bool touchedTarget;
        private bool wallHit;
        private Transform targetTransform;
        private uint randomState;

        /// <summary>当前阶段，供 HUD 或自动化验证读取。</summary>
        public int CurrentPhase => phase;

        /// <summary>当前正在准备或释放的招式。</summary>
        public BossAttackKind CurrentAttack => currentKind;

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            visual = GetComponentInChildren<EnemyVisual>();
            randomState = (uint)GetInstanceID();
            if (randomState == 0u)
                randomState = 1u;
            for (int index = 0; index < nextCastAt.Length; index++)
                nextCastAt[index] = double.NegativeInfinity;
            telegraph = new BossTelegraph(transform);
            projectiles = new BossProjectileField(transform, orbPrefab, sporeSignal);
            arenaCamera = Camera.main;
            if (!config)
            {
                Debug.LogError("苔冠守卫缺少 BossConfig，BossAttackDriver 已停用。", this);
                enabled = false;
            }
        }

        private void OnDisable()
        {
            Clear();
        }

        public void Clear()
        {
            state = State.Idle;
            patternLength = 0;
            patternIndex = 0;
            tripleStage = 0;
            phaseOneCursor = 0;
            hasLastAttack = false;
            lastAttackKind = default;
            stateStarted = 0d;
            idleReadyAt = 0d;
            comboReadyAt = 0d;
            planStartedAt = 0d;
            meleeBlockedUntil = 0d;
            previousNow = 0d;
            directionLocked = false;
            heading = transform.forward;
            lockedHeading = heading;
            lockedTarget = transform.position;
            chargeDistance = 0f;
            chargeRemaining = 0f;
            touchedTarget = false;
            wallHit = false;
            targetTransform = null;
            if (telegraph != null)
                telegraph.HideAll();
            if (projectiles != null)
                projectiles.Clear();
            if (visual != null && (!health || !health.IsDead))
                visual.ResetPose();
        }

        public void Tick(Transform target, IDamageable receiver, double now, bool beingPushed)
        {
            if (!isActiveAndEnabled)
                return;
            if (health && health.IsDead)
            {
                Clear();
                return;
            }
            if (!target)
            {
                Clear();
                return;
            }

            targetTransform = target;
            if (!arenaCamera)
                arenaCamera = Camera.main;

            float delta = previousNow > 0d ? (float)(now - previousNow) : 0f;
            previousNow = now;
            if (delta < 0f)
                delta = 0f;
            else if (delta > .25f)
                delta = .25f;
            if (telegraph != null)
                telegraph.Advance(delta);

            UpdatePhase(now);
            if (state == State.PhaseShift)
            {
                TickPhaseShift(now);
                return;
            }

            // 已经飞出的弹幕独立推进；结算命中后本帧直接返回，避免继续写被同步清理的状态。
            if (projectiles != null && projectiles.IsActive && projectiles.Advance(target, receiver))
                return;
            if (!target || (health && health.IsDead))
                return;

            Vector3 offset = target.position - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            switch (state)
            {
                case State.Windup:
                    TickWindup(target, receiver, now);
                    break;
                case State.Charging:
                    TickCharging(target, receiver, now);
                    break;
                case State.Recover:
                    TickRecover(target, now);
                    break;
                case State.ComboPause:
                    TickComboPause(target, now, distance);
                    break;
                default:
                    TickIdle(target, now, beingPushed, distance);
                    break;
            }
        }

        private void UpdatePhase(double now)
        {
            if (!config || !health || health.MaxHealth <= 0f)
                return;
            float thresholdTwo = Mathf.Clamp(config.PhaseTwoThreshold, 0f, 1f);
            float thresholdThree = Mathf.Clamp(config.PhaseThreeThreshold, 0f, thresholdTwo);
            float ratio = health.CurrentHealth / health.MaxHealth;
            int desired = ratio <= thresholdThree ? 3 : (ratio <= thresholdTwo ? 2 : 1);
            if (desired > phase)
                BeginPhaseShift(phase + 1, now);
        }

        private void BeginPhaseShift(int nextPhase, double now)
        {
            phase = nextPhase;
            state = State.PhaseShift;
            stateStarted = now;
            patternLength = 0;
            patternIndex = 0;
            tripleStage = 0;
            directionLocked = false;
            chargeDistance = 0f;
            chargeRemaining = 0f;
            wallHit = false;
            if (projectiles != null)
                projectiles.Clear();
            if (telegraph != null)
                telegraph.HideAll();
            if (visual != null)
                visual.ResetPose();
        }

        private void TickPhaseShift(double now)
        {
            float elapsed = (float)(now - stateStarted);
            float duration = config.PhaseShiftDuration;
            if (elapsed >= duration)
            {
                if (telegraph != null)
                    telegraph.HideWeakness();
                state = State.Idle;
                idleReadyAt = now;
                return;
            }
            if (telegraph != null)
            {
                Vector3 center = transform.position + Vector3.up * .06f;
                telegraph.DrawPhaseAura(center, duration > 0f ? elapsed / duration : 1f, goldSignal);
            }
        }

        private void TickIdle(Transform target, double now, bool beingPushed, float distance)
        {
            if (patternLength == 0)
            {
                if (now >= idleReadyAt && !projectiles.IsActive && IsOnScreen())
                {
                    bool selected = phase == 1
                        ? TrySelectPhaseOne(now, distance)
                        : TrySelectAdaptive(now, distance);
                    if (!selected)
                    {
                        MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                        return;
                    }
                }
                if (patternLength == 0)
                {
                    MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                    return;
                }
            }

            BossAttackKind kind = pattern[patternIndex];
            if (now < nextCastAt[(int)kind] || projectiles.IsActive)
            {
                MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                return;
            }
            if (!IsOnScreen())
            {
                AbandonPattern(now, false);
                MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                return;
            }

            if (IsMelee(kind))
            {
                float castRange = StartRange(kind);
                if (distance <= castRange)
                {
                    StartStep(kind, target, now);
                    return;
                }
                if (now < meleeBlockedUntil || distance > config.MeleeLookahead)
                {
                    AbandonPattern(now, false);
                    MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                    return;
                }
                if (now - planStartedAt > config.MeleeApproachTimeout)
                {
                    AbandonPattern(now, true);
                    MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                    return;
                }
                MoveForSpacing(target, castRange * .92f, PhaseSpeed, beingPushed);
                return;
            }

            if (!IsInStepRange(kind, distance))
            {
                AbandonPattern(now, false);
                MoveForSpacing(target, config.BaseSpacing, PhaseSpeed, beingPushed);
                return;
            }
            StartStep(kind, target, now);
        }

        private bool TrySelectPhaseOne(double now, float distance)
        {
            for (int attempt = 0; attempt < PhaseOneCycle.Length; attempt++)
            {
                BossAttackKind kind = PhaseOneCycle[phaseOneCursor];
                phaseOneCursor = (byte)((phaseOneCursor + 1) % PhaseOneCycle.Length);
                if (!IsAllowedInPhase(kind) || now < nextCastAt[(int)kind])
                    continue;
                if (!CanPlanFromDistance(kind, distance, now))
                    continue;
                SetPattern(kind, now);
                return true;
            }
            return false;
        }

        private bool TrySelectAdaptive(double now, float distance)
        {
            // 第一遍避开上一轮的首招；只有其他招都不可用时才允许重复。
            for (int pass = 0; pass < 2; pass++)
            {
                BossAttackKind best = default;
                float bestScore = float.NegativeInfinity;
                for (int index = 0; index < BossConfig.AttackCount; index++)
                {
                    BossAttackKind kind = (BossAttackKind)index;
                    if (!IsAllowedInPhase(kind) || now < nextCastAt[index])
                        continue;
                    if (pass == 0 && hasLastAttack && kind == lastAttackKind)
                        continue;
                    if (!CanPlanFromDistance(kind, distance, now))
                        continue;
                    float score = Score(kind, distance);
                    if (IsMelee(kind) && distance > StartRange(kind))
                        score -= .35f;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = kind;
                    }
                }
                if (float.IsNegativeInfinity(bestScore))
                    continue;
                BossAttackKind second;
                if (TryChooseCombo(best, now, out second))
                    SetPattern(best, second, now);
                else
                    SetPattern(best, now);
                return true;
            }
            return false;
        }

        private float Score(BossAttackKind kind, float distance)
        {
            bool close = distance <= config.CloseRange;
            bool far = distance > config.MidRange;
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return close ? 3.0f : (far ? .2f : 1.0f);
                case BossAttackKind.Slam:
                    return close ? 1.5f : (far ? 3.0f : 2.4f);
                case BossAttackKind.Fan:
                    return close ? 1.3f : (far ? 2.0f : 2.3f);
                case BossAttackKind.Charge:
                    return close ? .6f : (far ? 2.7f : 2.0f);
                case BossAttackKind.Ring:
                    return close ? 1.2f : (far ? 1.5f : 2.2f);
                case BossAttackKind.TripleBough:
                    return close ? 2.8f : (far ? .1f : .9f);
                default:
                    return 0f;
            }
        }

        private bool TryChooseCombo(BossAttackKind primary, double now, out BossAttackKind second)
        {
            second = default;
            if (phase < 2)
                return false;
            BossAttackKind candidate;
            switch (primary)
            {
                case BossAttackKind.Slam:
                    candidate = BossAttackKind.Fan;
                    break;
                case BossAttackKind.Charge:
                    candidate = BossAttackKind.Sweep;
                    break;
                case BossAttackKind.Ring:
                    if (phase < 3)
                        return false;
                    candidate = BossAttackKind.Slam;
                    break;
                case BossAttackKind.Fan:
                    if (phase < 3)
                        return false;
                    candidate = BossAttackKind.Charge;
                    break;
                default:
                    return false;
            }
            if (!IsAllowedInPhase(candidate))
                return false;
            double estimatedReady = now + StepDuration(primary) + config.ComboGapMax;
            if (estimatedReady < nextCastAt[(int)candidate])
                return false;
            second = candidate;
            return true;
        }

        private bool IsAllowedInPhase(BossAttackKind kind)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                case BossAttackKind.Slam:
                case BossAttackKind.Fan:
                    return true;
                case BossAttackKind.Charge:
                case BossAttackKind.TripleBough:
                    return phase >= 2;
                case BossAttackKind.Ring:
                    return phase >= 3;
                default:
                    return false;
            }
        }

        private bool CanPlanFromDistance(BossAttackKind kind, float distance, double now)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                case BossAttackKind.TripleBough:
                    return now >= meleeBlockedUntil && distance <= config.MeleeLookahead;
                case BossAttackKind.Slam:
                    return true;
                case BossAttackKind.Fan:
                    return distance <= config.Fan.Range;
                case BossAttackKind.Charge:
                    return distance >= config.ChargeMinRange && distance <= config.ChargeMaxRange;
                case BossAttackKind.Ring:
                    return distance <= config.RingMaxRange;
                default:
                    return false;
            }
        }

        private bool IsInStepRange(BossAttackKind kind, float distance)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return distance <= config.SweepStartRange;
                case BossAttackKind.TripleBough:
                    return distance <= config.ComboStartRange;
                case BossAttackKind.Slam:
                    return true;
                case BossAttackKind.Fan:
                    return distance <= config.Fan.Range;
                case BossAttackKind.Charge:
                    return distance >= config.ChargeMinRange && distance <= config.ChargeMaxRange;
                case BossAttackKind.Ring:
                    return distance <= config.RingMaxRange;
                default:
                    return false;
            }
        }

        private void SetPattern(BossAttackKind first, double now)
        {
            pattern[0] = first;
            patternLength = 1;
            patternIndex = 0;
            planStartedAt = now;
            lastAttackKind = first;
            hasLastAttack = true;
        }

        private void SetPattern(BossAttackKind first, BossAttackKind second, double now)
        {
            pattern[0] = first;
            pattern[1] = second;
            patternLength = 2;
            patternIndex = 0;
            planStartedAt = now;
            lastAttackKind = first;
            hasLastAttack = true;
        }

        private void AbandonPattern(double now, bool blockMelee)
        {
            patternLength = 0;
            patternIndex = 0;
            tripleStage = 0;
            idleReadyAt = now + .15f;
            if (blockMelee)
                meleeBlockedUntil = now + config.MeleeApproachBlock;
            if (visual != null)
                visual.ResetPose();
        }

        private void BeginRecovery(double now, bool strong)
        {
            state = State.Recover;
            stateStarted = now;
            recoveryStrong = strong;
            recoveryDuration = RecoveryFor(currentKind);
            if (currentKind == BossAttackKind.Charge)
            {
                recoveryDuration = wallHit ? config.Charge.WallRecovery : config.Charge.Recovery;
                recoveryStrong = wallHit;
            }
            if (visual != null)
                visual.ShowRecovery(0f);
        }

        private void TickWindup(Transform target, IDamageable receiver, double now)
        {
            float elapsed = (float)(now - stateStarted);
            if (elapsed >= windupDuration)
            {
                ResolveStep(target, receiver, now);
                return;
            }

            if (!directionLocked)
            {
                Vector3 toTarget = target.position - transform.position;
                toTarget.y = 0f;
                if (currentKind == BossAttackKind.Slam)
                    lockedTarget = new Vector3(target.position.x, transform.position.y, target.position.z);
                if (toTarget.sqrMagnitude > .0001f)
                {
                    heading = toTarget.normalized;
                    transform.rotation = Quaternion.LookRotation(heading);
                }
                if (elapsed >= lockDuration)
                    LockAim(target);
            }

            float progress = Mathf.Clamp01(elapsed / windupDuration);
            if (currentKind == BossAttackKind.Charge)
                chargeDistance = MeasureChargeDistance();
            DrawTelegraph(lockedTarget, progress);
            if (visual != null)
                visual.ShowWindup(progress);
        }

        private void LockAim(Transform target)
        {
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            if (currentKind == BossAttackKind.Slam)
            {
                lockedTarget = new Vector3(target.position.x, transform.position.y, target.position.z);
                Vector3 face = lockedTarget - transform.position;
                face.y = 0f;
                if (face.sqrMagnitude > .0001f)
                {
                    heading = face.normalized;
                    transform.rotation = Quaternion.LookRotation(heading);
                }
            }
            else if (toTarget.sqrMagnitude > .0001f)
            {
                heading = toTarget.normalized;
                transform.rotation = Quaternion.LookRotation(heading);
            }
            lockedHeading = heading;
            directionLocked = true;
            if (currentKind == BossAttackKind.Charge)
                chargeDistance = MeasureChargeDistance();
            if (telegraph != null)
                telegraph.FlashLock();
        }

        private void DrawTelegraph(Vector3 slamTarget, float progress)
        {
            if (telegraph == null || !config)
                return;
            Vector3 origin = transform.position + Vector3.up * .06f;
            Vector3 direction = directionLocked ? lockedHeading : heading;
            switch (currentKind)
            {
                case BossAttackKind.Sweep:
                    telegraph.DrawSweep(origin, direction, config.Sweep.Range, config.Sweep.Angle, progress, warmSignal);
                    break;
                case BossAttackKind.Slam:
                {
                    Vector3 center = new Vector3(slamTarget.x, origin.y, slamTarget.z);
                    telegraph.DrawSlam(center, config.Slam.Radius, progress, warmSignal);
                    break;
                }
                case BossAttackKind.Fan:
                    telegraph.DrawFan(origin, direction, config.Fan.Count, config.Fan.SpreadDegrees, config.Fan.Range, progress, sporeSignal);
                    break;
                case BossAttackKind.Charge:
                    telegraph.DrawCharge(origin, direction, chargeDistance, config.Charge.HalfWidth, progress, tealSignal);
                    break;
                case BossAttackKind.Ring:
                    telegraph.DrawRing(origin, direction, config.Ring.GroupCount, config.Ring.OrbsPerGroup,
                        config.Ring.OrbSpacingDegrees, config.Ring.GroupSpacingDegrees,
                        config.Ring.StartRadius, config.Ring.MaxRadius, progress, sporeSignal);
                    break;
                case BossAttackKind.TripleBough:
                {
                    int stage = Mathf.Clamp(tripleStage, 0, 2);
                    telegraph.DrawSweep(origin, direction, config.Triple.RangeAt(stage), config.Triple.AngleAt(stage), progress, warmSignal);
                    break;
                }
            }
        }

        private void ResolveStep(Transform target, IDamageable receiver, double now)
        {
            if (telegraph != null)
                telegraph.HideAttack();
            switch (currentKind)
            {
                case BossAttackKind.Sweep:
                    if (receiver != null && IsInsideCone(target.position, transform.position, heading, config.Sweep.Range, config.Sweep.Angle))
                        receiver.TryApplyDamage(config.Sweep.Damage);
                    BeginRecovery(now, false);
                    break;
                case BossAttackKind.Slam:
                    if (receiver != null && FlatDistance(lockedTarget, target.position) <= config.Slam.Radius)
                        receiver.TryApplyDamage(config.Slam.Damage);
                    BeginRecovery(now, false);
                    break;
                case BossAttackKind.Fan:
                    LaunchFan();
                    BeginRecovery(now, false);
                    break;
                case BossAttackKind.Charge:
                    StartCharge();
                    break;
                case BossAttackKind.Ring:
                    LaunchRing();
                    BeginRecovery(now, false);
                    break;
                case BossAttackKind.TripleBough:
                {
                    int stage = Mathf.Clamp(tripleStage, 0, 2);
                    if (receiver != null && IsInsideCone(target.position, transform.position, heading,
                            config.Triple.RangeAt(stage), config.Triple.AngleAt(stage)))
                        receiver.TryApplyDamage(config.Triple.DamageAt(stage));
                    BeginRecovery(now, false);
                    break;
                }
            }
        }

        private void StartCharge()
        {
            state = State.Charging;
            directionLocked = true;
            chargeDistance = MeasureChargeDistance();
            chargeRemaining = chargeDistance;
            wallHit = false;
            touchedTarget = false;
            if (visual != null)
                visual.Follow(true);
        }

        private void OnControllerColliderHit(ControllerColliderHit contact)
        {
            if (state != State.Charging || !targetTransform || !contact.transform)
                return;
            if (contact.transform == targetTransform || contact.transform.IsChildOf(targetTransform))
                touchedTarget = true;
        }

        private void TickCharging(Transform target, IDamageable receiver, double now)
        {
            float step = Mathf.Min(chargeRemaining, config.Charge.Speed * Time.deltaTime);
            if (step <= 0f || !body || !body.enabled)
            {
                BeginRecovery(now, wallHit);
                return;
            }

            Vector3 before = transform.position;
            CollisionFlags flags = body.Move(lockedHeading * step);
            chargeRemaining -= step;
            bool touched = false;
            if (target)
            {
                Vector3 nearest = Vector3.ProjectOnPlane(target.position - before, Vector3.up);
                nearest -= lockedHeading * Mathf.Clamp(Vector3.Dot(nearest, lockedHeading), 0f,
                    Mathf.Max(0f, Vector3.Dot(transform.position - before, lockedHeading)));
                float targetRadius = target.TryGetComponent(out CharacterController victim) && victim ? victim.radius : .4f;
                float bodyRadius = body ? body.radius : .5f;
                touched = touchedTarget || nearest.magnitude <= bodyRadius + targetRadius;
            }
            bool sideHit = (flags & CollisionFlags.Sides) != 0;
            if (touched)
            {
                if (receiver != null)
                    receiver.TryApplyDamage(config.Charge.Damage);
                wallHit = false;
                BeginRecovery(now, false);
                return;
            }
            if (sideHit)
                wallHit = true;
            if (chargeRemaining <= 0f || sideHit)
                BeginRecovery(now, wallHit);
        }

        private void TickRecover(Transform target, double now)
        {
            float elapsed = (float)(now - stateStarted);
            float progress = recoveryDuration > 0f ? Mathf.Clamp01(elapsed / recoveryDuration) : 1f;
            if (visual != null)
                visual.ShowRecovery(visual.AttackRecoveryDuration * progress);

            bool weak = recoveryDuration >= config.WeaknessMinRecovery;
            if (weak && telegraph != null)
            {
                Vector3 center = transform.position + Vector3.up * .06f;
                telegraph.DrawWeakness(center, config.WeaknessRadius, elapsed, recoveryStrong, goldSignal);
            }
            else if (telegraph != null)
            {
                telegraph.HideWeakness();
            }
            if (elapsed < recoveryDuration)
                return;

            if (telegraph != null)
                telegraph.HideWeakness();
            if (currentKind == BossAttackKind.TripleBough && tripleStage < 2)
            {
                tripleStage++;
                StartStep(currentKind, target, now);
                return;
            }
            if (patternIndex < patternLength - 1)
            {
                patternIndex++;
                state = State.ComboPause;
                stateStarted = now;
                comboReadyAt = now + NextRange(config.ComboGapMin, config.ComboGapMax);
                if (visual != null)
                    visual.ResetPose();
                return;
            }
            FinishPattern(now);
        }

        private void TickComboPause(Transform target, double now, float distance)
        {
            FaceTarget(target);
            if (visual != null)
                visual.Follow(false);
            if (now < comboReadyAt)
                return;
            if (projectiles != null && projectiles.IsActive)
                return;
            BossAttackKind kind = pattern[patternIndex];
            if (now < nextCastAt[(int)kind])
                return;
            if (!IsOnScreen() || !IsInStepRange(kind, distance))
            {
                AbandonPattern(now, false);
                return;
            }
            StartStep(kind, target, now);
        }

        private void FinishPattern(double now)
        {
            state = State.Idle;
            patternLength = 0;
            patternIndex = 0;
            tripleStage = 0;
            idleReadyAt = now + NextRange(config.Phase(phase).RestMin, config.Phase(phase).RestMax);
            if (telegraph != null)
            {
                telegraph.HideAttack();
                telegraph.HideWeakness();
            }
            if (visual != null)
                visual.ResetPose();
        }

        private void StartStep(BossAttackKind kind, Transform target, double now)
        {
            currentKind = kind;
            lastAttackKind = kind;
            hasLastAttack = true;
            bool isFirstTripleStage = kind != BossAttackKind.TripleBough || tripleStage == 0;
            if (isFirstTripleStage)
                nextCastAt[(int)kind] = now + CooldownFor(kind);
            state = State.Windup;
            stateStarted = now;
            directionLocked = false;
            windupDuration = WindupFor(kind);
            lockDuration = LockTimeFor(kind);
            wallHit = false;
            chargeDistance = 0f;
            chargeRemaining = 0f;
            lockedTarget = new Vector3(target.position.x, transform.position.y, target.position.z);
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            heading = toTarget.sqrMagnitude > .0001f ? toTarget.normalized : FlatForward();
            lockedHeading = heading;
            transform.rotation = Quaternion.LookRotation(heading);
            if (telegraph != null)
                telegraph.HideAll();
            if (visual != null)
                visual.ShowWindup(0f);
        }

        private void MoveForSpacing(Transform target, float desiredDistance, float speed, bool beingPushed)
        {
            FaceTarget(target);
            if (!body || !body.enabled || speed <= 0f)
            {
                if (visual != null)
                    visual.Follow(false);
                return;
            }
            Vector3 offset = target.position - transform.position;
            offset.y = 0f;
            float distance = offset.magnitude;
            bool moving = !beingPushed && distance > desiredDistance && distance > .001f;
            if (moving)
            {
                Vector3 direction = offset / distance;
                body.SimpleMove(direction * speed);
            }
            if (visual != null)
                visual.Follow(body.velocity.sqrMagnitude > .01f);
        }

        private void FaceTarget(Transform target)
        {
            Vector3 offset = target.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > .0001f)
                transform.rotation = Quaternion.LookRotation(offset.normalized);
        }

        private bool IsMelee(BossAttackKind kind)
        {
            return kind == BossAttackKind.Sweep || kind == BossAttackKind.TripleBough;
        }

        private float StartRange(BossAttackKind kind)
        {
            if (kind == BossAttackKind.Sweep)
                return config.SweepStartRange;
            if (kind == BossAttackKind.TripleBough)
                return config.ComboStartRange;
            return 0f;
        }

        private float PhaseSpeed => config.Phase(phase).MoveSpeed;

        private float WindupFor(BossAttackKind kind)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return config.Sweep.Windup;
                case BossAttackKind.Slam:
                    return config.Slam.Windup;
                case BossAttackKind.Fan:
                    return config.Fan.Windup;
                case BossAttackKind.Charge:
                    return config.Charge.Windup;
                case BossAttackKind.Ring:
                    return config.Ring.Windup;
                case BossAttackKind.TripleBough:
                    return config.Triple.WindupAt(tripleStage);
                default:
                    return .5f;
            }
        }

        private float LockTimeFor(BossAttackKind kind)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return config.Sweep.LockTime;
                case BossAttackKind.Slam:
                    return config.Slam.LockTime;
                case BossAttackKind.Fan:
                    return config.Fan.LockTime;
                case BossAttackKind.Charge:
                    return config.Charge.LockTime;
                case BossAttackKind.Ring:
                    return config.Ring.LockTime;
                case BossAttackKind.TripleBough:
                    return config.Triple.LockTimeAt(tripleStage);
                default:
                    return 0f;
            }
        }

        private float RecoveryFor(BossAttackKind kind)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return config.Sweep.Recovery;
                case BossAttackKind.Slam:
                    return config.Slam.Recovery;
                case BossAttackKind.Fan:
                    return config.Fan.Recovery;
                case BossAttackKind.Charge:
                    return config.Charge.Recovery;
                case BossAttackKind.Ring:
                    return config.Ring.Recovery;
                case BossAttackKind.TripleBough:
                    return config.Triple.RecoveryAt(tripleStage);
                default:
                    return 0f;
            }
        }

        private float CooldownFor(BossAttackKind kind)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return config.Sweep.Cooldown;
                case BossAttackKind.Slam:
                    return config.Slam.Cooldown;
                case BossAttackKind.Fan:
                    return config.Fan.Cooldown;
                case BossAttackKind.Charge:
                    return config.Charge.Cooldown;
                case BossAttackKind.Ring:
                    return config.Ring.Cooldown;
                case BossAttackKind.TripleBough:
                    return config.Triple.Cooldown;
                default:
                    return 0f;
            }
        }

        private float StepDuration(BossAttackKind kind)
        {
            switch (kind)
            {
                case BossAttackKind.Sweep:
                    return config.Sweep.Windup + config.Sweep.Recovery;
                case BossAttackKind.Slam:
                    return config.Slam.Windup + config.Slam.Recovery;
                case BossAttackKind.Fan:
                    return config.Fan.Windup + config.Fan.Recovery;
                case BossAttackKind.Charge:
                    return config.Charge.Windup + config.Charge.Recovery;
                case BossAttackKind.Ring:
                    return config.Ring.Windup + config.Ring.Recovery;
                case BossAttackKind.TripleBough:
                    return config.Triple.WindupAt(0) + config.Triple.RecoveryAt(0)
                        + config.Triple.WindupAt(1) + config.Triple.RecoveryAt(1)
                        + config.Triple.WindupAt(2) + config.Triple.RecoveryAt(2);
                default:
                    return 0f;
            }
        }

        private void LaunchFan()
        {
            if (projectiles == null)
                return;
            Vector3 origin = transform.position + Vector3.up * config.Fan.Height;
            projectiles.LaunchFan(origin, lockedHeading, config.Fan.Count, config.Fan.SpreadDegrees,
                config.Fan.Speed, config.Fan.Range, config.Fan.OrbRadius, config.Fan.Damage);
        }

        private void LaunchRing()
        {
            if (projectiles == null)
                return;
            Vector3 origin = transform.position + Vector3.up * config.Ring.Height;
            projectiles.LaunchRing(origin, lockedHeading, config.Ring.GroupCount, config.Ring.OrbsPerGroup,
                config.Ring.OrbSpacingDegrees, config.Ring.GroupSpacingDegrees,
                config.Ring.StartRadius, config.Ring.MaxRadius, config.Ring.Speed,
                config.Ring.OrbRadius, config.Ring.Damage);
        }

        private float MeasureChargeDistance()
        {
            float max = config.Charge.Distance;
            if (max <= 0f)
                return 0f;
            Vector3 direction = directionLocked ? lockedHeading : heading;
            if (direction.sqrMagnitude < .0001f)
                return max;
            float castRadius = body ? Mathf.Max(.1f, body.radius - .05f) : .45f;
            Vector3 origin = transform.position + Vector3.up * .9f;
            int count = Physics.SphereCastNonAlloc(origin, castRadius, direction, obstacleHits, max,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = max;
            for (int index = 0; index < count; index++)
            {
                RaycastHit hit = obstacleHits[index];
                if (!hit.collider)
                    continue;
                Transform hitTransform = hit.transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform))
                    continue;
                if (targetTransform && (hitTransform == targetTransform || hitTransform.IsChildOf(targetTransform)))
                    continue;
                if (hitTransform.GetComponentInParent<EnemyController>())
                    continue;
                if (hit.distance < closest)
                    closest = hit.distance;
            }
            return Mathf.Clamp(closest - .05f, 0f, max);
        }

        private bool IsOnScreen()
        {
            if (!arenaCamera)
                return true;
            Vector3 view = arenaCamera.WorldToViewportPoint(transform.position + Vector3.up * 1.1f);
            float margin = config.CameraMargin;
            return view.z > 0f && view.x >= margin && view.x <= 1f - margin
                && view.y >= margin && view.y <= 1f - margin;
        }

        private Vector3 FlatForward()
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > .0001f ? forward.normalized : Vector3.forward;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return Mathf.Sqrt(x * x + z * z);
        }

        private static bool IsInsideCone(Vector3 point, Vector3 origin, Vector3 forward, float range, float angle)
        {
            Vector3 offset = point - origin;
            offset.y = 0f;
            float squared = offset.sqrMagnitude;
            if (squared > range * range)
                return false;
            if (squared < .0001f)
                return true;
            return Vector3.Angle(forward, offset) <= angle * .5f;
        }

        private float NextRange(float min, float max)
        {
            if (max <= min)
                return Mathf.Max(0f, min);
            randomState ^= randomState << 13;
            randomState ^= randomState >> 17;
            randomState ^= randomState << 5;
            float unit = (randomState & 0xFFFFFFu) / 16777216f;
            return min + unit * (max - min);
        }
    }
}

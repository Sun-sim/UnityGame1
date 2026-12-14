using UnityEngine;

namespace FateRogue.Player
{
    [DefaultExecutionOrder(110)]
    [RequireComponent(typeof(Animator))]
    public sealed class KnightVisual : MonoBehaviour
    {
        private static readonly int Phase = Animator.StringToHash("Phase");
        private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
        private static readonly int Attack = Animator.StringToHash("Base Layer.Attack");
        private static readonly int[] Run = DirectionStates("Run");
        private static readonly int[] Dodge = DirectionStates("Dodge");

        private Animator animator;
        private Vector3 previousPosition;
        private int state;
        private float phase;
        private float swingSpeed = 1f;

        private static int[] DirectionStates(string action)
        {
            return new[]
            {
                Animator.StringToHash("Base Layer." + action + "Forward"),
                Animator.StringToHash("Base Layer." + action + "Back"),
                Animator.StringToHash("Base Layer." + action + "Left"),
                Animator.StringToHash("Base Layer." + action + "Right")
            };
        }

        private void Awake()
        {
            animator = GetComponent<Animator>();
        }

        private void OnEnable()
        {
            previousPosition = transform.parent.position;
            state = 0;
        }

        internal void PlayAttack(float attackSpeed)
        {
            swingSpeed = attackSpeed;
            // 横斩在原片约 20% 处经过正前方，跳过预备动作以匹配即时判伤。
            SetPose(Attack, 0.19f, 0f);
            animator.Update(0f);
        }

        private bool comboActive;

        internal void ComboPose(float elapsed, Data.AttackDefinition action, int step)
        {
            comboActive = true;
            // 片段约 20% 处过正前方，第二击反向回斩。
            float t = elapsed < action.Windup
                ? Mathf.Lerp(0f, .20f, elapsed / action.Windup)
                : Mathf.Lerp(.20f, .65f, (elapsed - action.Windup) / action.Recovery);
            if (step == 2)
                t = elapsed < action.Windup ? .40f - t
                    : Mathf.Lerp(.20f, 0f, (elapsed - action.Windup) / action.Recovery);
            SetPose(Attack, t, 0f);
            animator.Update(0f);
        }

        internal void EndCombo()
        {
            if (!comboActive) return;
            comboActive = false;
            state = 0;
        }

        private void Update()
        {
            if (comboActive)
            {
                previousPosition = transform.parent.position;
                return;
            }
            Vector3 position = transform.parent.position;
            Vector3 local = transform.InverseTransformDirection(position - previousPosition);
            previousPosition = position;
            if (Time.timeScale <= 0f || Time.deltaTime <= 0f)
                return;

            local.y = 0f;
            float distance = local.magnitude;
            float speed = distance / Time.deltaTime;
            int direction = Mathf.Abs(local.x) > Mathf.Abs(local.z)
                ? (local.x < 0f ? 2 : 3)
                : (local.z < 0f ? 1 : 0);

            if (speed > 8f)
            {
                int dodge = Dodge[direction];
                float progress = state == dodge ? phase : 0f;
                SetPose(dodge, Mathf.Min(1f, progress + Time.deltaTime / 0.18f), 0.025f);
            }
            else if (state == Attack && phase < 0.79f)
            {
                SetPose(Attack, phase + Time.deltaTime * 2.2f * swingSpeed, 0f);
            }
            else if (speed > 0.1f)
            {
                // 原始片段未开启循环，按实际行程推进步态，避免贴墙空跑。
                float stride = direction == 0 ? 2.05f : direction == 1 ? 1.15f : 1.8f;
                SetPose(Run[direction], Mathf.Repeat(phase + distance / stride, 1f), 0.065f);
            }
            else
            {
                SetPose(Idle, Mathf.Repeat(phase + Time.deltaTime / 1.067f, 1f), 0.075f);
            }
        }

        private void SetPose(int next, float progress, float blend)
        {
            phase = progress;
            animator.SetFloat(Phase, phase);
            if (state == next)
                return;

            state = next;
            if (blend == 0f)
                animator.Play(next, 0, phase);
            else
                animator.CrossFadeInFixedTime(next, blend, 0);
        }
    }
}

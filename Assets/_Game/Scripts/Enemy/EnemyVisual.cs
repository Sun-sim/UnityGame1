using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FateRogue.Enemy
{
    [DisallowMultipleComponent]
    public sealed class EnemyVisual : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private AnimationClip idle;
        [SerializeField] private AnimationClip walk;
        [SerializeField] private AnimationClip attack;
        [SerializeField] private AnimationClip death;
        [SerializeField, Range(0.01f, 0.99f)] private float impactPoint = 0.5f;

        private enum Pose { Idle, Walk, Windup, Swing, Dead }

        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private AnimationClipPlayable idlePlayable;
        private AnimationClipPlayable walkPlayable;
        private AnimationClipPlayable attackPlayable;
        private AnimationClipPlayable deathPlayable;
        private Pose pose;
        private double poseStartedAt;

        private void OnEnable()
        {
            animator.applyRootMotion = false;
            graph = PlayableGraph.Create(nameof(EnemyVisual));
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 4);
            idlePlayable = Connect(idle, 0);
            walkPlayable = Connect(walk, 1);
            attackPlayable = Connect(attack, 2);
            deathPlayable = Connect(death, 3);
            AnimationPlayableOutput.Create(graph, "Skeleton", animator).SetSourcePlayable(mixer);
            graph.Play();
            StartPose(Pose.Idle);
            Sample(idlePlayable, 0, 0);
        }

        private void OnDisable()
        {
            if (graph.IsValid())
                graph.Destroy();
        }

        internal void Follow(bool moving)
        {
            if (pose == Pose.Swing)
                return;

            Pose next = moving ? Pose.Walk : Pose.Idle;
            if (pose != next)
                StartPose(next);
        }

        internal void ShowWindup(float progress)
        {
            if (pose != Pose.Windup)
                StartPose(Pose.Windup);
            Sample(attackPlayable, 2, attack.length * impactPoint * Mathf.Clamp01(progress));
        }

        internal void ShowSwing()
        {
            StartPose(Pose.Swing);
            Sample(attackPlayable, 2, attack.length * impactPoint);
        }

        internal void ResetPose()
        {
            if (pose == Pose.Idle || pose == Pose.Dead)
                return;
            StartPose(Pose.Idle);
            Sample(idlePlayable, 0, 0);
        }

        internal void Die()
        {
            StartPose(Pose.Dead);
            Sample(deathPlayable, 3, 0);
        }

        private void LateUpdate()
        {
            if (Time.timeScale <= 0f || pose == Pose.Windup)
                return;

            float elapsed = (float)(Time.timeAsDouble - poseStartedAt);
            switch (pose)
            {
                case Pose.Walk:
                    Sample(walkPlayable, 1, Mathf.Repeat(elapsed, walk.length));
                    break;
                case Pose.Swing:
                    float time = attack.length * impactPoint + elapsed;
                    if (time < attack.length)
                        Sample(attackPlayable, 2, time);
                    else
                        ResetPose();
                    break;
                case Pose.Dead:
                    Sample(deathPlayable, 3, Mathf.Min(elapsed, death.length));
                    break;
                default:
                    Sample(idlePlayable, 0, Mathf.Repeat(elapsed, idle.length));
                    break;
            }
        }

        private AnimationClipPlayable Connect(AnimationClip clip, int port)
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetSpeed(0);
            graph.Connect(playable, 0, mixer, port);
            return playable;
        }

        private void StartPose(Pose next)
        {
            pose = next;
            poseStartedAt = Time.timeAsDouble;
        }

        private void Sample(AnimationClipPlayable playable, int port, float time)
        {
            if (!graph.IsValid())
                return;
            for (int index = 0; index < mixer.GetInputCount(); index++)
                mixer.SetInputWeight(index, index == port ? 1f : 0f);
            playable.SetTime(time);
            graph.Evaluate(0);
        }
    }
}

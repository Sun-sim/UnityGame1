using UnityEngine;

namespace FateRogue.Data
{
    [CreateAssetMenu(menuName = "FateRogue/攻击动作")]
    public sealed class AttackDefinition : ScriptableObject
    {
        [field: SerializeField, Min(0.01f)] public float Damage { get; private set; } = 25f;
        [field: SerializeField, Min(0.01f)] public float Range { get; private set; } = 1.8f;
        [field: SerializeField, UnityEngine.Range(1f, 180f)] public float Arc { get; private set; } = 100f;
        [field: SerializeField, Min(0f)] public float Windup { get; private set; } = 0.1f;
        [field: SerializeField, Min(0.01f)] public float Recovery { get; private set; } = 0.25f;
        [field: SerializeField, Min(0f)] public float BufferWindow { get; private set; } = 0.15f;
        [field: SerializeField, Min(0f)] public float HitStopSeconds { get; private set; } = 0.04f;
        public float Duration => Windup + Recovery;
        public bool CanBuffer(float elapsed) => elapsed >= Duration - BufferWindow && elapsed < Duration;

        private void OnValidate() => BufferWindow = Mathf.Clamp(BufferWindow, 0, Recovery);
    }
}

using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerDamageReceiver : MonoBehaviour, IDamageable
    {
        [SerializeField] private Health health;

        private PlayerCombat combat;

        public Health Health => health;

        private void Awake()
        {
            combat = GetComponent<PlayerCombat>();
        }

        public bool TryApplyDamage(float amount)
        {
            return isActiveAndEnabled && health && !(combat && combat.IsInvulnerable)
                && health.TryApplyDamage(amount);
        }
    }
}

using System;
using UnityEngine;

namespace FateRogue.Combat
{
    [DisallowMultipleComponent]
    public sealed class Health : MonoBehaviour, IDamageable
    {
        private const float DefaultMaxHealth = 100f;

        [SerializeField, Min(1f)] private float maxHealth = DefaultMaxHealth;

        private float? currentHealth;

        public float MaxHealth => float.IsFinite(maxHealth) && maxHealth > 0f ? maxHealth : DefaultMaxHealth;
        public float CurrentHealth => currentHealth ?? MaxHealth;
        public bool IsDead => CurrentHealth <= 0f;

        public event Action Died;

        internal void ScaleAtSpawn(float factor)
        {
            if (!currentHealth.HasValue && factor > 0 && float.IsFinite(factor))
                maxHealth = Mathf.Round(MaxHealth * factor);
        }

        internal bool TryRestore(float amount)
        {
            if (IsDead || CurrentHealth >= MaxHealth || !float.IsFinite(amount) || amount <= 0) return false;
            currentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
            return true;
        }

        public bool TryApplyDamage(float amount)
        {
            if (!float.IsFinite(amount) || amount <= 0f || IsDead)
            {
                return false;
            }

            currentHealth = Mathf.Max(0f, CurrentHealth - amount);
            if (IsDead)
            {
                Died?.Invoke();
            }

            return true;
        }
    }
}

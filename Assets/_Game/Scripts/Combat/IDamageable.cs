namespace FateRogue.Combat
{
    public interface IDamageable
    {
        /// <summary>
        /// Returns true if the target accepted the damage. Rejects non-positive or non-finite amounts and targets that cannot take damage.
        /// </summary>
        bool TryApplyDamage(float amount);
    }
}

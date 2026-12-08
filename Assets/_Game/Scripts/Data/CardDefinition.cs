using UnityEngine;

namespace FateRogue.Data
{
    [CreateAssetMenu(menuName = "FateRogue/Card Definition")]
    public sealed class CardDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Damage Card";
        [SerializeField, Min(1f)] private float damage = 25f;

        public string DisplayName => displayName;
        public float Damage => damage;
    }
}

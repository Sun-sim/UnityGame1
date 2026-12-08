using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Data;
using FateRogue.Player;
using UnityEngine;

namespace FateRogue.Tests
{
    public sealed class RoundOneTestControls : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Camera gameplayCamera;
        [SerializeField] private Health target;
        [SerializeField] private CardSlots cardSlots;
        [SerializeField] private CardDefinition testCard;

        public PlayerController Player => player;
        public Camera GameplayCamera => gameplayCamera;
        public Health Target => target;
        public CardSlots CardSlots => cardSlots;
        public CardDefinition TestCard => testCard;

        private CardSlots.PlayRequest pending;
        private string result = "Use the buttons to exercise the test target and card slots.";

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(Mathf.Max(12f, Screen.width - 402f), 12f, 390f, 228f), GUI.skin.box);
            GUILayout.Label("Round 1 Integration");
            GUILayout.Label("Move: WASD / Arrows    Aim: Mouse");
            GUILayout.Label($"Target HP: {target.CurrentHealth:0.##} / {target.MaxHealth:0.##}");
            if (GUILayout.Button("Deal 25 damage"))
                result = target.TryApplyDamage(25f) ? "Damage accepted." : "Damage rejected.";
            if (GUILayout.Button("Add test card"))
                result = cardSlots.TryEquip(testCard) ? "Card added." : "Slots full or unavailable.";
            if (GUILayout.Button("Begin first occupied card"))
                BeginFirstOccupied();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Confirm on target"))
            {
                result = cardSlots.TryConfirmPlay(pending, target) ? "Card consumed." : "Play rejected; card kept.";
                pending = null;
            }
            if (GUILayout.Button("Cancel"))
            {
                result = cardSlots.TryCancelPlay(pending) ? "Cancelled; card kept." : "No card pending.";
                pending = null;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(result);
            GUILayout.EndArea();
        }

        private void BeginFirstOccupied()
        {
            if (pending != null)
            {
                result = "Confirm or cancel the current card.";
                return;
            }

            for (int slot = 0; slot < cardSlots.Capacity; slot++)
            {
                if (cardSlots.TryBeginPlay(slot, null, out pending))
                {
                    result = $"Slot {slot + 1} ready to confirm.";
                    return;
                }
            }

            result = "No card available.";
        }
    }
}

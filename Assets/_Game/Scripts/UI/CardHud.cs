using System.Text;
using FateRogue.Cards;
using FateRogue.Data;
using UnityEngine;
using UnityEngine.UI;

namespace FateRogue.UI
{
    [DisallowMultipleComponent]
    public sealed class CardHud : MonoBehaviour
    {
        [SerializeField] private CardSlots cardSlots;
        [SerializeField] private Text slotLabels;

        private void OnEnable()
        {
            if (!cardSlots || !slotLabels)
                return;

            var font = ChineseUiFont.Get();
            if (font)
                slotLabels.font = font;

            cardSlots.SlotsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (cardSlots)
                cardSlots.SlotsChanged -= Refresh;
        }

        private void Refresh()
        {
            var labels = new StringBuilder();
            for (int slot = 0; slot < cardSlots.Capacity; slot++)
            {
                if (slot > 0)
                    labels.AppendLine();

                CardDefinition card = cardSlots.GetCard(slot);
                labels.Append(slot + 1).Append("   ").Append(card ? card.DisplayName : "空槽");
            }

            slotLabels.text = labels.ToString();
        }
    }
}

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
        [SerializeField] private CardPlayController cardPlay;

        private void OnEnable()
        {
            if (!cardSlots || !slotLabels)
                return;

            var font = ChineseUiFont.Get();
            if (font)
                slotLabels.font = font;

            cardSlots.SlotsChanged += Refresh;
            if (cardPlay)
                cardPlay.StateChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (cardSlots)
                cardSlots.SlotsChanged -= Refresh;
            if (cardPlay)
                cardPlay.StateChanged -= Refresh;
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

            if (cardPlay && cardPlay.IsPlaying)
                labels.AppendLine().Append(cardPlay.HighlightedCollider ? "释放中 · Esc 取消" : "左键选择敌人 · Esc 取消");

            slotLabels.text = labels.ToString();
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !cardPlay || !cardPlay.HighlightedCollider)
                return;

            Camera camera = cardPlay.TargetCamera;
            if (!camera)
                return;

            Bounds bounds = cardPlay.HighlightedCollider.bounds;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 position = bounds.center + Vector3.Scale(bounds.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f,
                    (corner & 2) == 0 ? -1f : 1f,
                    (corner & 4) == 0 ? -1f : 1f));
                Vector3 point = camera.WorldToScreenPoint(position);
                if (point.z <= camera.nearClipPlane)
                    return;

                Vector2 guiPoint = new Vector2(point.x, Screen.height - point.y);
                min = Vector2.Min(min, guiPoint);
                max = Vector2.Max(max, guiPoint);
            }

            float padding = Mathf.Lerp(14f, 5f, cardPlay.HighlightProgress);
            Rect outline = Rect.MinMaxRect(min.x - padding, min.y - padding, max.x + padding, max.y + padding);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.81f, 0.32f);
            const float border = 3f;
            GUI.DrawTexture(new Rect(outline.x, outline.y, outline.width, border), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(outline.x, outline.yMax - border, outline.width, border), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(outline.x, outline.y, border, outline.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(outline.xMax - border, outline.y, border, outline.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}

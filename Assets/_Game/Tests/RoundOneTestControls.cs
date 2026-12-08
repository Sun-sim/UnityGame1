using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Data;
using FateRogue.Player;
using FateRogue.UI;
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
        private string result = "点击按钮测试目标血量和卡槽。";
        private GUIStyle labelStyle;
        private GUIStyle buttonStyle;

        private void OnGUI()
        {
            if (labelStyle == null)
            {
                Font font = ChineseUiFont.Get();
                labelStyle = new GUIStyle(GUI.skin.label) { font = font };
                buttonStyle = new GUIStyle(GUI.skin.button) { font = font };
            }

            GUILayout.BeginArea(new Rect(Mathf.Max(12f, Screen.width - 402f), 12f, 390f, 228f), GUI.skin.box);
            GUILayout.Label("第一轮集成测试", labelStyle);
            GUILayout.Label("移动：WASD / 方向键　朝向：鼠标", labelStyle);
            GUILayout.Label($"目标生命值：{target.CurrentHealth:0.##} / {target.MaxHealth:0.##}", labelStyle);
            if (GUILayout.Button("对目标造成 25 点伤害", buttonStyle))
                result = target.TryApplyDamage(25f) ? "目标已扣血。" : "目标无法继续承受伤害。";
            if (GUILayout.Button("添加测试卡牌", buttonStyle))
                result = cardSlots.TryEquip(testCard) ? "已添加测试卡牌。" : "卡槽已满或暂时不可用。";
            if (GUILayout.Button("准备释放第一张牌", buttonStyle))
                BeginFirstOccupied();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("确认对目标出牌", buttonStyle))
            {
                result = cardSlots.TryConfirmPlay(pending, target) ? "卡牌已生效并消耗。" : "出牌未成功，卡牌保留。";
                pending = null;
            }
            if (GUILayout.Button("取消出牌", buttonStyle))
            {
                result = cardSlots.TryCancelPlay(pending) ? "已取消出牌，卡牌保留。" : "当前没有待释放的卡牌。";
                pending = null;
            }
            GUILayout.EndHorizontal();
            GUILayout.Label(result, labelStyle);
            GUILayout.EndArea();
        }

        private void BeginFirstOccupied()
        {
            if (pending != null)
            {
                result = "请确认或取消当前出牌。";
                return;
            }

            for (int slot = 0; slot < cardSlots.Capacity; slot++)
            {
                if (cardSlots.TryBeginPlay(slot, null, out pending))
                {
                    result = $"第 {slot + 1} 个卡槽的卡牌已就绪。";
                    return;
                }
            }

            result = "没有可释放的卡牌。";
        }
    }
}

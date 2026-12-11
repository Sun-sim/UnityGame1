using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Enemy;
using FateRogue.Player;
using FateRogue.UI;
using UnityEngine;

namespace FateRogue.Rooms
{
    public sealed class SingleCombatRoom : MonoBehaviour
    {
        public enum Outcome
        {
            Fighting,
            Victory,
            Defeat
        }

        [SerializeField] private PlayerDamageReceiver player;
        [SerializeField] private EnemyController enemy;
        [SerializeField] private Health enemyHealth;
        [SerializeField] private CardPlayController cardPlay;

        public Outcome State { get; private set; }

        private GUIStyle label;

        private void OnEnable()
        {
            if (!player || !player.Health || !enemy || !enemyHealth)
            {
                Debug.LogError("单房间战斗缺少必要组件。", this);
                enabled = false;
                return;
            }

            player.Health.Died += OnPlayerDied;
            enemyHealth.Died += OnEnemyDied;
            if (State == Outcome.Fighting)
                enemy.SetTarget(player.transform);
        }

        private void OnDisable()
        {
            if (player && player.Health)
                player.Health.Died -= OnPlayerDied;
            if (enemyHealth)
                enemyHealth.Died -= OnEnemyDied;
            if (enemy)
                enemy.SetTarget(null);
        }

        private void OnPlayerDied() => Finish(Outcome.Defeat);
        private void OnEnemyDied() => Finish(Outcome.Victory);

        private void Finish(Outcome outcome)
        {
            if (State != Outcome.Fighting)
                return;

            State = outcome;
            enemy.SetTarget(null);
            player.GetComponent<PlayerCombat>().enabled = false;
            player.GetComponent<PlayerController>().enabled = false;
            if (cardPlay)
                cardPlay.enabled = false;
        }

        private void OnGUI()
        {
            if (label == null)
                label = new GUIStyle(GUI.skin.label) { font = ChineseUiFont.Get() };

            GUILayout.BeginArea(new Rect(12f, 12f, 330f, 112f), GUI.skin.box);
            GUILayout.Label($"玩家生命：{player.Health.CurrentHealth:0}　敌人生命：{enemyHealth.CurrentHealth:0}", label);
            if (State == Outcome.Fighting)
            {
                GUILayout.Label("移动：WASD / 方向键　攻击：左键　冲刺：空格", label);
                if (cardPlay)
                    GUILayout.Label("卡牌：1　瞄准敌人：左键　取消：Esc", label);
            }
            else
                GUILayout.Label(State == Outcome.Victory ? "战斗胜利" : "玩家阵亡", label);
            GUILayout.EndArea();
        }
    }
}

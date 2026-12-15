using System.Collections.Generic;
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
        [SerializeField] private EnemyController enemyPrefab;
        [SerializeField] private Vector3[] spawnOffsets =
        {
            new(0f, 0f, 4f),
            new(-5f, 0f, 1.5f),
            new(6f, 0f, 2f)
        };
        [SerializeField] private CardPlayController cardPlay;

        public Outcome State { get; private set; }
        public IReadOnlyList<EnemyController> Enemies => enemies;
        public int AliveEnemyCount { get; private set; }

        private EnemyController[] enemies;
        private Health[] enemyHealth;
        private GUIStyle label;

        private EnemyController[] lineup;
        private bool hasReinforcements;

        internal void ConfigureWave(PlayerDamageReceiver hero, CardPlayController cards, EnemyController[] types, Vector3[] positions, bool reinforcements)
        {
            player = hero;
            cardPlay = cards;
            lineup = types;
            hasReinforcements = reinforcements;
            enemyPrefab = types[0];
            spawnOffsets = positions;
        }

        private void Awake()
        {
            if (!player || !player.Health || !enemyPrefab || !enemyPrefab.GetComponent<Health>()
                || spawnOffsets == null || spawnOffsets.Length == 0)
            {
                Debug.LogError("战斗房间缺少玩家、敌人预制体、生命组件或出生点。", this);
                enabled = false;
                return;
            }

            // 一场战斗只生成一批。禁用后重新启用房间时沿用原来的敌人和血量。
            enemies = new EnemyController[spawnOffsets.Length];
            enemyHealth = new Health[enemies.Length];
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = Instantiate(lineup == null ? enemyPrefab : lineup[i], transform.TransformPoint(spawnOffsets[i]), transform.rotation, transform);
                enemy.name = $"Enemy {i + 1}";
                enemies[i] = enemy;
                enemyHealth[i] = enemy.GetComponent<Health>();
                if (lineup != null)
                {
                    enemyHealth[i].ScaleAtSpawn(1.15f);
                    if (enemy.TryGetComponent<DemoEnemyAttack>(out var attack)) attack.ExpandVolley();
                }
            }
        }

        private void OnEnable()
        {
            if (State != Outcome.Fighting || Enemies == null)
                return;

            player.Health.Died += OnPlayerDied;
            for (int i = 0; i < Enemies.Count; i++)
            {
                enemyHealth[i].Died += RefreshSurvivors;
                if (!enemyHealth[i].IsDead)
                    Enemies[i].SetTarget(player.transform);
            }
            RefreshSurvivors();
        }

        private void OnDisable()
        {
            if (player && player.Health)
                player.Health.Died -= OnPlayerDied;
            if (enemyHealth == null)
                return;
            foreach (var health in enemyHealth)
                if (health)
                    health.Died -= RefreshSurvivors;
            ClearTargets();
        }

        private void OnPlayerDied() => Finish(Outcome.Defeat);

        private void RefreshSurvivors()
        {
            AliveEnemyCount = 0;
            foreach (var health in enemyHealth)
                if (!health.IsDead)
                    AliveEnemyCount++;
            if (player.Health.IsDead)
                Finish(Outcome.Defeat);
            else if (AliveEnemyCount == 0)
                Finish(Outcome.Victory);
        }

        private void ClearTargets()
        {
            foreach (var enemy in Enemies)
                if (enemy)
                    enemy.SetTarget(null);
        }

        private void Finish(Outcome outcome)
        {
            if (State != Outcome.Fighting)
                return;

            State = outcome;
            ClearTargets();
            if (hasReinforcements && outcome == Outcome.Victory) return;
            player.GetComponent<PlayerCombat>().enabled = false;
            player.GetComponent<PlayerController>().enabled = false;
            if (cardPlay)
                cardPlay.enabled = false;
        }

        private void OnGUI()
        {
            if (lineup != null) return;
            if (label == null)
                label = new GUIStyle(GUI.skin.label) { font = ChineseUiFont.Get() };

            GUILayout.BeginArea(new Rect(12f, 12f, 330f, 124f), GUI.skin.box);
            GUILayout.Label($"玩家生命：{player.Health.CurrentHealth:0}　存活敌人：{AliveEnemyCount}/{Enemies.Count}", label);
            if (State == Outcome.Fighting)
            {
                GUILayout.BeginHorizontal();
                for (int i = 0; i < enemyHealth.Length; i++)
                    GUILayout.Label($"敌人 {i + 1}：{enemyHealth[i].CurrentHealth:0}", label);
                GUILayout.EndHorizontal();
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

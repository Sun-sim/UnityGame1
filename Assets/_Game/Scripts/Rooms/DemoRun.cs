using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Data;
using FateRogue.Enemy;
using FateRogue.Player;
using FateRogue.Progression;
using FateRogue.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace FateRogue.Rooms
{
    public sealed class DemoRun : MonoBehaviour
    {
        public enum Phase { Title, Fight, Upgrade, Supply, Victory, Defeat, Restarting }
        public Phase State { get; private set; }
        public int Wave { get; private set; }

        [SerializeField] private PlayerDamageReceiver player;
        [SerializeField] private CardPlayController cards;
        [SerializeField] private CardDefinition reward;
        [SerializeField] private EnemyController melee, ranger, elite, boss;

        private SingleCombatRoom room;
        private PlayerCombat combat;
        private readonly RunBuild build = new RunBuild(System.Guid.NewGuid().GetHashCode());
        private CardSlots slots;
        private int finishers;
        private bool supplied;
        private GUIStyle text;
        private readonly string[] titles = { "林间遭遇", "箭雨伏击", "精英猎场", "遗迹守卫" };
        private readonly Color gold = new Color32(243, 205, 139, 255);
        private readonly Color mint = new Color32(136, 233, 207, 255);

        private void Start()
        {
            combat = player.GetComponent<PlayerCombat>();
            slots = cards.GetComponent<CardSlots>();
            slots.CardSpent += combat.OnCardSpent;
            combat.FinisherHit += OnFinisher;
            EnableCombat(false);
        }

        private void OnDestroy()
        {
            if (slots && combat) slots.CardSpent -= combat.OnCardSpent;
            if (combat) combat.FinisherHit -= OnFinisher;
        }

        private void OnFinisher()
        {
            if (build.Has(RunBuild.Perk.Draw) && ++finishers >= 3)
            {
                finishers = 0;
                slots.TryEquip(reward);
            }
        }

        private void EnableCombat(bool on)
        {
            player.GetComponent<PlayerController>().enabled = on;
            combat.enabled = on;
            cards.enabled = on;
        }

        private void BeginWave()
        {
            if (room)
            {
                room.gameObject.SetActive(false);
                Destroy(room.gameObject);
            }
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.SetPositionAndRotation(Vector3.back * 2, Quaternion.identity);
            body.enabled = true;
            combat.ApplyBuild(build);
            EnableCombat(true);
            Wave++;
            var types = Wave switch
            {
                1 => new[] { melee, melee, melee },
                2 => new[] { ranger, melee, melee, ranger },
                3 => new[] { elite, ranger, melee },
                _ => new[] { boss }
            };
            Vector3[] points = { new(0,0,3.7f), new(-4,0,1), new(4,0,1), new(-3.6f,0,3.7f) };
            System.Array.Resize(ref points, types.Length);
            var group = new GameObject(titles[Wave - 1]);
            group.SetActive(false);
            group.transform.SetParent(transform, false);
            room = group.AddComponent<SingleCombatRoom>();
            room.ConfigureWave(player, cards, types, points);
            State = Phase.Fight;
            group.SetActive(true);
        }

        private void Update()
        {
            if (State == Phase.Fight)
            {
                if (room.State == SingleCombatRoom.Outcome.Defeat) State = Phase.Defeat;
                else if (room.State == SingleCombatRoom.Outcome.Victory && Time.timeScale > 0)
                {
                    if (Wave == 2)
                    {
                        supplied = cards.GetComponent<CardSlots>().TryEquip(reward);
                        State = Phase.Supply;
                    }
                    else if (Wave == 4) State = Phase.Victory;
                    else
                    {
                        build.Roll();
                        State = Phase.Upgrade;
                    }
                }
                return;
            }
            var keys = Keyboard.current;
            if (keys == null) return;
            if (State == Phase.Upgrade)
            {
                if (keys.digit1Key.wasPressedThisFrame) Choose(0);
                else if (keys.digit2Key.wasPressedThisFrame) Choose(1);
                else if (keys.digit3Key.wasPressedThisFrame) Choose(2);
            }
            else if (keys.enterKey.wasPressedThisFrame || keys.rKey.wasPressedThisFrame) Choose(0);
        }

        private void Choose(int option)
        {
            switch (State)
            {
                case Phase.Upgrade:
                    if (option < 0 || option >= build.Offers.Count) return;
                    bool cardPath = build.Offers[option].Family == RunBuild.Path.Card;
                    if (!build.Take(option)) return;
                    if (cardPath && !slots.GetCard(0) && !slots.GetCard(1)) slots.TryEquip(reward);
                    break;
                case Phase.Title:
                case Phase.Supply:
                    break;
                case Phase.Victory:
                case Phase.Defeat:
                    State = Phase.Restarting;
                    SceneManager.LoadScene(gameObject.scene.buildIndex);
                    return;
                default: return;
            }
            BeginWave();
        }

        private static void Block(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void Label(Rect r, string value, int size, Color color)
        {
            text.fontSize = size;
            text.normal.textColor = color;
            GUI.Label(r, value, text);
        }

        private void Button(Rect r, string title, int option)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            Block(r, hover ? new Color(.12f,.34f,.34f) : new Color(.06f,.17f,.20f));
            Block(new Rect(r.x,r.y,r.width,2), hover ? gold : mint);
            Label(r,title,21,hover ? gold : Color.white);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Choose(option);
        }

        private void OnGUI()
        {
            text ??= new GUIStyle(GUI.skin.label) { font = ChineseUiFont.Get(), alignment = TextAnchor.MiddleCenter };
            var matrix = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            if (scale <= 0) return;
            float w = Screen.width / scale, h = Screen.height / scale, x = w / 2, y = h / 2;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            var dark = new Color(.015f,.05f,.08f,.91f);
            if (State == Phase.Fight)
            {
                var hp = player.Health;
                Label(new Rect(20,74,450,32),build.Summary,16,gold);
                if (combat.ChargedDamage > 0)
                    Label(new Rect(24,106,260,32),$"下一击 +{combat.ChargedDamage}",18,mint);
                Block(new Rect(24,24,260,48),dark);
                Block(new Rect(24,67,260*hp.CurrentHealth/hp.MaxHealth,5),mint);
                Label(new Rect(24,24,260,42),$"生命   {hp.CurrentHealth:0} / {hp.MaxHealth:0}",20,mint);
                Label(new Rect(x-205,16,410,42),$"0{Wave} / 04     {titles[Wave-1]}     剩余 {room.AliveEnemyCount}",21,gold);
                if (Wave == 4)
                {
                    var target = room.Enemies[0].GetComponent<Health>();
                    Block(new Rect(x-185,62,370,7), dark);
                    Block(new Rect(x-185,62,370*target.CurrentHealth/target.MaxHealth,7),gold);
                }
            }
            else if (State != Phase.Restarting)
            {
                Block(new Rect(0,0,w,h),new Color(0,.02f,.04f,.48f));
                Block(new Rect(x-440,y-163,880,326),dark);
                Label(new Rect(x-400,y-139,800,32),"F A T E R O G U E     /     暗 林 遗 迹",16,mint);
                string title = State switch {
                    Phase.Title => "穿越暗林", Phase.Upgrade => "选择一项本局强化",
                    Phase.Supply => supplied ? "获得一张伤害卡" : "卡槽已满，保留原卡",
                    Phase.Victory => "遗迹已肃清", _ => "旅者陨落" };
                Label(new Rect(x-400,y-94,800,62),title,38,gold);
                Label(new Rect(x-420,y-25,840,50),State == Phase.Title
                    ? "WASD 移动   ·   左键连击   ·   空格冲刺   ·   F 展开并拖牌   ·   Esc 取消"
                    : $"第 {Wave} 战    " + (build.Summary.Length == 0 ? "选择你的战斗方向" : build.Summary),19,Color.white);
                if (State == Phase.Upgrade)
                {
                    for (int i = 0; i < build.Offers.Count; i++)
                    {
                        var item = build.Offers[i];
                        bool linked = build.Links(item);
                        var r = new Rect(x-423+i*285,y+32,276,112);
                        bool hover = r.Contains(Event.current.mousePosition);
                        Block(r, hover ? new Color(.12f,.34f,.34f) : new Color(.06f,.17f,.20f));
                        var tint = linked ? gold : mint;
                        Block(new Rect(r.x,r.y,r.width,3),tint);
                        Label(new Rect(r.x,r.y+6,r.width,38),$"{i+1}  {item.Name} · {RunBuild.FamilyName(item.Family)}",21,tint);
                        Label(new Rect(r.x,r.y+42,r.width,30),item.Effect,17,Color.white);
                        string hint = linked ? RunBuild.Bonus(item.Family) :
                            item.Family == RunBuild.Path.Card ? "空手时赠一张牌" : "本局生效";
                        Label(new Rect(r.x,r.y+74,r.width,28),linked ? "联动 · "+hint : hint,15,tint);
                        if (GUI.Button(r,GUIContent.none,GUIStyle.none)) Choose(i);
                    }
                }
                else Button(new Rect(x-150,y+57,300,64), State == Phase.Title ? "开始冒险    Enter" :
                    State == Phase.Supply ? "进入精英战    Enter" : "重新开始    R",0);
            }
            GUI.matrix = matrix;
        }
    }
}

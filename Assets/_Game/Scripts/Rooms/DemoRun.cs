using FateRogue.Cards;
using FateRogue.Combat;
using FateRogue.Data;
using FateRogue.Enemy;
using FateRogue.GameplayCamera;
using FateRogue.DemoForest;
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
        public enum Phase { Title, Fight, Upgrade, Route, Rest, Supply, Victory, Defeat, Restarting }
        public Phase State { get; private set; }
        public int Wave { get; private set; }

        [SerializeField] private PlayerDamageReceiver player;
        [SerializeField] private CardPlayController cards;
        [SerializeField] private CardDefinition reward;
        [SerializeField] private EnemyController melee, ranger, elite, boss;

        public int Pack { get; private set; }
        private float nextPackAt;
        private GameplayCameraFollow follow;
        private SingleCombatRoom room;
        private PlayerCombat combat;
        private readonly RunBuild build = new RunBuild(System.Guid.NewGuid().GetHashCode());
        private CardSlots slots;
        private int finishers;
        private bool supplied;
        private GUIStyle text;
        private const int BossRoom = ForestRoute.BossRoom;
        private readonly ForestRoute route = new();
        public ForestRoute.Kind CurrentRoute { get; private set; }
        private string rewardMessage = "";
        private string RoomTitle => Wave switch
        {
            BossRoom => "遗迹守卫",
            <= 3 => titles[Wave-1],
            _ => ForestRoute.Title(CurrentRoute)
        };
        private readonly string[] titles = { "林间遭遇", "箭雨伏击", "精英猎场" };
        private readonly Color gold = new Color32(243, 205, 139, 255);
        private readonly Color mint = new Color32(136, 233, 207, 255);

        private void Start()
        {
            follow = Camera.main.GetComponent<GameplayCameraFollow>();
            FindFirstObjectByType<GateVisibility>().Expand(follow.transform, 1.8f);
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
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.SetPositionAndRotation(Vector3.back * 2, Quaternion.identity);
            body.enabled = true;
            combat.ApplyBuild(build);
            EnableCombat(true);
            follow.FollowArena(player.transform, 8f);
            Wave++;
            Pack = 0;
            SpawnPack();
        }

        private void SpawnPack()
        {
            if (room)
            {
                room.gameObject.SetActive(false);
                Destroy(room.gameObject);
            }
            Pack++;
            nextPackAt = 0;
            var types = (Wave, Pack) switch
            {
                (1, 1) => new[] { melee, melee, melee, melee },
                (1, 2) => new[] { ranger, melee, melee, melee },
                (2, 1) => new[] { ranger, melee, melee, ranger, melee },
                (2, 2) => new[] { melee, ranger, ranger, melee, melee },
                (3, 1) => new[] { elite, ranger, melee },
                (3, 2) => new[] { elite, melee, melee, ranger },
                (BossRoom, _) => new[] { boss },
                _ => ForestRoute.Lineup(CurrentRoute, Wave, Pack, melee, ranger, elite)
            };
            Vector3[] candidates = { new(0,0,3.7f), new(-5,0,1), new(5,0,1), new(-6,0,-5),
                new(6,0,-5), new(0,0,-8), new(-8,0,4), new(8,0,4), new(0,0,9) };
            var points = new Vector3[types.Length];
            int n = 0;
            for (int i = 0; i < candidates.Length && n < types.Length; i++)
            {
                var point = candidates[(i + (Pack == 2 ? 3 : 0)) % candidates.Length];
                if ((point - player.transform.position).sqrMagnitude >= 16) points[n++] = point;
            }
            var group = new GameObject(RoomTitle);
            group.SetActive(false);
            group.transform.SetParent(transform, false);
            room = group.AddComponent<SingleCombatRoom>();
            room.ConfigureWave(player, cards, types, points, Wave < BossRoom && Pack == 1);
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
                    if (Wave < BossRoom && Pack == 1)
                    {
                        if (nextPackAt == 0) nextPackAt = Time.time + .75f;
                        if (Time.time >= nextPackAt) SpawnPack();
                    }
                    else if (Wave == 2)
                    {
                        supplied = cards.GetComponent<CardSlots>().TryEquip(reward);
                        State = Phase.Supply;
                    }
                    else if (Wave == BossRoom) State = Phase.Victory;
                    else if (Wave > 3)
                    {
                        var hp = player.Health;
                        float before = hp.CurrentHealth;
                        if (CurrentRoute != ForestRoute.Kind.Ridge)
                            hp.TryRestore(CurrentRoute == ForestRoute.Kind.Grove ? 8 : 12);
                        rewardMessage = CurrentRoute == ForestRoute.Kind.Ridge ? "" :
                            before < hp.CurrentHealth ? $"生命 +{hp.CurrentHealth-before:0}   " : "生命已满   ";
                        if (CurrentRoute != ForestRoute.Kind.Grove)
                            rewardMessage += slots.TryEquip(reward) ? "获得伤害卡" : "卡槽已满";
                        OpenRoute();
                    }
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
            if (State is Phase.Upgrade or Phase.Rest or Phase.Route)
            {
                if (keys.digit1Key.wasPressedThisFrame) Choose(0);
                else if (keys.digit2Key.wasPressedThisFrame) Choose(1);
                else if (keys.digit3Key.wasPressedThisFrame) Choose(2);
            }
            else if (keys.enterKey.wasPressedThisFrame || keys.rKey.wasPressedThisFrame) Choose(0);
        }

        private void OpenRoute()
        {
            if (Wave == BossRoom - 1)
            {
                State = Phase.Rest;
                return;
            }
            route.Roll(Wave);
            State = Phase.Route;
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
                    if (Wave == 3)
                    {
                        rewardMessage = build.Summary;
                        OpenRoute();
                        return;
                    }
                    break;
                case Phase.Route:
                    if (option is < 0 or > 1) return;
                    CurrentRoute = option == 0 ? route.Left : route.Right;
                    break;
                case Phase.Rest:
                    bool taken = option switch
                    {
                        0 => player.Health.TryRestore(player.Health.MaxHealth * .3f),
                        1 => slots.TryEquip(reward),
                        2 => build.TakeRandomBonus(),
                        _ => false
                    };
                    if (!taken) return;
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

        private int CardCount()
        {
            int count=0;
            for (int i=0; i<slots.Capacity; i++) if (slots.GetCard(i)) count++;
            return count;
        }

        private void RestOption(float center, float top, int index, string title, string detail, bool available)
        {
            var r = new Rect(center-423+index*285,top,276,112);
            bool hover = available && r.Contains(Event.current.mousePosition);
            Block(r, hover ? new Color(.12f,.34f,.34f) : new Color(.06f,.17f,.20f));
            var tint = available ? gold : Color.gray;
            Block(new Rect(r.x,r.y,r.width,3),tint);
            Label(new Rect(r.x,r.y+15,r.width,38),$"{index+1}  {title}",21,tint);
            Label(new Rect(r.x,r.y+58,r.width,34),detail,17,available ? Color.white : Color.gray);
            if (available && GUI.Button(r,GUIContent.none,GUIStyle.none)) Choose(index);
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
                float wait = combat.DashWait;
                Label(new Rect(286,24,132,42),wait>0 ? $"冲刺 {wait:0.00} 秒" : "冲刺就绪",16,wait>0 ? gold : mint);
                Label(new Rect(20,74,450,32),build.Summary,16,gold);
                if (combat.ChargedDamage > 0)
                    Label(new Rect(24,106,260,32),$"下一击 +{combat.ChargedDamage}",18,mint);
                Block(new Rect(24,24,260,48),dark);
                Block(new Rect(24,67,260*hp.CurrentHealth/hp.MaxHealth,5),mint);
                Label(new Rect(24,24,260,42),$"生命   {hp.CurrentHealth:0} / {hp.MaxHealth:0}",20,mint);
                // 选牌时给画面上沿的目标和锁定标记留出空间。
                if (!cards.IsPlaying)
                {
                    if (Wave < BossRoom)
                        Label(new Rect(x-150,54,300,30),nextPackAt > 0 ? "援军正在接近" : $"第 {Pack} / 2 波",17,mint);
                    Label(new Rect(x-205,16,410,42),$"{Wave:00} / {BossRoom}     {RoomTitle}     剩余 {room.AliveEnemyCount}",21,gold);
                    if (Wave == BossRoom)
                    {
                        var target = room.Enemies[0].GetComponent<Health>();
                        Block(new Rect(x-185,62,370,7), dark);
                        Block(new Rect(x-185,62,370*target.CurrentHealth/target.MaxHealth,7),gold);
                    }
                }
            }
            else if (State != Phase.Restarting)
            {
                Block(new Rect(0,0,w,h),new Color(0,.02f,.04f,.48f));
                Block(new Rect(x-440,y-163,880,326),dark);
                Label(new Rect(x-400,y-139,800,32),"F A T E R O G U E     /     暗 林 遗 迹",16,mint);
                string title = State switch {
                    Phase.Route => $"第 {Wave+1} 战 · 选择路线",
                    Phase.Rest => "决战前休整 · 三选一",
                    Phase.Title => "穿越暗林", Phase.Upgrade => "选择一项本局强化",
                    Phase.Supply => supplied ? "获得一张伤害卡" : "卡槽已满，保留原卡",
                    Phase.Victory => "遗迹已肃清", _ => "旅者陨落" };
                Label(new Rect(x-400,y-94,800,62),title,38,gold);
                Label(new Rect(x-420,y-25,840,50),State == Phase.Title
                    ? "WASD 移动   ·   左键连击   ·   空格冲刺   ·   F 展开并拖牌   ·   Esc 取消"
                    : State is Phase.Route or Phase.Rest
                    ? $"{rewardMessage}     生命 {player.Health.CurrentHealth:0}/{player.Health.MaxHealth:0}   ·   卡牌 {CardCount()}/{slots.Capacity}"
                    : $"第 {Wave} 战    " + (build.Summary.Length == 0 ? "选择你的战斗方向" : build.Summary),19,Color.white);
                if (State == Phase.Route)
                {
                    for (int i=0; i<2; i++)
                    {
                        var kind = i==0 ? route.Left : route.Right;
                        var box = new Rect(x-410+i*420,y+32,400,108);
                        bool hover = box.Contains(Event.current.mousePosition);
                        Block(box,hover ? new Color(.12f,.34f,.34f) : new Color(.06f,.17f,.20f));
                        var tint = kind==ForestRoute.Kind.Ruins ? gold : mint;
                        Block(new Rect(box.x,box.y,box.width,3),tint);
                        Label(new Rect(box.x,box.y+12,400,38),$"{i+1}  {ForestRoute.Title(kind)}",22,tint);
                        Label(new Rect(box.x,box.y+54,400,36),ForestRoute.Preview(kind),18,Color.white);
                        if (GUI.Button(box,GUIContent.none,GUIStyle.none)) Choose(i);
                    }
                }
                else if (State == Phase.Rest)
                {
                    var hp = player.Health;
                    float heal = Mathf.Min(hp.MaxHealth * .3f, hp.MaxHealth - hp.CurrentHealth);
                    int free = slots.Capacity - CardCount();
                    RestOption(x,y+32,0,"疗伤",heal > 0 ? $"生命 {hp.CurrentHealth:0} → {hp.CurrentHealth+heal:0}" : "生命已满",heal > 0);
                    RestOption(x,y+32,1,"补给",free > 0 ? "获得一张伤害卡" : "卡槽已满",free > 0);
                    RestOption(x,y+32,2,"领悟","随机获得一项未拥有的强化",true);
                }
                else if (State == Phase.Upgrade)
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

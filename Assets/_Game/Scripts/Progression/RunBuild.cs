using System;
using System.Collections.Generic;
using System.Linq;

namespace FateRogue.Progression
{
    public sealed class RunBuild
    {
        public enum Path { Blade, Dash, Card }
        public enum Perk { Quick, Heavy, Reach, Fleet, Ambush, Slip, Infuse, Rewind, Draw }

        public readonly struct Choice
        {
            public readonly Perk Id;
            public readonly Path Family;
            public readonly string Name, Effect;
            public Choice(Perk id, Path family, string name, string effect)
                => (Id, Family, Name, Effect) = (id, family, name, effect);
        }

        private static readonly Choice[] Pool =
        {
            new(Perk.Quick, Path.Blade, "疾刃", "攻击速度 +25%"),
            new(Perk.Heavy, Path.Blade, "断岳", "第三击伤害 +60%"),
            new(Perk.Reach, Path.Blade, "剑风", "第三击范围扩大 1 米"),
            new(Perk.Fleet, Path.Dash, "逐风", "冲刺冷却缩短 25%"),
            new(Perk.Ambush, Path.Dash, "掠影", "冲刺斩伤害 +65%"),
            new(Perk.Slip, Path.Dash, "虚步", "冲刺无敌延长 0.04 秒"),
            new(Perk.Infuse, Path.Card, "铭印", "出牌后下次命中 +25 伤害"),
            new(Perk.Rewind, Path.Card, "回溯", "出牌刷新冲刺冷却"),
            new(Perk.Draw, Path.Card, "织命", "每 3 次第三击命中补一张牌")
        };

        private readonly Random random;
        private readonly List<Choice> owned = new();
        private readonly List<Choice> offers = new();
        public IReadOnlyList<Choice> Offers => offers;
        public string Summary { get; private set; } = "";
        public bool Has(Perk id) => owned.Exists(p => p.Id == id);
        public bool Paired(Path path)
        {
            int count = 0;
            foreach (var item in owned)
                if (item.Family == path && ++count == 2) return true;
            return false;
        }
        public bool Links(Choice item) => owned.Count == 1 && owned[0].Family == item.Family;

        public static string FamilyName(Path path) => path switch
        {
            Path.Blade => "连击", Path.Dash => "冲刺", _ => "卡牌"
        };

        public static string Bonus(Path path) => path switch
        {
            Path.Blade => "第三击全周横扫", Path.Dash => "冲刺斩命中返还 0.3 秒冷却", _ => "出牌后下次命中额外 +40"
        };

        public RunBuild(int seed) => random = new Random(seed);

        public void Roll()
        {
            if (offers.Count > 0 || owned.Count >= 2) return;
            var available = Pool.Where(p => !Has(p.Id)).ToList();
            void Pick(Path path)
            {
                var group = available.FindAll(p => p.Family == path);
                var item = group[random.Next(group.Count)];
                offers.Add(item);
                available.Remove(item);
            }
            // 两轮均保留不同方向。第二轮未抽到联动时，从另外两系补足第三个选项。
            foreach (Path family in Enum.GetValues(typeof(Path)))
                if (owned.Count == 0 || owned[0].Family != family || random.Next(4) != 0)
                    Pick(family);
            if (offers.Count < 3)
            {
                var others = available.FindAll(p => !Links(p));
                offers.Add(others[random.Next(others.Count)]);
            }
            for (int i = offers.Count - 1; i > 0; --i)
            {
                int j = random.Next(i + 1);
                (offers[i], offers[j]) = (offers[j], offers[i]);
            }
        }

        public bool Take(int index)
        {
            if (index < 0 || index >= offers.Count) return false;
            var choice = offers[index];
            offers.Clear();
            Add(choice);
            return true;
        }

        public bool TakeRandomBonus()
        {
            if (owned.Count != 2 || offers.Count != 0) return false;
            var remaining = Pool.Where(p => !Has(p.Id)).ToArray();
            Add(remaining[random.Next(remaining.Length)]);
            return true;
        }

        private void Add(Choice choice)
        {
            owned.Add(choice);
            Summary = string.Join("  +  ", owned.Select(p => p.Name));
            foreach (Path family in Enum.GetValues(typeof(Path)))
                if (Paired(family)) Summary += "  ·  " + Bonus(family);
        }
    }
}

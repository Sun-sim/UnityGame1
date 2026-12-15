using System;
using FateRogue.Enemy;

namespace FateRogue.Rooms
{
    // 每三次岔路，各有一次不出现某类房间。预先抽取，界面刷新不会重抽。
    public sealed class ForestRoute
    {
        public const int BossRoom = 10;
        public enum Kind { Grove, Ridge, Ruins }
        private readonly Kind[] omitted = new Kind[3];
        private readonly Random random = new(Guid.NewGuid().GetHashCode());
        public Kind Left { get; private set; }
        public Kind Right { get; private set; }

        public void Roll(int cleared)
        {
            int index = (cleared - 3) % 3;
            if (index == 0)
            {
                omitted[0] = Kind.Grove;
                omitted[1] = Kind.Ridge;
                omitted[2] = Kind.Ruins;
                for (int i=2; i>0; --i)
                {
                    int j=random.Next(i+1);
                    (omitted[i],omitted[j])=(omitted[j],omitted[i]);
                }
            }
            int skip=(int)omitted[index];
            int offset=random.Next(1,3);
            Left=(Kind)((skip+offset)%3);
            Right=(Kind)((skip+3-offset)%3);
        }

        public static string Title(Kind kind) => kind switch
        {
            Kind.Grove => "荆棘林地", Kind.Ridge => "风啸高地", _ => "失落神殿"
        };

        public static string Preview(Kind kind) => kind switch
        {
            Kind.Grove => "近战围攻  ·  恢复 8 点生命",
            Kind.Ridge => "射手交叉火力  ·  补一张牌",
            _ => "精英突袭  ·  恢复 12 点生命并补一张牌"
        };

        internal static EnemyController[] Lineup(Kind kind, int room, int pack,
            EnemyController melee, EnemyController ranger, EnemyController elite)
        {
            bool late = room >= 7;
            return (kind, pack) switch
            {
                (Kind.Grove, 1) => new[] { melee, melee, melee, melee, melee },
                (Kind.Grove, _) => new[] { melee, melee, melee, melee, late ? elite : ranger },
                (Kind.Ridge, 1) => new[] { ranger, melee, ranger, melee },
                (Kind.Ridge, _) => new[] { melee, ranger, ranger, melee, late ? ranger : melee },
                (Kind.Ruins, 1) => new[] { elite, melee, ranger, melee },
                _ => new[] { elite, ranger, melee, late ? elite : melee, ranger }
            };
        }
    }
}

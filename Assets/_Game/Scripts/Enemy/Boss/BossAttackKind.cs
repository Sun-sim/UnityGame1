namespace FateRogue.Enemy
{
    /// <summary>
    /// 苔冠守卫的六种招式。枚举顺序同时用作冷却数组下标，新增招式时不要插队。
    /// </summary>
    public enum BossAttackKind
    {
        Sweep = 0,
        Slam = 1,
        Fan = 2,
        Charge = 3,
        Ring = 4,
        TripleBough = 5
    }
}

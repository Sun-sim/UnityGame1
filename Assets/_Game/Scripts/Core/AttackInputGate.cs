namespace FateRogue.Core
{
    // 每帧采样，即使暂停也记录放开。出牌期间按住的左键须先松开。
    public sealed class AttackInputGate
    {
        private bool blocked;

        public bool Sample(bool held, bool cardOwnsInput)
        {
            if (!held)
                blocked = false;
            else if (cardOwnsInput)
                blocked = true;

            return held && !blocked;
        }
    }
}

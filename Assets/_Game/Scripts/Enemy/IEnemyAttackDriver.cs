using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Enemy
{
    // 根节点只挂一个驱动。EnemyController 负责目标、缩放时间与死亡通知。
    public interface IEnemyAttackDriver
    {
        void Tick(Transform target, IDamageable receiver, double now, bool beingPushed);
        // 允许重复调用。驱动自身禁用时也应清理预警和在途攻击。
        void Clear();
    }
}

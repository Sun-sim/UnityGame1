using FateRogue.Combat;
using UnityEngine;

namespace FateRogue.Enemy
{
    /// <summary>
    /// 复用 BossOrb 的单轮弹幕。所有弹珠在构造时预生成，发射只做位置与开关更新。
    /// 一轮弹幕至多对玩家调用一次 TryApplyDamage；即使冲刺无敌令该次调用被拒绝，
    /// 整轮弹幕也会被消耗，避免“穿过第一颗又被同轮后续弹珠命中”的双重结算。
    /// </summary>
    internal sealed class BossProjectileField
    {
        private const int MaxCapacity = 12;
        private const int HitBuffer = 16;

        private readonly Transform container;
        private readonly Transform[] orbs;
        private readonly Vector3[] positions;
        private readonly Vector3[] directions;
        private readonly float[] remaining;
        private readonly bool[] active;
        private readonly RaycastHit[] hits = new RaycastHit[HitBuffer];
        private int activeCount;
        private int capacity;
        private float speed;
        private float radius;
        private float damage;
        private bool waveActive;

        internal BossProjectileField(Transform owner, GameObject orbPrefab, Material orbMaterial, int capacity = MaxCapacity)
        {
            this.capacity = Mathf.Clamp(capacity, 1, MaxCapacity);
            var root = new GameObject("苔冠守卫弹幕");
            container = root.transform;
            container.SetParent(owner, false);
            orbs = new Transform[this.capacity];
            positions = new Vector3[this.capacity];
            directions = new Vector3[this.capacity];
            remaining = new float[this.capacity];
            active = new bool[this.capacity];
            for (int index = 0; index < this.capacity; index++)
            {
                GameObject orb;
                if (orbPrefab)
                    orb = Object.Instantiate(orbPrefab, container);
                else
                    orb = new GameObject("BossOrb");
                orb.name = orbPrefab ? orbPrefab.name + "(Clone)" : "BossOrb";
                orb.transform.SetParent(container, false);
                if (orbMaterial)
                {
                    var renderer = orb.GetComponentInChildren<MeshRenderer>();
                    if (renderer)
                        renderer.sharedMaterial = orbMaterial;
                }
                orb.SetActive(false);
                orbs[index] = orb.transform;
            }
        }

        internal bool IsActive => waveActive;
        internal int ActiveCount => activeCount;

        internal void LaunchFan(Vector3 origin, Vector3 forward, int count, float spreadDegrees,
            float speed, float range, float radius, float damage)
        {
            Clear();
            count = Mathf.Clamp(count, 1, capacity);
            float spread = Mathf.Clamp(spreadDegrees, 0f, 180f);
            float step = count > 1 ? spread / (count - 1) : 0f;
            float half = spread * .5f;
            for (int index = 0; index < count; index++)
            {
                float degrees = count > 1 ? -half + step * index : 0f;
                Activate(index, origin, Rotate(forward, degrees), range);
            }
            BeginWave(speed, radius, damage);
        }

        internal void LaunchRing(Vector3 origin, Vector3 forward, int groupCount, int orbsPerGroup,
            float orbSpacingDegrees, float groupSpacingDegrees, float startRadius, float maxRadius,
            float speed, float radius, float damage)
        {
            Clear();
            groupCount = Mathf.Clamp(groupCount, 1, 3);
            orbsPerGroup = Mathf.Clamp(orbsPerGroup, 1, 3);
            int index = 0;
            float halfSpan = (orbsPerGroup - 1) * orbSpacingDegrees * .5f;
            for (int group = 0; group < groupCount; group++)
            {
                for (int orbIndex = 0; orbIndex < orbsPerGroup && index < capacity; orbIndex++)
                {
                    float degrees = group * groupSpacingDegrees - halfSpan + orbIndex * orbSpacingDegrees;
                    Vector3 direction = Rotate(forward, degrees);
                    Activate(index++, origin + direction * startRadius, direction, maxRadius - startRadius);
                }
            }
            if (index > 0)
                BeginWave(speed, radius, damage);
            else
                Clear();
        }

        private void Activate(int index, Vector3 position, Vector3 direction, float distance)
        {
            positions[index] = position;
            directions[index] = direction;
            remaining[index] = Mathf.Max(0f, distance);
            active[index] = true;
            activeCount++;
            orbs[index].position = position;
            orbs[index].gameObject.SetActive(true);
        }

        private void BeginWave(float waveSpeed, float orbRadius, float waveDamage)
        {
            speed = Mathf.Max(0f, waveSpeed);
            radius = Mathf.Max(0f, orbRadius);
            damage = Mathf.Max(0f, waveDamage);
            waveActive = activeCount > 0;
        }

        /// <summary>
        /// 推进一轮弹幕。返回 true 表示本轮已经结束（命中、目标丢失或已清理），
        /// 调用方应立即结束本帧的驱动更新，避免结算后继续写已被清空的状态。
        /// </summary>
        internal bool Advance(Transform target, IDamageable receiver)
        {
            if (!waveActive)
                return false;
            if (!target || receiver == null)
            {
                Clear();
                return true;
            }
            if (Time.deltaTime <= 0f || speed <= 0f)
                return false;

            bool targetHit = false;
            float frameDistance = speed * Time.deltaTime;
            for (int index = 0; index < capacity; index++)
            {
                if (!active[index])
                    continue;
                float step = Mathf.Min(frameDistance, remaining[index]);
                if (step <= 0f)
                {
                    Deactivate(index);
                    continue;
                }

                int count = Physics.SphereCastNonAlloc(positions[index], radius, directions[index], hits, step,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float closest = float.PositiveInfinity;
                bool hitTarget = false;
                for (int hitIndex = 0; hitIndex < count; hitIndex++)
                {
                    RaycastHit hit = hits[hitIndex];
                    if (!hit.collider || hit.collider.GetComponentInParent<EnemyController>())
                        continue;
                    if (hit.distance < closest)
                    {
                        closest = hit.distance;
                        hitTarget = target && (hit.transform == target || hit.transform.IsChildOf(target));
                    }
                }

                if (hitTarget)
                {
                    targetHit = true;
                    break;
                }
                if (!float.IsPositiveInfinity(closest))
                {
                    Deactivate(index);
                    continue;
                }

                remaining[index] -= step;
                positions[index] += directions[index] * step;
                if (remaining[index] <= 0f)
                    Deactivate(index);
                else
                    orbs[index].position = positions[index];
            }

            if (targetHit)
            {
                Clear();
                if (receiver != null)
                    receiver.TryApplyDamage(damage);
                return true;
            }
            if (activeCount == 0)
                waveActive = false;
            return false;
        }

        internal void Clear()
        {
            for (int index = 0; index < capacity; index++)
                Deactivate(index);
            activeCount = 0;
            waveActive = false;
        }

        private void Deactivate(int index)
        {
            if (index < 0 || index >= capacity)
                return;
            if (active[index])
            {
                active[index] = false;
                activeCount--;
            }
            if (orbs[index] && orbs[index].gameObject.activeSelf)
                orbs[index].gameObject.SetActive(false);
            remaining[index] = 0f;
        }

        private static Vector3 Rotate(Vector3 forward, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            return new Vector3(forward.x * cos + forward.z * sin, 0f, forward.z * cos - forward.x * sin);
        }
    }
}

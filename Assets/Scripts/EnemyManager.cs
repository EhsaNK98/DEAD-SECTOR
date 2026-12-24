using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    public sealed class EnemyManager : MonoBehaviour
    {
        public readonly List<EnemyAI> enemies = new List<EnemyAI>();
        public GameRuntime runtime;
        private bool spawned;

        public void Initialize(GameRuntime owner)
        {
            runtime = owner;
        }

        public void Spawn()
        {
            if (spawned || runtime == null || runtime.World == null)
                return;
            spawned = true;
            int index = 0;
            foreach (Vector3 spawn in runtime.World.enemySpawns)
            {
                GameObject root = new GameObject("Infected " + index);
                root.transform.SetParent(transform, false);
                root.transform.position = spawn;
                EnemyAI enemy = root.AddComponent<EnemyAI>();
                EnemyKind kind = index % 5 == 3 ? EnemyKind.Screamer : index % 4 == 2 ? EnemyKind.Brute : index % 3 == 1 ? EnemyKind.Runner : EnemyKind.Walker;
                enemy.Initialize(runtime, kind, spawn);
                enemies.Add(enemy);
                index++;
            }
        }

        public void ResetRaid()
        {
            Spawn();
            foreach (EnemyAI enemy in enemies)
                enemy.ResetForRaid();
        }

        public void SetActive(bool active)
        {
            foreach (EnemyAI enemy in enemies)
                if (enemy != null)
                    enemy.gameObject.SetActive(active);
        }

        public EnemyAI FindNearest(Vector3 position, float maxDistance)
        {
            EnemyAI nearest = null;
            float nearestDistance = maxDistance;
            foreach (EnemyAI enemy in enemies)
            {
                if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.state == AIState.Dead)
                    continue;
                float distance = Vector3.Distance(position, enemy.transform.position);
                if (distance <= nearestDistance)
                {
                    nearest = enemy;
                    nearestDistance = distance;
                }
            }
            return nearest;
        }

        public bool RaycastShot(Vector3 origin, Vector3 direction, float range, bool aimAssist, out EnemyAI target, out Vector3 hitPoint)
        {
            target = null;
            hitPoint = origin + direction.normalized * range;
            direction = direction.normalized;
            RaycastHit hit;
            if (Physics.Raycast(origin, direction, out hit, range, 1 << 9))
            {
                EnemyAI enemy = hit.transform.GetComponentInParent<EnemyAI>();
                if (enemy != null && enemy.state != AIState.Dead)
                {
                    target = enemy;
                    hitPoint = hit.point;
                    return true;
                }
            }
            if (!aimAssist || HasWorldObstacle(origin, direction, range))
                return false;
            float bestAngle = 14f;
            float bestDistance = range;
            foreach (EnemyAI enemy in enemies)
            {
                if (enemy == null || !enemy.gameObject.activeInHierarchy || enemy.state == AIState.Dead)
                    continue;
                Vector3 toEnemy = enemy.transform.position + Vector3.up * 1.0f - origin;
                float distance = toEnemy.magnitude;
                if (distance > range || distance < 0.1f)
                    continue;
                float angle = Vector3.Angle(direction, toEnemy.normalized);
                if (angle < bestAngle && distance < bestDistance + 2f)
                {
                    bestAngle = angle;
                    bestDistance = distance;
                    target = enemy;
                    hitPoint = enemy.transform.position + Vector3.up;
                }
            }
            return target != null;
        }

        private bool HasWorldObstacle(Vector3 origin, Vector3 direction, float range)
        {
            RaycastHit hit;
            if (!Physics.Raycast(origin, direction, out hit, range, 1 << 0))
                return false;
            return hit.distance < range - 0.25f;
        }

        public void Alert(Vector3 position, float radius)
        {
            foreach (EnemyAI enemy in enemies)
                if (enemy != null && enemy.gameObject.activeInHierarchy)
                    enemy.HearNoise(position, radius);
        }
    }
}

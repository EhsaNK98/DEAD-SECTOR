using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DeadSector
{
    public sealed class RuntimePhysicsTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in objects)
                if (item != null)
                    Object.DestroyImmediate(item);
            objects.Clear();
        }

        private GameObject Track(GameObject item)
        {
            objects.Add(item);
            return item;
        }

        [Test]
        public void RuntimePrimitivesHaveRequiredComponents()
        {
            GameObject cube = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            GameObject sphere = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            GameObject capsule = Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));

            Assert.IsNotNull(cube.GetComponent<MeshFilter>());
            Assert.IsNotNull(cube.GetComponent<MeshRenderer>());
            Assert.IsNotNull(cube.GetComponent<BoxCollider>());
            Assert.IsNotNull(sphere.GetComponent<SphereCollider>());
            Assert.IsNotNull(capsule.GetComponent<CapsuleCollider>());
        }

        [Test]
        public void GameplayLayersUseNamedLayersOrConfiguredFallbacks()
        {
            AssertLayer("Player", 9, GameLayers.Player);
            AssertLayer("Infected", 10, GameLayers.Infected);
            AssertLayer("Default", 0, GameLayers.World);
            Assert.GreaterOrEqual(GameLayers.Player, 0);
            Assert.GreaterOrEqual(GameLayers.Infected, 0);
        }

        [Test]
        public void EnemySpawnsLeaveInitialPlayerAreaClear()
        {
            GameObject worldObject = Track(new GameObject("Test Sector World"));
            ProceduralWorld world = worldObject.AddComponent<ProceduralWorld>();
            world.Build();

            Assert.IsNotEmpty(world.enemySpawns);
            foreach (Vector3 spawn in world.enemySpawns)
            {
                Assert.Greater(Vector3.Distance(spawn, Vector3.zero), 10f,
                    $"Enemy spawn {spawn} is too close to the player start.");
            }
        }

        private static void AssertLayer(string name, int fallback, int actual)
        {
            int named = LayerMask.NameToLayer(name);
            // Some batch-mode Unity runs do not expose custom layer names even
            // though TagManager.asset contains them. The structural validator
            // checks those indices; gameplay intentionally uses the same fallback.
            int expected = named >= 0 ? named : fallback;
            Assert.AreEqual(expected, actual, $"{name} lookup returned {named}; configured fallback is {fallback}.");
        }

        [UnityTest]
        public IEnumerator ShotRaycastHonorsNearestWorldHit()
        {
            GameObject managerObject = Track(new GameObject("Test Enemy Manager"));
            EnemyManager manager = managerObject.AddComponent<EnemyManager>();
            GameObject enemyObject = Track(new GameObject("Test Infected"));
            EnemyAI enemy = enemyObject.AddComponent<EnemyAI>();
            enemy.Initialize(null, EnemyKind.Walker, new Vector3(0f, 0f, 5f));
            manager.enemies.Add(enemy);
            Physics.SyncTransforms();
            yield return null;
            Physics.SyncTransforms();

            EnemyAI target;
            Vector3 hitPoint;
            bool hit = manager.RaycastShot(new Vector3(0f, 1.1f, 0f), Vector3.forward, 10f, false, out target, out hitPoint);
            Assert.IsTrue(hit, "The enemy hitbox should be queryable.");
            Assert.AreSame(enemy, target);

            GameObject wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            wall.name = "Test Wall";
            wall.transform.position = new Vector3(0f, 1.1f, 2.5f);
            wall.transform.localScale = new Vector3(2f, 2f, 0.2f);
            wall.layer = GameLayers.World;
            Physics.SyncTransforms();
            yield return null;
            Physics.SyncTransforms();

            hit = manager.RaycastShot(new Vector3(0f, 1.1f, 0f), Vector3.forward, 10f, false, out target, out hitPoint);
            Assert.IsFalse(hit, "A wall in front of an enemy must block the shot.");
            Assert.IsNull(target);
        }
    }
}

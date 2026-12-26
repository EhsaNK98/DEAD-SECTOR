using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    /// <summary>
    /// Builds the original DEAD-SECTOR sector from project-owned primitive geometry.
    /// The layout is deterministic so saves and map knowledge remain consistent.
    /// </summary>
    public sealed class ProceduralWorld : MonoBehaviour
    {
        public readonly List<LootContainer> containers = new List<LootContainer>();
        public readonly List<ExtractionPoint> extractionPoints = new List<ExtractionPoint>();
        public readonly List<Vector3> enemySpawns = new List<Vector3>();

        private readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
        private Material materialTemplate;
        private bool materialTemplateLoaded;
        private bool built;

        public void Build()
        {
            if (built)
                return;
            built = true;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.12f, 0.15f, 0.16f);
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.ambientLight = new Color(0.28f, 0.32f, 0.34f);

            CreateLighting();
            CreateGroundAndRoads();
            CreateBuildings();
            CreateWrecksAndDebris();
            CreatePointsOfInterest();
            CreateBoundaries();
        }

        private void CreateLighting()
        {
            GameObject lightObject = new GameObject("Sector Sun");
            lightObject.transform.SetParent(transform, false);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.82f, 0.62f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static float Range(System.Random random, float minimum, float maximum)
        {
            return minimum + (float)random.NextDouble() * (maximum - minimum);
        }

        private void CreateGroundAndRoads()
        {
            CreateBox("Cracked Ground", new Vector3(0f, -0.3f, 0f), new Vector3(64f, 0.6f, 64f), new Color(0.19f, 0.21f, 0.20f), true);
            CreateBox("North Road", new Vector3(0f, 0.015f, -8f), new Vector3(58f, 0.03f, 5f), new Color(0.12f, 0.13f, 0.14f), false);
            CreateBox("East Road", new Vector3(10f, 0.02f, 0f), new Vector3(5f, 0.04f, 58f), new Color(0.12f, 0.13f, 0.14f), false);
            for (int i = -24; i <= 24; i += 6)
            {
                CreateBox("Road Marking", new Vector3(i, 0.045f, -8f), new Vector3(2.2f, 0.02f, 0.16f), new Color(0.55f, 0.48f, 0.25f), false);
            }
            // Puddles and rubble break up the large ground plane without external textures.
            System.Random random = new System.Random(41);
            for (int i = 0; i < 42; i++)
            {
                Vector3 position = new Vector3(Range(random, -27f, 27f), 0.04f, Range(random, -27f, 27f));
                CreateBox("Rubble", position, new Vector3(Range(random, 0.2f, 0.8f), Range(random, 0.1f, 0.35f), Range(random, 0.2f, 0.7f)), new Color(0.25f, 0.26f, 0.24f), false);
            }
        }

        private void CreateBuildings()
        {
            CreateBuilding("Relay Station", new Vector3(-15f, 0f, -17f), new Vector3(9f, 3.8f, 8f), new Color(0.29f, 0.32f, 0.30f));
            CreateBuilding("Water Treatment", new Vector3(17f, 0f, -16f), new Vector3(10f, 4.5f, 8f), new Color(0.26f, 0.30f, 0.32f));
            CreateBuilding("Collapsed Apartments", new Vector3(-17f, 0f, 15f), new Vector3(10f, 5.5f, 9f), new Color(0.34f, 0.29f, 0.25f));
            CreateBuilding("Research Annex", new Vector3(18f, 0f, 17f), new Vector3(9f, 4.0f, 9f), new Color(0.25f, 0.34f, 0.32f));
            CreateBuilding("Transit Shelter", new Vector3(0f, 0f, 20f), new Vector3(7f, 2.8f, 5f), new Color(0.30f, 0.31f, 0.29f));
        }

        private void CreateBuilding(string name, Vector3 center, Vector3 size, Color color)
        {
            float height = size.y;
            float thickness = 0.35f;
            CreateBox(name + " Floor", center + new Vector3(0f, 0.04f, 0f), new Vector3(size.x, 0.08f, size.z), color * 0.65f, false);
            CreateBox(name + " West Wall", center + new Vector3(-size.x * 0.5f, height * 0.5f, 0f), new Vector3(thickness, height, size.z), color, true);
            CreateBox(name + " East Wall", center + new Vector3(size.x * 0.5f, height * 0.5f, 0f), new Vector3(thickness, height, size.z), color, true);
            CreateBox(name + " North Wall", center + new Vector3(0f, height * 0.5f, -size.z * 0.5f), new Vector3(size.x, height, thickness), color, true);
            // The south wall has a doorway, creating a readable route into each structure.
            float doorWidth = 2.2f;
            float sideWidth = (size.x - doorWidth) * 0.5f;
            CreateBox(name + " South Wall Left", center + new Vector3(-(doorWidth + sideWidth) * 0.5f, height * 0.5f, size.z * 0.5f), new Vector3(sideWidth, height, thickness), color, true);
            CreateBox(name + " South Wall Right", center + new Vector3((doorWidth + sideWidth) * 0.5f, height * 0.5f, size.z * 0.5f), new Vector3(sideWidth, height, thickness), color, true);
            CreateBox(name + " Broken Roof", center + new Vector3(-size.x * 0.18f, height + 0.12f, -size.z * 0.15f), new Vector3(size.x * 0.58f, 0.22f, size.z * 0.62f), color * 0.75f, true);
            CreateBox(name + " Warning Light", center + new Vector3(size.x * 0.35f, height * 0.72f, size.z * 0.52f), new Vector3(0.22f, 0.22f, 0.12f), new Color(0.9f, 0.25f, 0.08f), false, true);
        }

        private void CreateWrecksAndDebris()
        {
            CreateWreck(new Vector3(-5f, 0f, -8f), 0.2f);
            CreateWreck(new Vector3(13f, 0f, 7f), -0.5f);
            CreateWreck(new Vector3(-10f, 0f, 7f), 1.1f);
            System.Random random = new System.Random(99);
            for (int i = 0; i < 18; i++)
            {
                Vector3 position = new Vector3(Range(random, -25f, 25f), 0.6f, Range(random, -25f, 25f));
                CreateBox("Concrete Barrier", position, new Vector3(Range(random, 0.8f, 2.0f), Range(random, 0.5f, 1.1f), 0.45f), new Color(0.38f, 0.38f, 0.34f), true);
            }
        }

        private void CreateWreck(Vector3 position, float rotation)
        {
            GameObject root = new GameObject("Abandoned Vehicle");
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            root.transform.rotation = Quaternion.Euler(0f, rotation * 57.2958f, 0f);
            CreateChildBox(root, "Vehicle Body", new Vector3(0f, 0.65f, 0f), new Vector3(2.2f, 0.75f, 4.0f), new Color(0.24f, 0.28f, 0.27f), true);
            CreateChildBox(root, "Vehicle Cabin", new Vector3(0f, 1.25f, -0.35f), new Vector3(1.8f, 0.65f, 1.8f), new Color(0.16f, 0.20f, 0.21f), true);
            CreateChildBox(root, "Vehicle Glass", new Vector3(0f, 1.42f, 0.58f), new Vector3(1.5f, 0.38f, 0.08f), new Color(0.18f, 0.35f, 0.38f), false, true);
        }

        private void CreatePointsOfInterest()
        {
            AddContainer("relay_cache", 1, new Vector3(-15f, 0.6f, -17f));
            AddContainer("treatment_cache", 1, new Vector3(17f, 0.6f, -16f));
            AddContainer("apartment_cache", 2, new Vector3(-17f, 0.6f, 15f));
            AddContainer("annex_cache", 2, new Vector3(18f, 0.6f, 17f));
            AddContainer("transit_cache", 0, new Vector3(0f, 0.6f, 20f));
            AddContainer("road_cache", 0, new Vector3(7f, 0.6f, -8f));
            AddContainer("secure_cache", 0, new Vector3(3f, 0.6f, 3f), true);

            AddExtraction("north_gate", new Vector3(-25f, 0.1f, -25f));
            AddExtraction("research_lift", new Vector3(25f, 0.1f, 25f));

            enemySpawns.Add(new Vector3(-7f, 0f, -15f));
            enemySpawns.Add(new Vector3(8f, 0f, -15f));
            enemySpawns.Add(new Vector3(-8f, 0f, 12f));
            enemySpawns.Add(new Vector3(8f, 0f, 14f));
            // Keep the raid start outside the nearest infected's detection range.
            enemySpawns.Add(new Vector3(0f, 0f, -12f));
            enemySpawns.Add(new Vector3(22f, 0f, 2f));
            enemySpawns.Add(new Vector3(-22f, 0f, 2f));
            enemySpawns.Add(new Vector3(2f, 0f, 25f));
            enemySpawns.Add(new Vector3(-2f, 0f, -25f));
            enemySpawns.Add(new Vector3(14f, 0f, 23f));
        }

        private void CreateBoundaries()
        {
            Color color = new Color(0.22f, 0.24f, 0.23f);
            CreateBox("North Boundary", new Vector3(0f, 1.5f, -31f), new Vector3(64f, 3f, 1f), color, true);
            CreateBox("South Boundary", new Vector3(0f, 1.5f, 31f), new Vector3(64f, 3f, 1f), color, true);
            CreateBox("West Boundary", new Vector3(-31f, 1.5f, 0f), new Vector3(1f, 3f, 64f), color, true);
            CreateBox("East Boundary", new Vector3(31f, 1.5f, 0f), new Vector3(1f, 3f, 64f), color, true);
        }

        private void AddContainer(string id, int tier, Vector3 position, bool secure = false)
        {
            GameObject root = new GameObject("Loot Container: " + id);
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            LootContainer container = root.AddComponent<LootContainer>();
            container.Initialize(null, id, tier);
            container.secureContainer = secure;
            CreateChildBox(root, "Crate", new Vector3(0f, 0.0f, 0f), new Vector3(1.1f, 0.8f, 0.9f), new Color(0.36f, 0.29f, 0.18f), true);
            CreateChildBox(root, "Crate Marker", new Vector3(0f, 0.48f, 0f), new Vector3(0.35f, 0.08f, 0.35f), new Color(0.95f, 0.62f, 0.12f), false, true);
            containers.Add(container);
        }

        private void AddExtraction(string id, Vector3 position)
        {
            GameObject root = new GameObject("Extraction: " + id);
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            ExtractionPoint point = root.AddComponent<ExtractionPoint>();
            point.Initialize(null, id);
            CreateChildBox(root, "Extraction Pad", new Vector3(0f, 0.05f, 0f), new Vector3(3.2f, 0.1f, 3.2f), new Color(0.10f, 0.30f, 0.27f), false);
            CreateChildBox(root, "Extraction Beacon", new Vector3(0f, 1.5f, 0f), new Vector3(0.22f, 3f, 0.22f), new Color(0.15f, 0.95f, 0.65f), false, true);
            Light beaconLight = root.AddComponent<Light>();
            beaconLight.type = LightType.Point;
            beaconLight.color = new Color(0.15f, 1.0f, 0.65f);
            beaconLight.intensity = 2.5f;
            beaconLight.range = 8f;
            beaconLight.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            extractionPoints.Add(point);
        }

        public GameObject CreateBox(string name, Vector3 position, Vector3 scale, Color color, bool withCollider, bool emissive = false)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            return CreateChildBox(root, name, Vector3.zero, scale, color, withCollider, emissive);
        }

        private GameObject CreateChildBox(GameObject parent, string name, Vector3 localPosition, Vector3 scale, Color color, bool withCollider, bool emissive = false)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent.transform, false);
            box.transform.localPosition = localPosition;
            box.transform.localScale = scale;
            if (!withCollider)
            {
                Collider collider = box.GetComponent<Collider>();
                if (collider != null)
                    Destroy(collider);
            }
            Renderer renderer = box.GetComponent<Renderer>();
            Material material = GetMaterial(color, emissive);
            if (renderer != null && material != null)
                renderer.sharedMaterial = material;
            return box;
        }

        public Material GetMaterial(Color color, bool emissive = false)
        {
            string key = color.ToString() + (emissive ? "-emissive" : "-matte");
            Material material;
            if (materialCache.TryGetValue(key, out material))
                return material;
            try
            {
                material = CreateMaterial();
            }
            catch (System.Exception exception)
            {
                Debug.LogError("DEAD-SECTOR could not create a material: " + exception);
                materialCache.Add(key, null);
                return null;
            }
            if (material == null)
            {
                Debug.LogError("DEAD-SECTOR could not find a supported shader; keeping the primitive default material.");
                materialCache.Add(key, null);
                return null;
            }
            material.name = "DEAD-SECTOR " + key;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);
            if (emissive)
            {
                if (material.HasProperty("_EmissionColor"))
                    material.SetColor("_EmissionColor", color * 1.8f);
                if (material.HasProperty("_EmissionEnabled"))
                    material.SetFloat("_EmissionEnabled", 1f);
                material.EnableKeyword("_EMISSION");
            }
            materialCache.Add(key, material);
            return material;
        }

        private Material CreateMaterial()
        {
            if (!materialTemplateLoaded)
            {
                // Resources inclusion preserves the shader even when the scene has no serialized renderer.
                materialTemplate = Resources.Load<Material>("DEAD-SECTOR-Material");
                materialTemplateLoaded = true;
            }
            if (materialTemplate != null)
                return new Material(materialTemplate);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            if (shader == null)
                shader = Shader.Find("Unlit/Color");
            return shader != null ? new Material(shader) : null;
        }

        public void ResetRaid()
        {
            foreach (LootContainer container in containers)
                container.ResetContainer();
            foreach (ExtractionPoint point in extractionPoints)
                point.ResetPoint();
        }

        public void AttachRuntime(GameRuntime runtime)
        {
            foreach (LootContainer container in containers)
                container.runtime = runtime;
            foreach (ExtractionPoint point in extractionPoints)
                point.runtime = runtime;
        }
    }
}

using System;
using System.Collections.Generic;

namespace DeadSector
{
    [Serializable]
    public sealed class GraphicsSettingsData
    {
        public int preset = 2;
        public float resolutionScale = 0.85f;
        public int shadowQuality = 1;
        public int textureQuality = 1;
        public int effectsQuality = 1;
        public int antiAliasing = 0;
        public bool postProcessing = true;
        public int frameRateLimit = 60;
        public bool dynamicResolution = true;
        public float masterVolume = 0.8f;
        public float musicVolume = 0.45f;
        public float effectsVolume = 0.8f;
    }

    [Serializable]
    public sealed class RaidSave
    {
        public InventoryData carried = new InventoryData(6, 6);
        public InventoryData secure = new InventoryData(4, 4);
        public float raidTime;
        public float playerHealth = 100f;
        public float playerX;
        public float playerY;
        public float playerZ;
        public string weaponId = "m9_sidearm";
        public int magazine = 12;
        public int kills;
        public List<string> searchedContainers = new List<string>();
    }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;
        public int saveVersion = CurrentVersion;
        public InventoryData stash = new InventoryData(8, 8);
        public InventoryData overflow = new InventoryData(8, 8);
        public List<string> unlockedWeapons = new List<string> { "m9_sidearm", "viper_smg", "combat_knife" };
        public int raidsStarted;
        public int successfulExtractions;
        public int kills;
        public int totalLootValue;
        public GraphicsSettingsData graphics = new GraphicsSettingsData();
        public RaidSave activeRaid;

        public static SaveData CreateDefault()
        {
            SaveData data = new SaveData();
            data.stash.TryAdd("pistol_ammo", 48);
            data.stash.TryAdd("smg_ammo", 60);
            data.stash.TryAdd("bandage", 3);
            data.stash.TryAdd("medkit", 1);
            data.stash.TryAdd("cloth", 6);
            data.stash.TryAdd("scrap", 8);
            data.stash.TryAdd("electronics", 2);
            data.stash.TryAdd("fuel", 2);
            return data;
        }
    }

    [Serializable]
    public sealed class SaveEnvelope
    {
        public int version;
        public string payload;
        public string checksum;
    }
}

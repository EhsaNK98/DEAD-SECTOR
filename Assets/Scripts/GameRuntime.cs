using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    public enum GameMode
    {
        MainMenu,
        Hideout,
        Raid,
        Paused,
        Dead,
        Extracted,
        Settings
    }

    /// <summary>
    /// Coordinates the offline raid loop and owns all persistent runtime state.
    /// </summary>
    public sealed class GameRuntime : MonoBehaviour
    {
        public GameMode Mode { get; private set; }
        public bool GameplayReady { get; private set; }
        public SaveData Profile { get; private set; }
        public ProceduralWorld World { get; private set; }
        public PlayerController Player { get; private set; }
        public EnemyManager Enemies { get; private set; }
        public GameUI UI { get; private set; }
        public AudioManager Audio { get; private set; }
        public IsometricCamera CameraRig { get; private set; }
        public float RaidTime { get; private set; }
        public float NoiseLevel { get; set; }
        public bool ExtractionActive { get; private set; }
        public float ExtractionRemaining { get; private set; }
        public string ActiveExtractionName { get; private set; }
        public string LastResult { get; private set; }

        private const float ExtractionDuration = 8f;
        private ExtractionPoint activeExtraction;
        private GameMode settingsReturnMode = GameMode.MainMenu;
        private readonly System.Random lootRandom = new System.Random();

        private void Awake()
        {
            Debug.Log("DEAD-SECTOR startup: Awake");
            // Keep a usable profile and menu available while the remaining systems initialize.
            Profile = SaveData.CreateDefault();
            Mode = GameMode.MainMenu;
            GameplayReady = false;
            CreateBootstrapObjects();
        }

        private void Start()
        {
            Debug.Log("DEAD-SECTOR startup: Load profile");
            Debug.Log("DEAD-SECTOR startup: Graphics " + SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceVersion);
            try
            {
                Profile = SaveSystem.Load();
            }
            catch (System.Exception exception)
            {
                Debug.LogError("DEAD-SECTOR profile load failed: " + exception);
                Profile = SaveData.CreateDefault();
            }
            if (Profile == null)
                Profile = SaveData.CreateDefault();

            // The menu and camera must exist even if a later gameplay system fails.
            CreateBootstrapObjects();
            GameplayReady = false;
            try
            {
                CreateGameplayObjects();
                GameplayReady = true;
                Debug.Log("DEAD-SECTOR startup: Gameplay ready");
            }
            catch (System.Exception exception)
            {
                GameplayReady = false;
                Debug.LogError("DEAD-SECTOR gameplay initialization failed: " + exception);
                if (UI != null)
                    UI.ShowNotification("Gameplay initialization failed. Restart the game; the main menu is still available.");
            }
            try
            {
                GraphicsController.Apply(Profile.graphics);
            }
            catch (System.Exception exception)
            {
                Debug.LogError("DEAD-SECTOR graphics initialization failed: " + exception);
            }
            ShowMainMenu();
            if (!string.IsNullOrEmpty(SaveSystem.LastError) && UI != null)
                UI.ShowNotification(SaveSystem.LastError);
            Debug.Log("DEAD-SECTOR startup: Main menu ready");
        }

        private void CreateBootstrapObjects()
        {
            // Camera and UI are independent of procedural world/material creation.
            if (CameraRig == null)
            {
                try
                {
                    CameraRig = new GameObject("Isometric Camera").AddComponent<IsometricCamera>();
                    CameraRig.transform.SetParent(transform, false);
                    CameraRig.Initialize(this);
                }
                catch (System.Exception exception)
                {
                    Debug.LogError("DEAD-SECTOR camera initialization failed: " + exception);
                }
            }
            if (UI == null)
            {
                try
                {
                    UI = new GameObject("Mobile Interface").AddComponent<GameUI>();
                    UI.transform.SetParent(transform, false);
                    UI.Initialize(this);
                }
                catch (System.Exception exception)
                {
                    Debug.LogError("DEAD-SECTOR UI initialization failed: " + exception);
                }
            }
            Debug.Log("DEAD-SECTOR startup: Bootstrap ready (camera=" + (CameraRig != null) + ", ui=" + (UI != null) + ")");
        }

        private void CreateGameplayObjects()
        {
            Debug.Log("DEAD-SECTOR startup: Build world");
            World = new GameObject("Sector World").AddComponent<ProceduralWorld>();
            World.transform.SetParent(transform, false);
            World.Build();
            World.AttachRuntime(this);

            Debug.Log("DEAD-SECTOR startup: Create player");
            Player = new GameObject("Player").AddComponent<PlayerController>();
            Player.transform.SetParent(transform, false);
            Player.Initialize(this);
            Player.gameObject.SetActive(false);

            Debug.Log("DEAD-SECTOR startup: Create enemies");
            Enemies = new GameObject("Infected Manager").AddComponent<EnemyManager>();
            Enemies.transform.SetParent(transform, false);
            Enemies.Initialize(this);
            Enemies.Spawn();
            Enemies.SetActive(false);

            Debug.Log("DEAD-SECTOR startup: Create audio");
            Audio = new GameObject("Local Audio").AddComponent<AudioManager>();
            Audio.transform.SetParent(transform, false);
            Audio.Initialize(Profile.graphics);
            Debug.Log("DEAD-SECTOR startup: Gameplay objects ready");
        }

        private void Update()
        {
            if (Mode != GameMode.Raid || !GameplayReady)
                return;
            float delta = Time.deltaTime;
            RaidTime += delta;
            NoiseLevel = Mathf.Max(0f, NoiseLevel - delta * 0.32f);
            if (Profile.activeRaid != null)
                Profile.activeRaid.raidTime = RaidTime;
            UpdateExtraction(delta);
        }

        public void ShowMainMenu()
        {
            if ((Mode == GameMode.Raid || Mode == GameMode.Paused) && Profile != null && Profile.activeRaid != null)
                Save();
            Mode = GameMode.MainMenu;
            ExtractionActive = false;
            if (Player != null)
                Player.gameObject.SetActive(false);
            if (Enemies != null)
                Enemies.SetActive(false);
            if (UI != null)
                UI.CloseInventory();
        }

        public void ShowHideout()
        {
            Mode = GameMode.Hideout;
            ExtractionActive = false;
            if (Player != null)
                Player.gameObject.SetActive(false);
            if (Enemies != null)
                Enemies.SetActive(false);
            if (UI != null)
                UI.CloseInventory();
            Save();
        }

        public void OpenSettings()
        {
            settingsReturnMode = Mode == GameMode.Settings ? GameMode.Hideout : Mode;
            Mode = GameMode.Settings;
            if (UI != null)
                UI.CloseInventory();
        }

        public void CloseSettings()
        {
            Mode = settingsReturnMode;
            Save();
        }

        public void StartRaid()
        {
            if (Mode == GameMode.Raid || Mode == GameMode.Paused)
                return;
            if (!GameplayReady || Profile == null || World == null || Enemies == null || Player == null)
            {
                if (UI != null)
                    UI.ShowNotification("Gameplay is not ready. Restart the game before entering a raid.");
                return;
            }
            if (Profile.activeRaid != null && Profile.activeRaid.playerHealth <= 0f)
            {
                if (UI != null)
                    UI.ShowNotification("Recovered raid data is awaiting storage. Clear space in the hideout and try again.");
                return;
            }
            bool resuming = Profile.activeRaid != null;
            if (!resuming)
            {
                InventoryData stashSnapshot = Profile.stash.Clone();
                RaidSave newRaid = new RaidSave();
                bool prepared = Profile.stash.TryRemove("pistol_ammo", 36) &&
                    Profile.stash.TryRemove("smg_ammo", 30) &&
                    Profile.stash.TryRemove("bandage", 2) &&
                    newRaid.carried.TryAdd("pistol_ammo", 36) &&
                    newRaid.carried.TryAdd("smg_ammo", 30) &&
                    newRaid.carried.TryAdd("bandage", 2);
                if (!prepared)
                {
                    Profile.stash = stashSnapshot;
                    if (UI != null)
                        UI.ShowNotification("Insufficient loadout supplies. Check the hideout stash.");
                    return;
                }
                Profile.activeRaid = newRaid;
                Profile.raidsStarted++;
            }
            if (Profile.activeRaid.carried == null)
                Profile.activeRaid.carried = new InventoryData(6, 6);
            if (Profile.activeRaid.secure == null)
                Profile.activeRaid.secure = new InventoryData(4, 4);
            if (Profile.activeRaid.searchedContainers == null)
                Profile.activeRaid.searchedContainers = new List<string>();

            RaidTime = Profile.activeRaid.raidTime;
            NoiseLevel = 0f;
            ExtractionActive = false;
            activeExtraction = null;
            LastResult = string.Empty;
            Mode = GameMode.Raid;
            World.ResetRaid();
            RestoreSearchedContainers(resuming);
            Enemies.ResetRaid();
            Player.ResetForRaid(Profile.activeRaid);
            if (UI != null)
                UI.CloseInventory();
            Save();
        }

        private void RestoreSearchedContainers(bool resuming)
        {
            if (!resuming)
            {
                Profile.activeRaid.searchedContainers.Clear();
                return;
            }
            foreach (string id in Profile.activeRaid.searchedContainers)
            {
                foreach (LootContainer container in World.containers)
                {
                    if (container.containerId == id)
                        container.MarkSearched();
                }
            }
        }

        public void Interact()
        {
            if (Mode != GameMode.Raid)
                return;
            ExtractionPoint point = GetNearbyExtraction();
            if (point != null)
                RequestExtraction();
            else
                SearchNearestContainer();
        }

        public LootContainer GetNearbyContainer()
        {
            if (Player == null || World == null)
                return null;
            LootContainer nearest = null;
            float nearestDistance = 2.5f;
            foreach (LootContainer container in World.containers)
            {
                if (container == null || container.searched)
                    continue;
                float distance = Vector3.Distance(Player.transform.position, container.transform.position);
                if (distance <= nearestDistance)
                {
                    nearest = container;
                    nearestDistance = distance;
                }
            }
            return nearest;
        }

        public ExtractionPoint GetNearbyExtraction()
        {
            if (Player == null || World == null)
                return null;
            foreach (ExtractionPoint point in World.extractionPoints)
            {
                if (point != null && Vector3.Distance(Player.transform.position, point.transform.position) <= point.radius)
                    return point;
            }
            return null;
        }

        public void SearchNearestContainer()
        {
            if (Mode != GameMode.Raid || Profile.activeRaid == null)
                return;
            LootContainer container = GetNearbyContainer();
            if (container == null)
            {
                if (UI != null)
                    UI.ShowNotification("No unsearched container in range.");
                return;
            }
            List<ItemStack> loot = GameContent.RollLoot(lootRandom, container.tier);
            InventoryData targetInventory = container.secureContainer ? Profile.activeRaid.secure : Profile.activeRaid.carried;
            InventoryData snapshot = targetInventory.Clone();
            foreach (ItemStack stack in loot)
            {
                if (!targetInventory.TryAdd(stack.itemId, stack.count))
                {
                    if (container.secureContainer)
                        Profile.activeRaid.secure = snapshot;
                    else
                        Profile.activeRaid.carried = snapshot;
                    if (UI != null)
                        UI.ShowNotification(container.secureContainer ? "The secure container is full. Make room before searching again." : "Not enough grid space. Make room before searching again.");
                    return;
                }
            }
            container.MarkSearched();
            if (!Profile.activeRaid.searchedContainers.Contains(container.containerId))
                Profile.activeRaid.searchedContainers.Add(container.containerId);
            Save();
            if (UI != null)
                UI.ShowNotification(container.secureContainer ? "Secure cache searched. Its contents are protected from carried-loot loss." : "Container searched. Loot added to your carried inventory.");
        }

        public bool SplitItem(string itemId, int amount)
        {
            if (Mode != GameMode.Raid || Profile.activeRaid == null)
                return false;
            bool split = Profile.activeRaid.carried.TrySplit(itemId, amount);
            if (split)
                Save();
            return split;
        }

        public void RequestExtraction()
        {
            if (Mode != GameMode.Raid || !GameplayReady || ExtractionActive || Player == null || Enemies == null)
                return;
            ExtractionPoint point = GetNearbyExtraction();
            if (point == null)
            {
                if (UI != null)
                    UI.ShowNotification("Move inside an extraction zone to begin.");
                return;
            }
            activeExtraction = point;
            ActiveExtractionName = point.pointId;
            ExtractionRemaining = ExtractionDuration;
            ExtractionActive = true;
            Enemies.Alert(Player.transform.position, 24f);
            if (UI != null)
                UI.ShowNotification("Extraction started. Stay inside the zone and survive.");
        }

        private void UpdateExtraction(float delta)
        {
            if (!ExtractionActive)
                return;
            if (activeExtraction == null || Player == null || !Player.IsAlive ||
                Vector3.Distance(Player.transform.position, activeExtraction.transform.position) > activeExtraction.radius + 0.4f)
            {
                ExtractionActive = false;
                activeExtraction = null;
                ActiveExtractionName = string.Empty;
                if (UI != null)
                    UI.ShowNotification("Extraction cancelled. Return to the zone and try again.");
                return;
            }
            ExtractionRemaining -= delta;
            NoiseLevel = Mathf.Max(NoiseLevel, 0.65f);
            if (ExtractionRemaining <= 0f)
                CommitRaid(true);
        }

        public void OnEnemyKilled(EnemyAI enemy)
        {
            if (Profile == null)
                return;
            Profile.kills++;
            if (Profile.activeRaid == null)
                return;
            Profile.activeRaid.kills++;
            if (Profile.activeRaid.carried != null && lootRandom.Next(3) == 0)
            {
                string drop = lootRandom.Next(2) == 0 ? "scrap" : "pistol_ammo";
                Profile.activeRaid.carried.TryAdd(drop, 1);
            }
            if (UI != null)
                UI.ShowNotification("Infected neutralized.");
        }

        public void OnPlayerDied()
        {
            if (Mode != GameMode.Raid)
                return;
            CommitRaid(false);
        }

        private bool CommitRaid(bool extracted)
        {
            if (Profile == null || Profile.activeRaid == null)
                return false;
            InventoryData stashSnapshot = Profile.stash.Clone();
            InventoryData overflowSnapshot = Profile.overflow.Clone();
            bool stored = true;
            if (extracted)
                stored = StoreRecovered(Profile.activeRaid.carried) && StoreRecovered(Profile.activeRaid.secure);
            else
                stored = StoreRecovered(Profile.activeRaid.secure);
            if (!stored)
            {
                Profile.stash = stashSnapshot;
                Profile.overflow = overflowSnapshot;
                LastResult = extracted ? "Extraction reward could not be stored. Raid data was preserved." : "Secure storage is full. Raid data was preserved.";
                Mode = extracted ? GameMode.Raid : GameMode.Dead;
                if (UI != null)
                    UI.ShowNotification(LastResult);
                Save();
                return false;
            }

            int recoveredValue = Profile.activeRaid.carried.TotalValue() + Profile.activeRaid.secure.TotalValue();
            if (extracted)
            {
                Profile.successfulExtractions++;
                Profile.totalLootValue += recoveredValue;
                LastResult = "Extraction successful. Carried loot secured.\nRaid value: " + recoveredValue;
                Mode = GameMode.Extracted;
            }
            else
            {
                LastResult = "You died in the sector. Carried loot was lost.\nSecure container recovered.";
                Mode = GameMode.Dead;
                if (Profile.activeRaid != null)
                    Profile.activeRaid.playerHealth = 0f;
            }
            Profile.activeRaid = null;
            ExtractionActive = false;
            activeExtraction = null;
            ActiveExtractionName = string.Empty;
            if (Player != null)
                Player.gameObject.SetActive(false);
            if (Enemies != null)
                Enemies.SetActive(false);
            Save();
            return true;
        }

        private bool StoreRecovered(InventoryData source)
        {
            if (Profile == null || Profile.stash == null || Profile.overflow == null)
                return false;
            if (source == null || source.entries == null)
                return true;
            foreach (InventoryEntry entry in source.entries)
            {
                if (entry == null || entry.count <= 0)
                    continue;
                if (!Profile.stash.TryAdd(entry.itemId, entry.count) && !Profile.overflow.TryAdd(entry.itemId, entry.count))
                    return false;
            }
            return true;
        }

        public void ReturnToHideout()
        {
            if ((Mode == GameMode.Raid || Mode == GameMode.Paused) && Profile.activeRaid != null)
                Save();
            ShowHideout();
        }

        public void TogglePause()
        {
            if (Mode == GameMode.Raid)
                Mode = GameMode.Paused;
            else if (Mode == GameMode.Paused)
                Mode = GameMode.Raid;
            if (UI != null)
                UI.CloseInventory();
        }

        public List<string> GetUnlockedWeaponIds()
        {
            List<string> result = new List<string>();
            if (Profile.unlockedWeapons != null)
            {
                foreach (string id in Profile.unlockedWeapons)
                    if (GameContent.GetWeapon(id) != null && !result.Contains(id))
                        result.Add(id);
            }
            if (!result.Contains("m9_sidearm"))
                result.Insert(0, "m9_sidearm");
            return result;
        }

        public int GetAmmo(string itemId)
        {
            if (Mode == GameMode.Raid || Mode == GameMode.Paused)
                return Profile.activeRaid != null && Profile.activeRaid.carried != null ? Profile.activeRaid.carried.Count(itemId) : 0;
            return Profile.stash.Count(itemId);
        }

        public int ConsumeAmmo(string itemId, int amount)
        {
            if (Profile.activeRaid == null || Profile.activeRaid.carried == null)
                return 0;
            int available = Profile.activeRaid.carried.Count(itemId);
            int consumed = Mathf.Min(available, amount);
            if (consumed > 0)
                Profile.activeRaid.carried.TryRemove(itemId, consumed);
            return consumed;
        }

        public bool UseItem(string itemId)
        {
            if (Mode != GameMode.Raid || Profile.activeRaid == null || Player == null)
                return false;
            if (itemId == "bandage")
            {
                if (Player.Health >= 100f || !Profile.activeRaid.carried.TryRemove(itemId, 1))
                    return false;
                Player.Heal(25f);
            }
            else if (itemId == "medkit")
            {
                if (Player.Health >= 100f || !Profile.activeRaid.carried.TryRemove(itemId, 1))
                    return false;
                Player.Heal(70f);
            }
            else
            {
                return false;
            }
            Save();
            return true;
        }

        public void SortRaidInventory()
        {
            if (Profile.activeRaid != null)
            {
                Profile.activeRaid.carried.Sort();
                Save();
            }
        }

        public bool Craft(string itemId)
        {
            if (Mode != GameMode.Hideout && Mode != GameMode.MainMenu)
                return false;
            InventoryData snapshot = Profile.stash.Clone();
            bool crafted = false;
            if (itemId == "bandage")
            {
                crafted = Profile.stash.TryRemove("cloth", 2) && Profile.stash.TryAdd("bandage", 1);
            }
            else if (itemId == "medkit")
            {
                crafted = Profile.stash.TryRemove("bandage", 2) && Profile.stash.TryRemove("scrap", 1) && Profile.stash.TryAdd("medkit", 1);
            }
            else if (itemId == "pistol_ammo")
            {
                crafted = Profile.stash.TryRemove("scrap", 1) && Profile.stash.TryRemove("fuel", 1) && Profile.stash.TryAdd("pistol_ammo", 24);
            }
            else if (itemId == "armor_plate")
            {
                crafted = Profile.stash.TryRemove("scrap", 3) && Profile.stash.TryRemove("electronics", 1) && Profile.stash.TryAdd("armor_plate", 1);
            }
            if (!crafted)
            {
                Profile.stash = snapshot;
                if (UI != null)
                    UI.ShowNotification("Crafting failed. Check the required resources and stash space.");
                return false;
            }
            Save();
            if (UI != null)
                UI.ShowNotification(GameContent.GetItemName(itemId) + " crafted.");
            return true;
        }

        public bool UnlockWeapon(string weaponId)
        {
            WeaponDefinition weapon = GameContent.GetWeapon(weaponId);
            if (weapon == null || GetUnlockedWeaponIds().Contains(weaponId) || (Mode != GameMode.Hideout && Mode != GameMode.MainMenu))
                return false;
            int scrapCost = Mathf.Max(1, weapon.unlockCost / 5);
            int electronicsCost = weapon.unlockCost >= 70 ? 1 : 0;
            InventoryData snapshot = Profile.stash.Clone();
            bool unlocked = Profile.stash.TryRemove("scrap", scrapCost) &&
                (electronicsCost == 0 || Profile.stash.TryRemove("electronics", electronicsCost));
            if (!unlocked)
            {
                Profile.stash = snapshot;
                if (UI != null)
                    UI.ShowNotification("Weapon unlock failed. More resources are required.");
                return false;
            }
            Profile.unlockedWeapons.Add(weaponId);
            Save();
            if (UI != null)
                UI.ShowNotification(weapon.displayName + " unlocked.");
            return true;
        }

        public void ApplyGraphicsPreset(int index)
        {
            GraphicsSettingsData volumes = Profile.graphics;
            Profile.graphics = GraphicsController.Preset(index);
            Profile.graphics.masterVolume = volumes.masterVolume;
            Profile.graphics.musicVolume = volumes.musicVolume;
            Profile.graphics.effectsVolume = volumes.effectsVolume;
            ApplySettings();
        }

        public void ApplySettings()
        {
            GraphicsController.Apply(Profile.graphics);
            if (Audio != null)
                Audio.SetVolumes(Profile.graphics);
            Save();
        }

        public void Save()
        {
            if (Profile == null)
                return;
            if ((Mode == GameMode.Raid || Mode == GameMode.Paused) && Profile.activeRaid != null && Player != null)
            {
                Profile.activeRaid.raidTime = RaidTime;
                Profile.activeRaid.playerHealth = Player.Health;
                Profile.activeRaid.playerX = Player.transform.position.x;
                Profile.activeRaid.playerY = Player.transform.position.y;
                Profile.activeRaid.playerZ = Player.transform.position.z;
                Profile.activeRaid.weaponId = Player.CurrentWeapon != null ? Player.CurrentWeapon.id : "m9_sidearm";
                Profile.activeRaid.magazine = Player.Magazine;
            }
            SaveSystem.Save(Profile);
        }

        public int GetRaidValue()
        {
            if (Profile.activeRaid == null)
                return 0;
            return Profile.activeRaid.carried.TotalValue() + Profile.activeRaid.secure.TotalValue();
        }

        public int GetStashValue()
        {
            return Profile.stash.TotalValue() + Profile.overflow.TotalValue();
        }

        public void QuitGame()
        {
            Save();
            Application.Quit();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
                Save();
        }

        private void OnApplicationQuit()
        {
            Save();
        }
    }
}

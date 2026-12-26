using System;
using System.IO;
using NUnit.Framework;

namespace DeadSector
{
    public sealed class GameLogicTests
    {
        private string testDirectory;

        [SetUp]
        public void SetUp()
        {
            testDirectory = Path.Combine(Path.GetTempPath(), "DeadSectorTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(testDirectory))
                Directory.Delete(testDirectory, true);
        }

        [Test]
        public void FailedInventoryAddRestoresOriginalGrid()
        {
            InventoryData inventory = new InventoryData(1, 1);
            Assert.IsTrue(inventory.TryAdd("pistol_ammo", 1));

            Assert.IsFalse(inventory.TryAdd("medkit", 1));
            Assert.AreEqual(1, inventory.Count("pistol_ammo"));
            Assert.AreEqual(0, inventory.Count("medkit"));
            Assert.AreEqual(1, inventory.entries.Count);
        }

        [Test]
        public void InventorySplitPreservesItemCount()
        {
            InventoryData inventory = new InventoryData(4, 4);
            Assert.IsTrue(inventory.TryAdd("pistol_ammo", 5));

            Assert.IsTrue(inventory.TrySplit("pistol_ammo", 2));
            Assert.AreEqual(5, inventory.Count("pistol_ammo"));
            Assert.AreEqual(2, inventory.entries.Count);
        }

        [Test]
        public void SaveRoundTripPreservesProfileAndRaid()
        {
            SaveData data = SaveData.CreateDefault();
            data.kills = 7;
            data.activeRaid = new RaidSave();
            data.activeRaid.playerHealth = 42f;
            data.activeRaid.weaponId = "viper_smg";
            data.activeRaid.searchedContainers.Add("relay_cache");
            Assert.IsTrue(data.activeRaid.carried.TryAdd("bandage", 2));

            Assert.IsTrue(SaveSystem.Save(data, testDirectory), SaveSystem.LastError);
            SaveData loaded = SaveSystem.Load(testDirectory);

            Assert.AreEqual(7, loaded.kills);
            Assert.IsNotNull(loaded.activeRaid);
            Assert.AreEqual(42f, loaded.activeRaid.playerHealth);
            Assert.AreEqual("viper_smg", loaded.activeRaid.weaponId);
            Assert.AreEqual(2, loaded.activeRaid.carried.Count("bandage"));
            Assert.IsTrue(loaded.activeRaid.searchedContainers.Contains("relay_cache"));
        }

        [Test]
        public void InvalidPrimaryDoesNotOverwriteValidBackup()
        {
            SaveData original = SaveData.CreateDefault();
            original.kills = 1;
            Assert.IsTrue(SaveSystem.Save(original, testDirectory), SaveSystem.LastError);
            original.kills = 2;
            Assert.IsTrue(SaveSystem.Save(original, testDirectory), SaveSystem.LastError);

            string primary = Path.Combine(testDirectory, SaveSystem.FileName);
            string backup = primary + ".bak";
            string validBackup = File.ReadAllText(backup);
            File.WriteAllText(primary, "not a valid save");

            SaveData recovered = SaveSystem.Load(testDirectory);

            Assert.AreEqual(1, recovered.kills);
            Assert.AreEqual(validBackup, File.ReadAllText(backup), "Recovery must not replace the only valid backup.");

            // A second recovery proves the backup is still readable, not merely present.
            File.WriteAllText(primary, "broken again");
            Assert.AreEqual(1, SaveSystem.Load(testDirectory).kills);
        }

        [Test]
        public void MissingPrimaryRecoversValidBackup()
        {
            SaveData data = SaveData.CreateDefault();
            data.kills = 9;
            Assert.IsTrue(SaveSystem.Save(data, testDirectory), SaveSystem.LastError);
            string primary = Path.Combine(testDirectory, SaveSystem.FileName);
            File.Delete(primary);

            SaveData recovered = SaveSystem.Load(testDirectory);

            Assert.AreEqual(9, recovered.kills);
            Assert.IsTrue(File.Exists(primary), "Recovery should rewrite the primary from the valid backup.");
        }
    }
}

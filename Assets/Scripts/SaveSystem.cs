using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace DeadSector
{
    /// <summary>
    /// Local-only, versioned save storage with checksums, temporary writes, and backup recovery.
    /// </summary>
    public static class SaveSystem
    {
        public const string FileName = "dead-sector-save.json";
        public static string LastError { get; private set; }

        public static string SaveDirectory
        {
            get { return Application.persistentDataPath; }
        }

        public static string SavePath
        {
            get { return Path.Combine(SaveDirectory, FileName); }
        }

        public static SaveData Load()
        {
            return Load(SaveDirectory);
        }

        // The directory overload keeps tests isolated from a player's real profile.
        public static SaveData Load(string directory)
        {
            LastError = string.Empty;
            if (string.IsNullOrEmpty(directory))
            {
                LastError = "No local save directory is available.";
                return SaveData.CreateDefault();
            }

            string savePath = Path.Combine(directory, FileName);
            string backupPath = savePath + ".bak";
            SaveData data;
            bool primaryExists = File.Exists(savePath);
            if (primaryExists && TryRead(savePath, out data))
                return data;

            LastError = primaryExists
                ? "The primary save failed validation. A backup will be used if available."
                : "The primary save is missing. A backup will be used if available.";
            if (File.Exists(backupPath) && TryRead(backupPath, out data))
            {
                string recoveryMessage = LastError;
                // Save() deliberately preserves a valid backup when the primary is invalid.
                if (!Save(data, directory))
                    LastError = recoveryMessage + " " + LastError;
                else
                    LastError = recoveryMessage + " Recovered the backup.";
                return data;
            }

            if (primaryExists)
                LastError = "No valid save could be recovered. A new local profile was created.";
            else
                LastError = string.Empty;
            return SaveData.CreateDefault();
        }

        public static bool Save(SaveData data)
        {
            return Save(data, SaveDirectory);
        }

        public static bool Save(SaveData data, string directory)
        {
            if (data == null)
            {
                LastError = "Cannot save a null profile.";
                return false;
            }
            if (string.IsNullOrEmpty(directory))
            {
                LastError = "Cannot save without a local directory.";
                return false;
            }

            string temporaryPath = null;
            try
            {
                Directory.CreateDirectory(directory);
                data.saveVersion = SaveData.CurrentVersion;
                string payload = JsonUtility.ToJson(data);
                SaveEnvelope envelope = new SaveEnvelope
                {
                    version = SaveData.CurrentVersion,
                    payload = payload,
                    checksum = ComputeHash(payload)
                };
                string json = JsonUtility.ToJson(envelope);
                string savePath = Path.Combine(directory, FileName);
                string backupPath = savePath + ".bak";
                temporaryPath = savePath + ".tmp";
                File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));

                // Never replace a known-good file with an unverified temporary write.
                SaveData temporaryVerification;
                if (!TryRead(temporaryPath, out temporaryVerification))
                    throw new InvalidDataException("The temporary save failed checksum verification.");

                bool primaryValid = File.Exists(savePath) && TryRead(savePath, out temporaryVerification);
                bool backupValid = File.Exists(backupPath) && TryRead(backupPath, out temporaryVerification);
                if (primaryValid)
                {
                    // Preserve the last valid primary as the backup.
                    File.Copy(savePath, backupPath, true);
                }
                // If the primary is invalid, do not copy it over a valid backup.

                File.Copy(temporaryPath, savePath, true);
                if (!TryRead(savePath, out temporaryVerification))
                    throw new InvalidDataException("The written save failed checksum verification.");

                // Establish a backup when neither previous file was usable.
                if (!primaryValid && !backupValid)
                    File.Copy(savePath, backupPath, true);

                File.Delete(temporaryPath);
                temporaryPath = null;
                LastError = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                LastError = "Save failed: " + exception.Message;
                TryRestoreBackup(directory);
                return false;
            }
            finally
            {
                if (temporaryPath != null)
                {
                    try { File.Delete(temporaryPath); }
                    catch (Exception) { }
                }
            }
        }

        private static bool TryRead(string path, out SaveData data)
        {
            data = null;
            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(json);
                if (envelope == null || envelope.version != SaveData.CurrentVersion ||
                    string.IsNullOrEmpty(envelope.payload) || envelope.checksum != ComputeHash(envelope.payload))
                    return false;
                data = JsonUtility.FromJson<SaveData>(envelope.payload);
                if (data == null || data.saveVersion <= 0 || data.saveVersion > SaveData.CurrentVersion ||
                    !HasValidInventoryStructure(data.stash))
                {
                    data = null;
                    return false;
                }
                if (data.overflow == null)
                    data.overflow = new InventoryData(8, 8);
                if (!HasValidInventoryStructure(data.overflow))
                {
                    data = null;
                    return false;
                }
                if (data.unlockedWeapons == null)
                    data.unlockedWeapons = new System.Collections.Generic.List<string> { "m9_sidearm", "combat_knife" };
                if (data.graphics == null)
                    data.graphics = new GraphicsSettingsData();
                if (data.activeRaid != null)
                {
                    if (data.activeRaid.carried == null)
                        data.activeRaid.carried = new InventoryData(6, 6);
                    if (data.activeRaid.secure == null)
                        data.activeRaid.secure = new InventoryData(4, 4);
                    if (!HasValidInventoryStructure(data.activeRaid.carried) ||
                        !HasValidInventoryStructure(data.activeRaid.secure))
                    {
                        data = null;
                        return false;
                    }
                    if (data.activeRaid.searchedContainers == null)
                        data.activeRaid.searchedContainers = new System.Collections.Generic.List<string>();
                    if (string.IsNullOrEmpty(data.activeRaid.weaponId))
                        data.activeRaid.weaponId = "m9_sidearm";
                }
                return true;
            }
            catch (Exception)
            {
                data = null;
                return false;
            }
        }

        private static bool HasValidInventoryStructure(InventoryData inventory)
        {
            if (inventory == null || inventory.width <= 0 || inventory.height <= 0 || inventory.entries == null)
                return false;
            foreach (InventoryEntry entry in inventory.entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.itemId) || entry.count <= 0 ||
                    entry.width <= 0 || entry.height <= 0 || entry.x < 0 || entry.y < 0 ||
                    entry.x + entry.width > inventory.width || entry.y + entry.height > inventory.height)
                    return false;
            }
            return true;
        }

        private static void TryRestoreBackup(string directory)
        {
            try
            {
                string savePath = Path.Combine(directory, FileName);
                string backupPath = savePath + ".bak";
                SaveData backup;
                // Restoring an invalid backup would destroy the last usable primary.
                if (File.Exists(backupPath) && TryRead(backupPath, out backup))
                    File.Copy(backupPath, savePath, true);
            }
            catch (Exception exception)
            {
                LastError += " Backup recovery also failed: " + exception.Message;
            }
        }

        private static string ComputeHash(string value)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                return Convert.ToBase64String(hash);
            }
        }
    }
}

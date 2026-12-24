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
            LastError = string.Empty;
            if (!File.Exists(SavePath))
                return SaveData.CreateDefault();
            SaveData data;
            if (TryRead(SavePath, out data))
                return data;

            LastError = "The primary save failed validation. A backup will be used if available.";
            string backupPath = SavePath + ".bak";
            if (File.Exists(backupPath) && TryRead(backupPath, out data))
            {
                Save(data);
                return data;
            }

            LastError = "No valid save could be recovered. A new local profile was created.";
            return SaveData.CreateDefault();
        }

        public static bool Save(SaveData data)
        {
            if (data == null)
            {
                LastError = "Cannot save a null profile.";
                return false;
            }
            try
            {
                Directory.CreateDirectory(SaveDirectory);
                data.saveVersion = SaveData.CurrentVersion;
                string payload = JsonUtility.ToJson(data);
                SaveEnvelope envelope = new SaveEnvelope
                {
                    version = SaveData.CurrentVersion,
                    payload = payload,
                    checksum = ComputeHash(payload)
                };
                string json = JsonUtility.ToJson(envelope);
                string temporaryPath = SavePath + ".tmp";
                File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));

                if (File.Exists(SavePath))
                    File.Copy(SavePath, SavePath + ".bak", true);
                File.Copy(temporaryPath, SavePath, true);
                File.Delete(temporaryPath);

                SaveData verification;
                if (!TryRead(SavePath, out verification))
                    throw new InvalidDataException("The written save failed checksum verification.");
                LastError = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                LastError = "Save failed: " + exception.Message;
                TryRestoreBackup();
                return false;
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
                if (data == null || data.saveVersion > SaveData.CurrentVersion || data.stash == null)
                {
                    data = null;
                    return false;
                }
                if (data.overflow == null)
                    data.overflow = new InventoryData(8, 8);
                if (data.unlockedWeapons == null)
                    data.unlockedWeapons = new System.Collections.Generic.List<string> { "m9_sidearm", "combat_knife" };
                if (data.graphics == null)
                    data.graphics = new GraphicsSettingsData();
                return true;
            }
            catch (Exception)
            {
                data = null;
                return false;
            }
        }

        private static void TryRestoreBackup()
        {
            try
            {
                string backupPath = SavePath + ".bak";
                if (File.Exists(backupPath))
                    File.Copy(backupPath, SavePath, true);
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

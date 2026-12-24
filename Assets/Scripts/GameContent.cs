using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    [Serializable]
    public sealed class ItemDefinition
    {
        public string id;
        public string displayName;
        public string description;
        public string category;
        public int width;
        public int height;
        public int maxStack;
        public int value;
        public float weight;
    }

    [Serializable]
    public sealed class WeaponDefinition
    {
        public string id;
        public string displayName;
        public string category;
        public string ammoType;
        public float damage;
        public float fireInterval;
        public int magazineSize;
        public float reloadTime;
        public float range;
        public int pellets;
        public float spreadDegrees;
        public float recoil;
        public bool automatic;
        public int unlockCost;
    }

    [Serializable]
    public sealed class ItemStack
    {
        public string itemId;
        public int count;

        public ItemStack() { }

        public ItemStack(string id, int amount)
        {
            itemId = id;
            count = amount;
        }
    }

    /// <summary>
    /// Original, project-owned item and weapon content. No external asset or content pipeline is required.
    /// </summary>
    public static class GameContent
    {
        private static readonly Dictionary<string, ItemDefinition> Items = new Dictionary<string, ItemDefinition>();
        private static readonly Dictionary<string, WeaponDefinition> Weapons = new Dictionary<string, WeaponDefinition>();

        static GameContent()
        {
            AddItem("pistol_ammo", "9mm Rounds", "Reliable handgun ammunition.", "Ammunition", 1, 1, 120, 2, 0.02f);
            AddItem("smg_ammo", "9mm SMG Rounds", "High-capacity submachine gun ammunition.", "Ammunition", 1, 1, 120, 2, 0.02f);
            AddItem("rifle_ammo", "7.62 Rifle Rounds", "Heavy rifle ammunition with strong penetration.", "Ammunition", 1, 1, 90, 3, 0.03f);
            AddItem("shells", "12 Gauge Shells", "Buckshot shells for close-range encounters.", "Ammunition", 1, 1, 40, 3, 0.04f);
            AddItem("bandage", "Field Bandage", "Stops minor bleeding and restores a small amount of health.", "Medical", 1, 1, 5, 12, 0.1f);
            AddItem("medkit", "Trauma Kit", "Restores a large amount of health during a raid.", "Medical", 2, 1, 3, 35, 0.5f);
            AddItem("cloth", "Cloth Scraps", "Clean fabric used for bandages and basic repairs.", "Resource", 1, 1, 30, 4, 0.05f);
            AddItem("scrap", "Metal Scrap", "Salvaged metal used by the hideout workbench.", "Resource", 1, 1, 50, 6, 0.2f);
            AddItem("electronics", "Circuit Boards", "Salvaged components used for advanced equipment.", "Resource", 1, 1, 20, 14, 0.15f);
            AddItem("fuel", "Generator Fuel", "Fuel for hideout equipment and field generators.", "Resource", 1, 1, 10, 10, 0.4f);
            AddItem("armor_plate", "Armor Plate", "A replacement plate for protective equipment.", "Equipment", 2, 2, 5, 45, 1.2f);
            AddItem("keycard", "Security Keycard", "Opens a cached supply container in the sector.", "Quest", 1, 1, 1, 60, 0.05f);
            AddItem("relic", "Pre-Collapse Relay", "A valuable piece of original pre-collapse technology.", "Valuable", 2, 2, 3, 120, 0.8f);

            AddWeapon("m9_sidearm", "M9 Sidearm", "Pistol", "pistol_ammo", 26f, 0.24f, 12, 1.25f, 20f, 1, 1.8f, 1.0f, false, 0);
            AddWeapon("viper_smg", "Viper SMG", "Submachine gun", "smg_ammo", 15f, 0.085f, 30, 1.65f, 17f, 1, 3.2f, 0.65f, true, 35);
            AddWeapon("breacher_12", "Breacher 12", "Shotgun", "shells", 13f, 0.72f, 6, 2.0f, 12f, 7, 8.0f, 2.2f, false, 55);
            AddWeapon("ranger_ar", "Ranger AR", "Assault rifle", "rifle_ammo", 31f, 0.14f, 25, 1.8f, 28f, 1, 2.4f, 1.1f, true, 70);
            AddWeapon("longshot_mk", "Longshot MK", "Sniper rifle", "rifle_ammo", 82f, 1.05f, 5, 2.4f, 42f, 1, 0.7f, 3.0f, false, 90);
            AddWeapon("mk46_lmg", "MK46 Support", "Light machine gun", "rifle_ammo", 22f, 0.105f, 60, 3.2f, 25f, 1, 4.0f, 1.4f, true, 110);
            AddWeapon("combat_knife", "Combat Knife", "Melee", "none", 42f, 0.48f, 1, 0.0f, 2.2f, 1, 0.0f, 0.4f, false, 0);
        }

        private static void AddItem(string id, string name, string description, string category, int width, int height, int maxStack, int value, float weight)
        {
            Items.Add(id, new ItemDefinition
            {
                id = id,
                displayName = name,
                description = description,
                category = category,
                width = width,
                height = height,
                maxStack = maxStack,
                value = value,
                weight = weight
            });
        }

        private static void AddWeapon(string id, string name, string category, string ammoType, float damage, float fireInterval, int magazineSize, float reloadTime, float range, int pellets, float spreadDegrees, float recoil, bool automatic, int unlockCost)
        {
            Weapons.Add(id, new WeaponDefinition
            {
                id = id,
                displayName = name,
                category = category,
                ammoType = ammoType,
                damage = damage,
                fireInterval = fireInterval,
                magazineSize = magazineSize,
                reloadTime = reloadTime,
                range = range,
                pellets = pellets,
                spreadDegrees = spreadDegrees,
                recoil = recoil,
                automatic = automatic,
                unlockCost = unlockCost
            });
        }

        public static ItemDefinition GetItem(string id)
        {
            ItemDefinition definition;
            return id != null && Items.TryGetValue(id, out definition) ? definition : null;
        }

        public static WeaponDefinition GetWeapon(string id)
        {
            WeaponDefinition definition;
            return id != null && Weapons.TryGetValue(id, out definition) ? definition : null;
        }

        public static IEnumerable<WeaponDefinition> GetWeapons()
        {
            return Weapons.Values;
        }

        public static string GetItemName(string id)
        {
            ItemDefinition definition = GetItem(id);
            return definition != null ? definition.displayName : id;
        }

        public static List<ItemStack> RollLoot(System.Random random, int containerTier)
        {
            List<ItemStack> result = new List<ItemStack>();
            int rolls = 1 + random.Next(2) + Mathf.Clamp(containerTier, 0, 2);
            for (int i = 0; i < rolls; i++)
            {
                int roll = random.Next(100);
                if (roll < 28)
                    result.Add(new ItemStack("scrap", 1 + random.Next(3)));
                else if (roll < 45)
                    result.Add(new ItemStack("cloth", 1 + random.Next(3)));
                else if (roll < 61)
                    result.Add(new ItemStack("pistol_ammo", 6 + random.Next(13)));
                else if (roll < 73)
                    result.Add(new ItemStack("smg_ammo", 6 + random.Next(13)));
                else if (roll < 82)
                    result.Add(new ItemStack("bandage", 1));
                else if (roll < 89)
                    result.Add(new ItemStack("electronics", 1));
                else if (roll < 94)
                    result.Add(new ItemStack("shells", 2 + random.Next(4)));
                else if (roll < 98)
                    result.Add(new ItemStack("armor_plate", 1));
                else
                    result.Add(new ItemStack("relic", 1));
            }
            return result;
        }
    }
}

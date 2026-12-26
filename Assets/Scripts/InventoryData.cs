using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    [Serializable]
    public sealed class InventoryEntry
    {
        public string itemId;
        public int count;
        public int x;
        public int y;
        public int width;
        public int height;
    }

    /// <summary>
    /// A transactional grid inventory. Failed additions restore the original state.
    /// </summary>
    [Serializable]
    public sealed class InventoryData
    {
        public int width = 6;
        public int height = 6;
        public List<InventoryEntry> entries = new List<InventoryEntry>();

        public InventoryData() { }

        public InventoryData(int gridWidth, int gridHeight)
        {
            width = Mathf.Max(1, gridWidth);
            height = Mathf.Max(1, gridHeight);
        }

        public int Count(string itemId)
        {
            int total = 0;
            if (entries == null)
                return total;
            foreach (InventoryEntry entry in entries)
            {
                if (entry != null && entry.itemId == itemId)
                    total += Mathf.Max(0, entry.count);
            }
            return total;
        }

        public int TotalValue()
        {
            int total = 0;
            if (entries == null)
                return total;
            foreach (InventoryEntry entry in entries)
            {
                if (entry == null)
                    continue;
                ItemDefinition definition = GameContent.GetItem(entry.itemId);
                if (definition != null)
                    total += definition.value * Mathf.Max(0, entry.count);
            }
            return total;
        }

        public float TotalWeight()
        {
            float total = 0f;
            if (entries == null)
                return total;
            foreach (InventoryEntry entry in entries)
            {
                if (entry == null)
                    continue;
                ItemDefinition definition = GameContent.GetItem(entry.itemId);
                if (definition != null)
                    total += definition.weight * Mathf.Max(0, entry.count);
            }
            return total;
        }

        public bool TryAdd(string itemId, int amount)
        {
            if (amount <= 0 || GameContent.GetItem(itemId) == null)
                return false;
            InventoryData snapshot = Clone();
            if (TryAddInternal(itemId, amount))
                return true;
            CopyFrom(snapshot);
            return false;
        }

        private bool TryAddInternal(string itemId, int amount)
        {
            ItemDefinition definition = GameContent.GetItem(itemId);
            if (definition == null || entries == null)
                return false;
            int remaining = amount;
            foreach (InventoryEntry entry in entries)
            {
                if (entry == null)
                    return false;
                if (entry.itemId != itemId || entry.count >= definition.maxStack)
                    continue;
                int moved = Mathf.Min(remaining, definition.maxStack - entry.count);
                entry.count += moved;
                remaining -= moved;
                if (remaining == 0)
                    return true;
            }
            while (remaining > 0)
            {
                int stackSize = Mathf.Min(remaining, definition.maxStack);
                if (!TryPlaceNew(entry: new InventoryEntry
                {
                    itemId = itemId,
                    count = stackSize,
                    width = definition.width,
                    height = definition.height
                }))
                    return false;
                remaining -= stackSize;
            }
            return true;
        }

        private bool TryPlaceNew(InventoryEntry entry)
        {
            for (int y = 0; y <= height - entry.height; y++)
            {
                for (int x = 0; x <= width - entry.width; x++)
                {
                    entry.x = x;
                    entry.y = y;
                    if (CanPlace(entry))
                    {
                        entries.Add(entry);
                        return true;
                    }
                }
            }
            return false;
        }

        public bool CanPlace(InventoryEntry candidate)
        {
            if (candidate == null || candidate.x < 0 || candidate.y < 0 ||
                candidate.width <= 0 || candidate.height <= 0 ||
                candidate.x + candidate.width > width || candidate.y + candidate.height > height)
                return false;
            if (entries == null)
                return false;
            foreach (InventoryEntry entry in entries)
            {
                if (entry == null)
                    return false;
                if (entry == candidate)
                    continue;
                bool overlaps = candidate.x < entry.x + entry.width &&
                    candidate.x + candidate.width > entry.x &&
                    candidate.y < entry.y + entry.height &&
                    candidate.y + candidate.height > entry.y;
                if (overlaps)
                    return false;
            }
            return true;
        }

        public bool TryRemove(string itemId, int amount)
        {
            if (amount <= 0 || entries == null || Count(itemId) < amount)
                return false;
            InventoryData snapshot = Clone();
            int remaining = amount;
            for (int i = entries.Count - 1; i >= 0 && remaining > 0; i--)
            {
                InventoryEntry entry = entries[i];
                if (entry == null)
                {
                    CopyFrom(snapshot);
                    return false;
                }
                if (entry.itemId != itemId)
                    continue;
                int removed = Mathf.Min(remaining, entry.count);
                entry.count -= removed;
                remaining -= removed;
                if (entry.count <= 0)
                    entries.RemoveAt(i);
            }
            if (remaining != 0)
            {
                CopyFrom(snapshot);
                return false;
            }
            return true;
        }

        public bool TrySplit(string itemId, int amount)
        {
            ItemDefinition definition = GameContent.GetItem(itemId);
            if (amount <= 0 || entries == null || definition == null)
                return false;
            InventoryData snapshot = Clone();
            foreach (InventoryEntry entry in entries)
            {
                if (entry == null)
                    return false;
                if (entry.itemId != itemId || entry.count <= amount)
                    continue;
                entry.count -= amount;
                if (TryPlaceNew(new InventoryEntry
                {
                    itemId = itemId,
                    count = amount,
                    width = definition.width,
                    height = definition.height
                }))
                    return true;
                break;
            }
            CopyFrom(snapshot);
            return false;
        }

        public void Sort()
        {
            if (entries == null)
                return;
            foreach (InventoryEntry entry in entries)
                if (entry == null)
                    return;
            InventoryData snapshot = Clone();
            List<InventoryEntry> oldEntries = new List<InventoryEntry>(entries);
            oldEntries.Sort(delegate(InventoryEntry a, InventoryEntry b)
            {
                ItemDefinition first = GameContent.GetItem(a.itemId);
                ItemDefinition second = GameContent.GetItem(b.itemId);
                string firstName = first != null ? first.category + first.displayName : a.itemId;
                string secondName = second != null ? second.category + second.displayName : b.itemId;
                return string.CompareOrdinal(firstName, secondName);
            });
            entries.Clear();
            foreach (InventoryEntry entry in oldEntries)
            {
                if (!TryAddInternal(entry.itemId, entry.count))
                {
                    CopyFrom(snapshot);
                    return;
                }
            }
        }

        public InventoryData Clone()
        {
            InventoryData copy = new InventoryData(width, height);
            copy.entries = new List<InventoryEntry>();
            if (entries == null)
                return copy;
            foreach (InventoryEntry entry in entries)
            {
                if (entry == null)
                    continue;
                copy.entries.Add(new InventoryEntry
                {
                    itemId = entry.itemId,
                    count = entry.count,
                    x = entry.x,
                    y = entry.y,
                    width = entry.width,
                    height = entry.height
                });
            }
            return copy;
        }

        private void CopyFrom(InventoryData other)
        {
            width = other.width;
            height = other.height;
            entries = other.entries == null ? new List<InventoryEntry>() : other.Clone().entries;
        }
    }
}

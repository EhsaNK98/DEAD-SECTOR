using UnityEngine;

namespace DeadSector
{
    /// <summary>Resolves physics layers by name so code and TagManager cannot drift apart.</summary>
    public static class GameLayers
    {
        public static int Player { get { return NamedLayer("Player", 9); } }
        public static int Infected { get { return NamedLayer("Infected", 10); } }
        public static int World { get { return NamedLayer("Default", 0); } }
        public static int PlayerMask { get { return 1 << Player; } }
        public static int InfectedMask { get { return 1 << Infected; } }
        public static int WorldMask { get { return 1 << World; } }

        private static int NamedLayer(string name, int fallback)
        {
            int layer = LayerMask.NameToLayer(name);
            return layer >= 0 ? layer : fallback;
        }
    }
}

using UnityEngine;

namespace DeadSector
{
    public sealed class LootContainer : MonoBehaviour
    {
        public string containerId;
        public int tier;
        public bool searched;
        public bool secureContainer;
        public GameRuntime runtime;

        public void Initialize(GameRuntime owner, string id, int containerTier)
        {
            runtime = owner;
            containerId = id;
            tier = containerTier;
            searched = false;
        }

        public void ResetContainer()
        {
            searched = false;
        }

        public void MarkSearched()
        {
            searched = true;
        }
    }
}

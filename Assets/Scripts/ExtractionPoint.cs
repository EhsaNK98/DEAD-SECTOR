using UnityEngine;

namespace DeadSector
{
    public sealed class ExtractionPoint : MonoBehaviour
    {
        public string pointId;
        public float radius = 3.2f;
        public GameRuntime runtime;

        public void Initialize(GameRuntime owner, string id)
        {
            runtime = owner;
            pointId = id;
        }

        public void ResetPoint()
        {
            // Extraction state belongs to the raid session, not to the persistent map object.
        }
    }
}

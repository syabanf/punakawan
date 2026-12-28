using UnityEngine;
using UnityEngine.AI;

namespace Akik
{
    /// <summary>Loads the baked walkable map while the world scene is open.</summary>
    [DefaultExecutionOrder(-100)]
    public class WorldNav : MonoBehaviour
    {
        public NavMeshData data;
        NavMeshDataInstance loaded;

        void OnEnable() => loaded = NavMesh.AddNavMeshData(data);
        void OnDisable() => loaded.Remove();
    }
}

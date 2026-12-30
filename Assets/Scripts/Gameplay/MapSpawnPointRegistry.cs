using UnityEngine;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Registers scene-specific spawn anchor transforms (e.g. Anchor_PlayerSpawn_01..08)
    /// so NetworkPlushPlayer spawns upright at the map's authored spawn points.
    /// </summary>
    public class MapSpawnPointRegistry : MonoBehaviour
    {
        public static MapSpawnPointRegistry Instance { get; private set; }

        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Vector3 lookAtCenter = new Vector3(1.7f, 0f, 1.2f);
        [SerializeField] private float spawnHeightOffset = 0.12f;

        public int Count => spawnPoints != null ? spawnPoints.Length : 0;

        public void Configure(Transform[] points, Vector3 centerToFace, float yOffset = 0.12f)
        {
            spawnPoints = points;
            lookAtCenter = centerToFace;
            spawnHeightOffset = yOffset;
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public bool TryGetSpawn(int slot, out Vector3 worldPos, out Quaternion worldRot)
        {
            if (spawnPoints == null || spawnPoints.Length == 0)
            {
                worldPos = Vector3.zero;
                worldRot = Quaternion.identity;
                return false;
            }

            int idx = ((slot % spawnPoints.Length) + spawnPoints.Length) % spawnPoints.Length;
            Transform pt = spawnPoints[idx];
            if (pt == null)
            {
                worldPos = Vector3.zero;
                worldRot = Quaternion.identity;
                return false;
            }

            worldPos = new Vector3(pt.position.x, Mathf.Max(0.05f, pt.position.y) + spawnHeightOffset, pt.position.z);

            Vector3 toCenter = lookAtCenter - worldPos;
            toCenter.y = 0f;
            float yaw = toCenter.sqrMagnitude > 0.01f
                ? Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg
                : pt.eulerAngles.y;

            // Strictly upright Y-axis rotation (guards against Blender -90 X empty export rotations)
            worldRot = Quaternion.Euler(0f, yaw, 0f);
            return true;
        }
    }
}

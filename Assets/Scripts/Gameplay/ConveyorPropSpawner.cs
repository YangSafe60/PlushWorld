using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Periodically spawns lightweight decorative physics plushies and small boxes
    /// inside the conveyor entry tunnel, enforces a strict cap on active belt props,
    /// and gently despawns any prop left forgotten off the belt after maxIdleLifetimeSeconds.
    /// </summary>
    public class ConveyorPropSpawner : MonoBehaviour
    {
        [Header("Spawn Pool")]
        [SerializeField] private GameObject[] propPrefabs;
        [SerializeField] private Transform spawnPoint;
        [SerializeField, Min(1f)] private float minSpawnInterval = 3.2f;
        [SerializeField, Min(1f)] private float maxSpawnInterval = 4.8f;
        [SerializeField, Min(1)] private int maxActiveProps = 8;
        [SerializeField, Min(10f)] private float maxIdleLifetimeSeconds = 45f;
        [SerializeField] private float beltDeckMinY = 0.45f;

        [Header("Spawn Impulse")]
        [SerializeField] private Vector3 initialWorldVelocity = new Vector3(-1.1f, 0f, 0f);
        [SerializeField] private float lateralJitter = 0.06f;

        private readonly List<ConveyorSpawnedProp> _activeProps = new List<ConveyorSpawnedProp>();
        private float _nextSpawnAt;

        public int ActivePropCount
        {
            get
            {
                PruneNullsOnly();
                return _activeProps.Count;
            }
        }

        private bool CanSpawn =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void Configure(
            GameObject[] prefabs,
            Transform point,
            Vector3 initialVel,
            float minInterval = 3.2f,
            float maxInterval = 4.8f,
            int maxActive = 8)
        {
            propPrefabs = prefabs;
            spawnPoint = point;
            initialWorldVelocity = initialVel;
            minSpawnInterval = minInterval;
            maxSpawnInterval = Mathf.Max(minInterval, maxInterval);
            maxActiveProps = Mathf.Max(1, maxActive);
        }

        private void Start()
        {
            // Register pre-placed initial scene conveyor props so the strict active cap includes them!
            ConveyorSpawnedProp[] existing = FindObjectsByType<ConveyorSpawnedProp>(FindObjectsSortMode.None);
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] != null && !_activeProps.Contains(existing[i]))
                {
                    existing[i].MarkSpawned(this);
                    _activeProps.Add(existing[i]);
                }
            }

            _nextSpawnAt = Time.time + 1.5f;
        }

        private void Update()
        {
            if (!CanSpawn) return;
            if (propPrefabs == null || propPrefabs.Length == 0) return;

            PruneInactive();

            if (Time.time < _nextSpawnAt) return;
            _nextSpawnAt = Time.time + Random.Range(minSpawnInterval, maxSpawnInterval);

            if (_activeProps.Count >= maxActiveProps) return;
            SpawnOne();
        }

        private void PruneNullsOnly()
        {
            for (int i = _activeProps.Count - 1; i >= 0; i--)
            {
                if (_activeProps[i] == null || _activeProps[i].IsDespawning)
                {
                    _activeProps.RemoveAt(i);
                }
            }
        }

        private void PruneInactive()
        {
            float now = Time.time;
            for (int i = _activeProps.Count - 1; i >= 0; i--)
            {
                ConveyorSpawnedProp p = _activeProps[i];
                if (p == null || p.IsDespawning)
                {
                    _activeProps.RemoveAt(i);
                    continue;
                }

                // Reset idle timer while a player is holding/playing with this prop
                if (p.TryGetComponent(out GrabbableObject g) && g.IsCurrentlyGrabbed)
                {
                    p.TouchActiveTimer();
                    continue;
                }

                // Fell out of the world -> immediate cleanup
                if (p.transform.position.y < -3f)
                {
                    _activeProps.RemoveAt(i);
                    p.Despawn();
                    continue;
                }

                // Forgotten off the belt (on the floor) or exceeded max idle lifetime (45s) -> smooth shrink despawn
                bool isOffBeltFloor = p.transform.position.y < beltDeckMinY;
                float idleTime = now - p.LastUngrabbedAt;
                if ((isOffBeltFloor && idleTime >= maxIdleLifetimeSeconds) || idleTime >= maxIdleLifetimeSeconds * 1.5f)
                {
                    _activeProps.RemoveAt(i);
                    p.DespawnSmooth(0.40f);
                }
            }
        }

        private void SpawnOne()
        {
            GameObject prefab = propPrefabs[Random.Range(0, propPrefabs.Length)];
            if (prefab == null) return;

            Transform origin = spawnPoint != null ? spawnPoint : transform;
            Vector3 pos = origin.position + origin.right * Random.Range(-lateralJitter, lateralJitter);
            Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            GameObject instance = Instantiate(prefab, pos, rot);
            instance.name = $"{prefab.name}_BeltProp";

            ConveyorSpawnedProp tag = instance.GetComponent<ConveyorSpawnedProp>();
            if (tag == null) tag = instance.AddComponent<ConveyorSpawnedProp>();
            tag.MarkSpawned(this);
            _activeProps.Add(tag);

            Rigidbody rb = instance.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic)
            {
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = initialWorldVelocity;
#else
                rb.velocity = initialWorldVelocity;
#endif
            }
        }

        public void NotifyDespawned(ConveyorSpawnedProp prop)
        {
            if (prop != null)
            {
                _activeProps.Remove(prop);
            }
        }

        public void NotifyExternalPropDestroyed(GameObject go)
        {
            if (go == null) return;
            for (int i = _activeProps.Count - 1; i >= 0; i--)
            {
                if (_activeProps[i] == null || _activeProps[i].gameObject == go)
                {
                    _activeProps.RemoveAt(i);
                }
            }
        }
    }
}

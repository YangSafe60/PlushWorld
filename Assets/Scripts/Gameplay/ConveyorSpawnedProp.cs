using System.Collections;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Lightweight tag identifying props tracked by ConveyorPropSpawner so the exit
    /// tunnel trigger recycles them and forgotten floor props fade out after max idle time.
    /// </summary>
    public class ConveyorSpawnedProp : MonoBehaviour
    {
        private ConveyorPropSpawner _owner;
        private bool _isDespawning;

        public float SpawnedAt { get; private set; }
        public float LastUngrabbedAt { get; private set; }
        public bool IsDespawning => _isDespawning;

        private void Awake()
        {
            SpawnedAt = Time.time;
            LastUngrabbedAt = Time.time;
        }

        public void MarkSpawned(ConveyorPropSpawner spawner)
        {
            _owner = spawner;
            SpawnedAt = Time.time;
            LastUngrabbedAt = Time.time;
        }

        public void TouchActiveTimer()
        {
            LastUngrabbedAt = Time.time;
        }

        public void Despawn()
        {
            if (_isDespawning) return;
            _isDespawning = true;
            NotifyOwner();
            Destroy(gameObject);
        }

        public void DespawnSmooth(float shrinkDuration = 0.35f)
        {
            if (_isDespawning) return;
            _isDespawning = true;
            NotifyOwner();

            if (!isActiveAndEnabled || shrinkDuration <= 0.01f)
            {
                Destroy(gameObject);
                return;
            }

            StartCoroutine(ShrinkAndDestroy(shrinkDuration));
        }

        private void NotifyOwner()
        {
            if (_owner != null)
            {
                _owner.NotifyDespawned(this);
                _owner = null;
            }
        }

        private IEnumerator ShrinkAndDestroy(float duration)
        {
            foreach (Collider c in GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
            }
            if (TryGetComponent(out Rigidbody rb))
            {
                rb.isKinematic = true;
            }

            Vector3 startScale = transform.localScale;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t * t);
                yield return null;
            }

            Destroy(gameObject);
        }
    }
}

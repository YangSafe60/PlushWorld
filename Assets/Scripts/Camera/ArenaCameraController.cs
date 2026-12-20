using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Ragdoll;

namespace PlushWorld.Camera
{
    /// <summary>
    /// Dynamic third-person / arena camera that smoothly frames one or more Active Ragdoll plushies.
    /// </summary>
    public class ArenaCameraController : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private List<Transform> targets = new List<Transform>();
        [SerializeField] private bool autoFindPlayersOnStart = true;

        [Header("Framing")]
        [SerializeField] private Vector3 baseOffset = new Vector3(0f, 3.6f, -5.8f);
        [SerializeField] private Vector3 lookAtOffset = new Vector3(0f, 0.75f, 0f);
        [SerializeField] private float minDistanceScale = 1f;
        [SerializeField] private float maxDistanceScale = 2.1f;
        [SerializeField] private float spreadZoomFactor = 0.14f;
        [SerializeField] private float followSmoothTime = 0.16f;
        [SerializeField] private float lookSmoothSpeed = 10f;

        private Vector3 _velocity;
        private Vector3 _smoothedFocus;
        private bool _hasInitialized;

        public void SetTargets(IEnumerable<Transform> newTargets)
        {
            targets.Clear();
            if (newTargets != null)
            {
                targets.AddRange(newTargets);
            }
            _hasInitialized = false;
        }

        private void Start()
        {
            if (autoFindPlayersOnStart && targets.Count == 0)
            {
                ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
                foreach (ActiveRagdollController player in players)
                {
                    if (player.HipsRb != null)
                    {
                        targets.Add(player.HipsRb.transform);
                    }
                    else
                    {
                        targets.Add(player.transform);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (targets.Count == 0) return;

            Bounds bounds = default;
            bool anyValid = false;

            for (int i = targets.Count - 1; i >= 0; i--)
            {
                if (targets[i] == null)
                {
                    targets.RemoveAt(i);
                    continue;
                }

                if (!anyValid)
                {
                    bounds = new Bounds(targets[i].position, Vector3.zero);
                    anyValid = true;
                }
                else
                {
                    bounds.Encapsulate(targets[i].position);
                }
            }

            if (!anyValid) return;

            Vector3 focusPoint = bounds.center + lookAtOffset;
            float spread = Mathf.Max(bounds.size.x, bounds.size.z);
            float zoomScale = Mathf.Clamp(minDistanceScale + spread * spreadZoomFactor, minDistanceScale, maxDistanceScale);
            Vector3 desiredPosition = focusPoint - lookAtOffset + baseOffset * zoomScale;

            if (!_hasInitialized)
            {
                _smoothedFocus = focusPoint;
                transform.position = desiredPosition;
                transform.LookAt(_smoothedFocus);
                _hasInitialized = true;
                return;
            }

            transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref _velocity, followSmoothTime);
            _smoothedFocus = Vector3.Lerp(_smoothedFocus, focusPoint, Time.deltaTime * lookSmoothSpeed);

            Vector3 lookDir = _smoothedFocus - transform.position;
            if (lookDir.sqrMagnitude > 1e-4f)
            {
                Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * lookSmoothSpeed);
            }
        }
    }
}

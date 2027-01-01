using TMPro;
using UnityEngine;
using PlushWorld.Core;
using PlushWorld.Ragdoll;

namespace PlushWorld.UI
{
    /// <summary>
    /// World-Space overhead nametag that strictly tracks the Active Ragdoll's physical
    /// Head/Hips Rigidbody (or mounted vehicle transform) in LateUpdate() — NEVER transform.root —
    /// and always billboards cleanly toward Camera.main. Works on foot & in vehicles across all modes.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerNametag : MonoBehaviour
    {
        [SerializeField] private float heightAboveHips = 1.38f;
        [SerializeField] private float heightAboveHead = 0.62f;
        [SerializeField] private float heightAboveVehicle = 1.85f;

        private ActiveRagdollController _ragdoll;
        private Transform _trackedHead;
        private Transform _trackedHips;
        private Transform _vehicleOverride;

        private Transform _labelRoot;
        private TextMeshPro _tmp;
        private string _displayName = "Peluche";

        public Vector3 CurrentWorldPosition => _labelRoot != null ? _labelRoot.position : transform.position;

        public void Initialize(string displayName, Color? tintColor = null)
        {
            _displayName = string.IsNullOrWhiteSpace(displayName) ? "Peluche" : displayName.Trim();
            _ragdoll = GetComponent<ActiveRagdollController>();
            ResolvePhysicalTarget();
            EnsureLabelCreated();
            _tmp.text = _displayName;
            if (tintColor.HasValue) _tmp.color = tintColor.Value;
            UpdatePositionAndBillboard();
        }

        public void SetDisplayName(string displayName)
        {
            _displayName = string.IsNullOrWhiteSpace(displayName) ? "Peluche" : displayName.Trim();
            if (_tmp != null) _tmp.text = _displayName;
        }

        public void SetVehicleOverride(Transform vehicleTransform)
        {
            _vehicleOverride = vehicleTransform;
        }

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
        }

        private void LateUpdate()
        {
            if (_labelRoot == null) return;
            UpdatePositionAndBillboard();
        }

        private void ResolvePhysicalTarget()
        {
            if (_ragdoll == null) _ragdoll = GetComponent<ActiveRagdollController>();

            if (_ragdoll != null)
            {
                if (_ragdoll.TryGetBone(BodyPartType.Head, out RagdollBone headBone) && headBone != null)
                {
                    _trackedHead = headBone.transform;
                }
                if (_ragdoll.HipsRb != null)
                {
                    _trackedHips = _ragdoll.HipsRb.transform;
                }
            }

            // Fallback: find any non-kinematic child Rigidbody (Pelvis/Hips/Spine) so we NEVER stick to transform.root
            if (_trackedHips == null)
            {
                foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
                {
                    if (rb != null && !rb.isKinematic)
                    {
                        _trackedHips = rb.transform;
                        break;
                    }
                }
            }
        }

        private void EnsureLabelCreated()
        {
            if (_labelRoot != null && _tmp != null) return;

            GameObject go = new GameObject("PlayerNametag_World", typeof(RectTransform));
            go.transform.SetParent(transform, false);

            _tmp = go.AddComponent<TextMeshPro>();
            _labelRoot = _tmp.rectTransform;
            _tmp.text = _displayName;
            _tmp.fontSize = 3.2f;
            _tmp.fontStyle = FontStyles.Bold;
            _tmp.alignment = TextAlignmentOptions.Center;
            _tmp.color = Color.white;
            _tmp.outlineWidth = 0.24f;
            _tmp.outlineColor = new Color32(42, 27, 18, 255);
            _tmp.rectTransform.sizeDelta = new Vector2(3.4f, 0.65f);
            _tmp.sortingOrder = 20;
        }

        private void UpdatePositionAndBillboard()
        {
            if (_trackedHead == null && _trackedHips == null)
            {
                ResolvePhysicalTarget();
            }

            Vector3 anchor;
            if (_vehicleOverride != null)
            {
                anchor = _vehicleOverride.position + Vector3.up * heightAboveVehicle;
            }
            else if (_trackedHead != null)
            {
                anchor = _trackedHead.position + Vector3.up * heightAboveHead;
            }
            else if (_trackedHips != null)
            {
                anchor = _trackedHips.position + Vector3.up * heightAboveHips;
            }
            else
            {
                anchor = transform.position + Vector3.up * 1.65f;
            }

            _labelRoot.position = anchor;

            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                Vector3 toCam = _labelRoot.position - cam.transform.position;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    _labelRoot.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }
            }
        }
    }
}

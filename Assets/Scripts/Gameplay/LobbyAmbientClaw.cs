using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Ambient overhead Toy Story-style claw controller:
    /// glides the claw smoothly along the yellow overhead crane rail, performs a gentle
    /// vertical dip on Claw_Head, and periodically opens/closes the 3 articulated prongs.
    /// Purely ambient background motion with zero interference on gameplay/players.
    /// </summary>
    public class LobbyAmbientClaw : MonoBehaviour
    {
        [Header("Rail Patrol")]
        [SerializeField] private Vector3 localPatrolAxis = Vector3.right;
        [SerializeField] private float patrolRange = 3.2f;
        [SerializeField] private float patrolSpeed = 0.28f;
        [SerializeField] private float phaseOffset = 0f;

        [Header("Claw Head Vertical Motion")]
        [SerializeField] private Transform clawHead;
        [SerializeField] private float verticalDropAmplitude = 0.32f;
        [SerializeField] private float verticalSpeed = 0.55f;

        [Header("Articulated 3-Prong Grab Cycle")]
        [SerializeField] private Transform[] prongs = new Transform[3];
        [SerializeField] private Vector3[] prongHingeAxes = new Vector3[3];
        [SerializeField] private float prongOpenAngleDeg = 22f;
        [SerializeField] private float grabCycleSpeed = 0.85f;

        private Vector3 _originLocalPos;
        private Vector3 _headOriginLocalPos;
        private Quaternion[] _prongRestRotations;

        public void Configure(
            Transform head,
            Transform[] clawProngs,
            Vector3 patrolAxis,
            float range,
            float speed,
            float phase,
            float dropAmp = 0.32f,
            float openAngleDeg = 22f)
        {
            clawHead = head;
            prongs = clawProngs;
            localPatrolAxis = patrolAxis.sqrMagnitude > 1e-4f ? patrolAxis.normalized : Vector3.right;
            patrolRange = range;
            patrolSpeed = speed;
            phaseOffset = phase;
            verticalDropAmplitude = dropAmp;
            prongOpenAngleDeg = openAngleDeg;

            ComputeHingeAxes();
        }

        private void Awake()
        {
            _originLocalPos = transform.localPosition;
            if (clawHead != null)
            {
                _headOriginLocalPos = clawHead.localPosition;
            }

            if (prongs != null && prongs.Length > 0)
            {
                if (prongHingeAxes == null || prongHingeAxes.Length != prongs.Length)
                {
                    ComputeHingeAxes();
                }

                _prongRestRotations = new Quaternion[prongs.Length];
                for (int i = 0; i < prongs.Length; i++)
                {
                    if (prongs[i] != null)
                    {
                        _prongRestRotations[i] = prongs[i].localRotation;
                    }
                }
            }
        }

        private void ComputeHingeAxes()
        {
            if (prongs == null || prongs.Length == 0) return;

            prongHingeAxes = new Vector3[prongs.Length];
            for (int i = 0; i < prongs.Length; i++)
            {
                Transform p = prongs[i];
                if (p == null)
                {
                    prongHingeAxes[i] = Vector3.right;
                    continue;
                }

                // Prong sits radially away from Claw_Head's center in XZ; hinge axis is tangent = Cross(up, radial)
                Vector3 radial = p.localPosition;
                radial.y = 0f;
                if (radial.sqrMagnitude < 1e-5f)
                {
                    prongHingeAxes[i] = Vector3.right;
                }
                else
                {
                    prongHingeAxes[i] = Vector3.Cross(Vector3.up, radial.normalized).normalized;
                }
            }
        }

        private void Update()
        {
            float t = Time.time;

            // 1. Smooth horizontal patrol along yellow overhead crane rail
            float slide = Mathf.Sin(t * patrolSpeed + phaseOffset) * patrolRange;
            transform.localPosition = _originLocalPos + localPatrolAxis * slide;

            // 2. Subtle vertical dip on Claw_Head
            if (clawHead != null)
            {
                float dip = (Mathf.Sin(t * verticalSpeed + phaseOffset * 1.4f) * 0.5f + 0.5f) * verticalDropAmplitude;
                clawHead.localPosition = _headOriginLocalPos + Vector3.down * dip;
            }

            // 3. Periodic smooth opening & closing of the 3 prongs around their exact hinge pins
            if (prongs != null && _prongRestRotations != null && prongHingeAxes != null)
            {
                float openFactor = Mathf.Sin(t * grabCycleSpeed + phaseOffset * 0.7f) * 0.5f + 0.5f;
                float angle = Mathf.SmoothStep(0f, prongOpenAngleDeg, openFactor);

                int count = Mathf.Min(prongs.Length, _prongRestRotations.Length);
                for (int i = 0; i < count; i++)
                {
                    Transform p = prongs[i];
                    if (p == null) continue;
                    Vector3 axis = i < prongHingeAxes.Length && prongHingeAxes[i].sqrMagnitude > 1e-4f
                        ? prongHingeAxes[i]
                        : Vector3.right;
                    p.localRotation = _prongRestRotations[i] * Quaternion.AngleAxis(angle, axis);
                }
            }
        }
    }
}

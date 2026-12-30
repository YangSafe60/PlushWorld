using UnityEngine;

namespace PlushWorld.Lobby
{
    public enum WeightCategory
    {
        Light = 0,
        Medium = 1,
        Heavy = 2
    }

    /// <summary>
    /// Marks a physics prop as grabbable by Active Ragdoll players and defines how
    /// its physical weight affects carry movement speed, lift height, joint effort,
    /// two-hand requirement, and throw impulse.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class GrabbableObject : MonoBehaviour
    {
        [Header("Weight Profile")]
        [SerializeField] private WeightCategory weightCategory = WeightCategory.Light;
        [SerializeField, Min(0.1f)] private float mass = 1.2f;
        [SerializeField, Range(0.25f, 1.0f)] private float moveSpeedMultiplier = 0.95f;
        [SerializeField, Range(0.15f, 2.0f)] private float throwForceMultiplier = 1.20f;
        [SerializeField, Range(-0.2f, 1.2f)] private float liftHeightOffset = 0.68f;
        [SerializeField] private bool requiresTwoHands = false;

        [Header("Grab Joint Tuning")]
        [SerializeField, Min(10f)] private float jointPositionSpring = 180f;
        [SerializeField, Min(1f)] private float jointPositionDamper = 22f;
        [SerializeField, Min(20f)] private float jointMaxHorizontalForce = 340f;
        [SerializeField, Min(20f)] private float jointMaxVerticalForce = 320f;
        [SerializeField, Min(100f)] private float jointBreakForce = 1200f;

        private Rigidbody _rb;
        private Collider[] _colliders;

        public WeightCategory WeightCategory => weightCategory;
        public float Mass => mass;
        public float MoveSpeedMultiplier => moveSpeedMultiplier;
        public float ThrowForceMultiplier => throwForceMultiplier;
        public float LiftHeightOffset => liftHeightOffset;
        public bool RequiresTwoHands => requiresTwoHands;
        public float JointPositionSpring => jointPositionSpring;
        public float JointPositionDamper => jointPositionDamper;
        public float JointMaxHorizontalForce => jointMaxHorizontalForce;
        public float JointMaxVerticalForce => jointMaxVerticalForce;
        public float JointBreakForce => jointBreakForce;

        public Rigidbody Rb
        {
            get
            {
                if (_rb == null) _rb = GetComponent<Rigidbody>();
                return _rb;
            }
        }

        public Collider[] Colliders
        {
            get
            {
                if (_colliders == null || _colliders.Length == 0)
                {
                    _colliders = GetComponentsInChildren<Collider>(true);
                }
                return _colliders;
            }
        }

        public bool IsCurrentlyGrabbed { get; private set; }
        public Transform CurrentGrabber { get; private set; }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _colliders = GetComponentsInChildren<Collider>(true);
            SyncRigidbodySettings();
        }

        private void OnValidate()
        {
            if (mass < 0.1f) mass = 0.1f;
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_rb != null)
            {
                _rb.mass = mass;
                _rb.interpolation = RigidbodyInterpolation.Interpolate;
                _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            }
        }

        public void SetGrabbedState(bool grabbed, Transform grabber = null)
        {
            IsCurrentlyGrabbed = grabbed;
            CurrentGrabber = grabbed ? grabber : null;
        }

        public void ApplyWeightPreset(WeightCategory category, float? overrideMass = null)
        {
            weightCategory = category;

            switch (category)
            {
                case WeightCategory.Light:
                    mass = overrideMass ?? 1.2f;
                    moveSpeedMultiplier = 0.95f;
                    throwForceMultiplier = 1.20f;
                    // Chest/shoulder height so light plushies sit neatly between paws (never floating in front of face)
                    liftHeightOffset = 0.10f;
                    requiresTwoHands = false;
                    jointPositionSpring = 220f;
                    jointPositionDamper = 24f;
                    jointMaxHorizontalForce = 360f;
                    jointMaxVerticalForce = 340f;
                    jointBreakForce = 1200f;
                    break;

                case WeightCategory.Medium:
                    mass = overrideMass ?? 5.0f;
                    moveSpeedMultiplier = 0.80f;
                    throwForceMultiplier = 0.85f;
                    // Mid-chest/belly carry
                    liftHeightOffset = 0.02f;
                    requiresTwoHands = false;
                    jointPositionSpring = 280f;
                    jointPositionDamper = 34f;
                    jointMaxHorizontalForce = 520f;
                    jointMaxVerticalForce = 400f;
                    jointBreakForce = 1600f;
                    break;

                case WeightCategory.Heavy:
                    mass = overrideMass ?? 13.5f;
                    moveSpeedMultiplier = 0.55f;
                    throwForceMultiplier = 0.45f;
                    // Low belly/hip haul; vertical force stays strained so weight is felt
                    liftHeightOffset = -0.06f;
                    requiresTwoHands = true;
                    jointPositionSpring = 320f;
                    jointPositionDamper = 46f;
                    jointMaxHorizontalForce = 680f;
                    jointMaxVerticalForce = 240f;
                    jointBreakForce = 2200f;
                    break;
            }

            SyncRigidbodySettings();
        }

        public void SyncRigidbodySettings()
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            if (_rb == null) return;

            _rb.mass = Mathf.Max(0.1f, mass);
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            float linDrag = weightCategory == WeightCategory.Heavy ? 0.85f : (weightCategory == WeightCategory.Medium ? 0.55f : 0.40f);
            float angDrag = weightCategory == WeightCategory.Heavy ? 1.10f : (weightCategory == WeightCategory.Medium ? 0.75f : 0.55f);
#if UNITY_6000_0_OR_NEWER
            _rb.linearDamping = linDrag;
            _rb.angularDamping = angDrag;
#else
            _rb.drag = linDrag;
            _rb.angularDrag = angDrag;
#endif
        }
    }
}

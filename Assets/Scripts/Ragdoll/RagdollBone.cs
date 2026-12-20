using UnityEngine;

namespace PlushWorld.Ragdoll
{
    public enum BodyPartType
    {
        Hips,
        Spine,
        Chest,
        Neck,
        Head,
        UpperArmL,
        LowerArmL,
        UpperArmR,
        LowerArmR,
        UpperLegL,
        LowerLegL,
        UpperLegR,
        LowerLegR,
        Tail
    }

    /// <summary>
    /// Lightweight component placed on each simulated bone of the Active Ragdoll.
    /// Caches physics references and rest rotations in both local and character space.
    /// </summary>
    public class RagdollBone : MonoBehaviour
    {
        [SerializeField] private BodyPartType partType;
        [SerializeField, Min(0f)] private float springMultiplier = 1f;

        public BodyPartType PartType => partType;
        public float SpringMultiplier => springMultiplier;
        public Rigidbody Rb { get; private set; }
        public ConfigurableJoint Joint { get; private set; }
        public Collider BoneCollider { get; private set; }
        public Vector3 InitialLocalPosition { get; private set; }
        public Quaternion InitialLocalRotation { get; private set; }
        public Quaternion InitialWorldRotation { get; private set; }
        public Quaternion RestRotationInCharacterSpace { get; private set; } = Quaternion.identity;
        public Quaternion ParentRestRotationInCharacterSpace { get; private set; } = Quaternion.identity;

        private void Awake()
        {
            CacheComponents();
        }

        private void OnValidate()
        {
            CacheComponents();
        }

        public void Configure(BodyPartType type, float multiplier = 1f)
        {
            partType = type;
            springMultiplier = multiplier;
            CacheComponents();
        }

        public void CacheComponents()
        {
            if (Rb == null) Rb = GetComponent<Rigidbody>();
            if (Joint == null) Joint = GetComponent<ConfigurableJoint>();
            if (BoneCollider == null) BoneCollider = GetComponent<Collider>();
            InitialLocalPosition = transform.localPosition;
            InitialLocalRotation = transform.localRotation;
            InitialWorldRotation = transform.rotation;
        }

        public void CacheCharacterSpaceRest(Transform characterRoot)
        {
            if (characterRoot == null) return;
            Quaternion invRoot = Quaternion.Inverse(characterRoot.rotation);
            RestRotationInCharacterSpace = invRoot * transform.rotation;
            ParentRestRotationInCharacterSpace = transform.parent != null
                ? invRoot * transform.parent.rotation
                : Quaternion.identity;
        }
    }
}

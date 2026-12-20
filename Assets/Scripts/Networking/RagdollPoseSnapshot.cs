using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Allocation-free network snapshot of the 14-bone Active Ragdoll pose (Hips world transform + 13 child local rotations).
    /// </summary>
    public struct RagdollPoseSnapshot : INetworkSerializable
    {
        public Vector3 hipsPos;
        public Quaternion hipsRot;

        public Quaternion b0;  // Spine
        public Quaternion b1;  // Chest
        public Quaternion b2;  // Neck
        public Quaternion b3;  // Head
        public Quaternion b4;  // UpperArmL
        public Quaternion b5;  // LowerArmL
        public Quaternion b6;  // UpperArmR
        public Quaternion b7;  // LowerArmR
        public Quaternion b8;  // UpperLegL
        public Quaternion b9;  // LowerLegL
        public Quaternion b10; // UpperLegR
        public Quaternion b11; // LowerLegR
        public Quaternion b12; // Tail

        public Quaternion GetBoneRot(int index)
        {
            return index switch
            {
                0 => b0,
                1 => b1,
                2 => b2,
                3 => b3,
                4 => b4,
                5 => b5,
                6 => b6,
                7 => b7,
                8 => b8,
                9 => b9,
                10 => b10,
                11 => b11,
                12 => b12,
                _ => Quaternion.identity
            };
        }

        public void SetBoneRot(int index, Quaternion q)
        {
            switch (index)
            {
                case 0: b0 = q; break;
                case 1: b1 = q; break;
                case 2: b2 = q; break;
                case 3: b3 = q; break;
                case 4: b4 = q; break;
                case 5: b5 = q; break;
                case 6: b6 = q; break;
                case 7: b7 = q; break;
                case 8: b8 = q; break;
                case 9: b9 = q; break;
                case 10: b10 = q; break;
                case 11: b11 = q; break;
                case 12: b12 = q; break;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref hipsPos);
            serializer.SerializeValue(ref hipsRot);
            serializer.SerializeValue(ref b0);
            serializer.SerializeValue(ref b1);
            serializer.SerializeValue(ref b2);
            serializer.SerializeValue(ref b3);
            serializer.SerializeValue(ref b4);
            serializer.SerializeValue(ref b5);
            serializer.SerializeValue(ref b6);
            serializer.SerializeValue(ref b7);
            serializer.SerializeValue(ref b8);
            serializer.SerializeValue(ref b9);
            serializer.SerializeValue(ref b10);
            serializer.SerializeValue(ref b11);
            serializer.SerializeValue(ref b12);
        }
    }
}

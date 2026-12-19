using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Lightweight spring motion for optional coat hems, straps, loose fabric and cape bones.
    /// Assign exact bones in the Inspector for production rigs; name discovery is only a fallback.
    /// No Cloth package, jobs or per-frame allocations are required.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(815)]
    public sealed class AurexCharacterClothMotionDriver : MonoBehaviour
    {
        [Serializable]
        private sealed class ClothBone
        {
            public Transform transform;
            public Vector3 restEuler;
            public Vector3 angle;
            public Vector3 angularVelocity;
            public float weight = 1f;
        }

        [SerializeField] private Transform[] clothBones = new Transform[0];
        [SerializeField, Range(0f, 24f)] private float movementSwing = 10f;
        [SerializeField, Range(0f, 24f)] private float windSwing = 8f;
        [SerializeField, Range(0.1f, 30f)] private float springStrength = 13f;
        [SerializeField, Range(0.1f, 15f)] private float springDamping = 5f;
        [SerializeField, Range(1f, 40f)] private float maximumAngle = 20f;
        [SerializeField, Range(0f, 1f)] private float wetDamping = 0.55f;
        [SerializeField] private bool discoverBonesByName = true;

        private readonly List<ClothBone> bones = new List<ClothBone>();
        private Vector3 previousRootPosition;
        private Vector3 movementVelocity;
        private Vector3 windDirection = Vector3.right;
        private float wind01;
        private float wetness01;
        private bool swimming;

        public int BoneCount => bones.Count;

        public void Initialize(Transform[] hierarchy)
        {
            bones.Clear();
            previousRootPosition = transform.position;
            if (clothBones == null || clothBones.Length == 0)
                clothBones = discoverBonesByName ? DiscoverBones(hierarchy) : new Transform[0];

            for (int i = 0; i < clothBones.Length; i++)
            {
                Transform bone = clothBones[i];
                if (bone == null) continue;
                bones.Add(new ClothBone
                {
                    transform = bone,
                    restEuler = bone.localEulerAngles,
                    weight = Mathf.Lerp(0.8f, 1.15f, (i % 4) / 3f)
                });
            }
        }

        public void SetEnvironment(Vector3 movementWorldVelocity, Vector3 windWorldDirection,
            float windStrength01, float wetness, bool isSwimming)
        {
            movementVelocity = movementWorldVelocity;
            if (windWorldDirection.sqrMagnitude > 0.0001f)
                windDirection = windWorldDirection.normalized;
            wind01 = Mathf.Clamp01(windStrength01);
            wetness01 = Mathf.Clamp01(wetness);
            swimming = isSwimming;
        }

        private void LateUpdate()
        {
            if (bones.Count == 0) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.04f);
            Vector3 rootVelocity = (transform.position - previousRootPosition) / dt;
            previousRootPosition = transform.position;
            Vector3 velocity = movementVelocity.sqrMagnitude > 0.0001f ? movementVelocity : rootVelocity;
            Vector3 localVelocity = transform.InverseTransformDirection(velocity);
            Vector3 localWind = transform.InverseTransformDirection(windDirection) * wind01;

            float dampingScale = Mathf.Clamp01(1f - wetness01 * wetDamping - (swimming ? 0.48f : 0f));
            for (int i = 0; i < bones.Count; i++)
            {
                ClothBone bone = bones[i];
                if (bone.transform == null) continue;

                Vector3 target = new Vector3(
                    Mathf.Clamp(-localVelocity.z * 0.52f + localWind.z * windSwing, -maximumAngle, maximumAngle),
                    Mathf.Clamp(localWind.x * windSwing * 0.25f, -maximumAngle * 0.3f, maximumAngle * 0.3f),
                    Mathf.Clamp(-localVelocity.x * 0.72f + localWind.x * windSwing, -maximumAngle, maximumAngle));
                target *= dampingScale * bone.weight;
                float spring = springStrength * (swimming ? 0.65f : 1f);
                Vector3 acceleration = (target - bone.angle) * spring - bone.angularVelocity * springDamping;
                bone.angularVelocity += acceleration * dt;
                bone.angle += bone.angularVelocity * dt;
                bone.angle.x = Mathf.Clamp(bone.angle.x, -maximumAngle, maximumAngle);
                bone.angle.y = Mathf.Clamp(bone.angle.y, -maximumAngle, maximumAngle);
                bone.angle.z = Mathf.Clamp(bone.angle.z, -maximumAngle, maximumAngle);

                Quaternion rest = Quaternion.Euler(bone.restEuler);
                Quaternion offset = Quaternion.Euler(bone.angle);
                bone.transform.localRotation = rest * offset;
            }
        }

        private static Transform[] DiscoverBones(Transform[] hierarchy)
        {
            Transform[] all = hierarchy ?? new Transform[0];
            List<Transform> found = new List<Transform>();
            for (int i = 0; i < all.Length; i++)
            {
                Transform candidate = all[i];
                if (candidate == null) continue;
                string name = candidate.name.ToLowerInvariant();
                bool matches = name.StartsWith("rig_clothbone")
                    || name.StartsWith("clothbone_")
                    || name.StartsWith("rig_jackettail")
                    || name.StartsWith("rig_cape")
                    || name.StartsWith("rig_loosestrap");
                if (matches) found.Add(candidate);
            }
            return found.ToArray();
        }

        private void OnDisable()
        {
            for (int i = 0; i < bones.Count; i++)
            {
                if (bones[i].transform != null)
                    bones[i].transform.localRotation = Quaternion.Euler(bones[i].restEuler);
                bones[i].angle = Vector3.zero;
                bones[i].angularVelocity = Vector3.zero;
            }
        }
    }
}
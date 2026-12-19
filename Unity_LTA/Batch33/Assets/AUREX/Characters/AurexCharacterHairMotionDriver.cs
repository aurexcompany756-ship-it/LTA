using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Low-cost secondary hair motion. Assign hair-bone transforms in the inspector or let it
    /// discover children whose names start with Rig_Hair / Hair_ / Ponytail.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(810)]
    public sealed class AurexCharacterHairMotionDriver : MonoBehaviour
    {
        [Serializable]
        private sealed class HairBone
        {
            public Transform transform;
            public Quaternion restRotation;
            public float phase;
            public float weight;
        }

        [SerializeField] private Transform[] hairBones = new Transform[0];
        [SerializeField, Range(0f, 30f)] private float maximumSwayDegrees = 11f;
        [SerializeField, Range(0f, 20f)] private float maximumWindDegrees = 8f;
        [SerializeField, Range(0f, 1f)] private float wetDamping = 0.42f;
        [SerializeField, Range(0.1f, 12f)] private float response = 5.5f;

        private readonly List<HairBone> bones = new List<HairBone>();
        private Transform root;
        private AurexPlayerMotor playerMotor;
        private AurexWeatherSystem weatherSystem;
        private Vector3 previousPosition;
        private Vector3 smoothedVelocity;
        private Vector3 windDirection = Vector3.right;
        private float windStrength;
        private float wetness;
        private bool swimming;
        private float groomStartedAt = -1f;
        private float groomStrength;
        private float groomSide = 1f;

        public int BoneCount => bones.Count;

        public void TriggerGroomingMotion(float strength01 = 0.7f, int side = 1)
        {
            groomStartedAt = Time.time;
            groomStrength = Mathf.Clamp01(strength01);
            groomSide = side < 0 ? -1f : 1f;
        }

        public void Initialize(Transform[] hierarchy, AurexPlayerMotor motor = null, AurexWeatherSystem weather = null)
        {
            bones.Clear();
            root = transform;
            playerMotor = motor;
            weatherSystem = weather;
            previousPosition = root.position;
            smoothedVelocity = Vector3.zero;

            if (hairBones == null || hairBones.Length == 0)
            {
                List<Transform> discovered = new List<Transform>();
                Transform[] all = hierarchy ?? GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    Transform candidate = all[i];
                    if (candidate == null || candidate == root) continue;
                    string name = candidate.name.ToLowerInvariant();
                    bool isHair = name.StartsWith("rig_hair") || name.StartsWith("hair_")
                        || name.Contains("ponytail") || name.Contains("hairstrand");
                    if (isHair) discovered.Add(candidate);
                }
                hairBones = discovered.ToArray();
            }

            for (int i = 0; i < hairBones.Length; i++)
            {
                Transform bone = hairBones[i];
                if (bone == null) continue;
                bones.Add(new HairBone
                {
                    transform = bone,
                    restRotation = bone.localRotation,
                    phase = i * 0.73f,
                    weight = Mathf.Lerp(0.65f, 1.15f, (i % 5) / 4f)
                });
            }
        }

        public void SetEnvironment(Vector3 windWorldDirection, float wind01, float rainWetness01, bool isSwimming)
        {
            if (windWorldDirection.sqrMagnitude > 0.0001f) windDirection = windWorldDirection.normalized;
            windStrength = Mathf.Clamp01(wind01);
            wetness = Mathf.Clamp01(rainWetness01);
            swimming = isSwimming;
        }

        private void LateUpdate()
        {
            if (bones.Count == 0 || root == null) return;
            if (weatherSystem != null) wetness = Mathf.Clamp01(weatherSystem.Wetness01);
            if (playerMotor != null) swimming = playerMotor.IsSwimming;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 velocity = (root.position - previousPosition) / dt;
            previousPosition = root.position;
            velocity.y = 0f;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, 1f - Mathf.Exp(-response * dt));

            Vector3 localVelocity = root.InverseTransformDirection(smoothedVelocity);
            Vector3 localWind = root.InverseTransformDirection(windDirection) * windStrength;
            float damping = Mathf.Clamp01(1f - wetness * wetDamping - (swimming ? 0.48f : 0f));
            float swayX = Mathf.Clamp(-localVelocity.x * 1.8f, -maximumSwayDegrees, maximumSwayDegrees);
            float swayZ = Mathf.Clamp(-localVelocity.z * 1.15f, -maximumSwayDegrees, maximumSwayDegrees);
            float windX = localWind.x * maximumWindDegrees;
            float windZ = localWind.z * maximumWindDegrees;
            float groom = 0f;
            if (groomStartedAt >= 0f)
            {
                float groomT = Mathf.Clamp01((Time.time - groomStartedAt) / 0.48f);
                groom = Mathf.Sin(groomT * Mathf.PI) * 16f * groomStrength * groomSide;
                if (groomT >= 1f) groomStartedAt = -1f;
            }

            for (int i = 0; i < bones.Count; i++)
            {
                HairBone bone = bones[i];
                if (bone.transform == null) continue;
                float wave = Mathf.Sin(Time.time * (swimming ? 1.2f : 2.25f) + bone.phase);
                float flutter = swimming ? 0.35f : 1f;
                Quaternion offset = Quaternion.Euler(
                    (swayZ * 0.48f + windZ + wave * 1.3f) * damping * bone.weight,
                    wave * 0.65f * damping * flutter,
                    (swayX * 0.7f + windX + wave * 1.8f + groom * (0.55f + (i % 3) * 0.12f)) * damping * bone.weight);
                bone.transform.localRotation = Quaternion.Slerp(bone.transform.localRotation,
                    bone.restRotation * offset, 1f - Mathf.Exp(-response * dt));
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < bones.Count; i++)
                if (bones[i].transform != null) bones[i].transform.localRotation = bones[i].restRotation;
        }
    }
}
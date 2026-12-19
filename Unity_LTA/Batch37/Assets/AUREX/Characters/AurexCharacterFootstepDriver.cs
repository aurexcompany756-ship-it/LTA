using System;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    public enum AurexCharacterFootstepSurface
    {
        Default, Concrete, Asphalt, Grass, Gravel, Sand, Wood, Metal, Water, Snow, Mud
    }

    [Serializable]
    public sealed class AurexCharacterFootstepSurfaceEvent : UnityEvent<AurexCharacterFootstepSurface> { }

    [Serializable]
    public sealed class AurexCharacterFootstepSideEvent : UnityEvent<bool> { }

    [Serializable]
    public sealed class AurexCharacterFootstepProfile
    {
        public AurexCharacterFootstepSurface surface;
        public PhysicMaterial physicMaterial;
        public string fallbackTag;
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 0.8f;
        [Range(0f, 0.3f)] public float pitchJitter = 0.06f;
        [Range(0f, 0.1f)] public float dirtPerStep;
        [Range(0f, 0.1f)] public float wetnessPerStep;
    }

    /// <summary>
    /// Surface-aware footsteps with optional automatic cadence or explicit Animator foot events.
    /// It dispatches surface/side events even when no audio clip is configured.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterFootstepDriver : MonoBehaviour
    {
        [SerializeField] private AurexCharacterFootstepProfile[] profiles = new AurexCharacterFootstepProfile[0];
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private Transform leftFoot;
        [SerializeField] private Transform rightFoot;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private bool automaticCadence = true;
        [SerializeField, Min(0.1f)] private float minimumStepSpeed = 0.65f;
        [SerializeField, Min(0.2f)] private float walkStepDistance = 1.28f;
        [SerializeField, Min(0.2f)] private float sprintStepDistance = 1.62f;
        [SerializeField, Min(0.2f)] private float crouchStepDistance = 0.92f;
        [SerializeField, Min(0.05f)] private float rayStartHeight = 0.22f;
        [SerializeField, Min(0.05f)] private float rayDistance = 0.6f;
        [SerializeField, Range(0f, 0.2f)] private float footSurfaceOffset = 0.025f;
        [SerializeField] private AurexCharacterFootstepSurfaceEvent onFootstepSurface =
            new AurexCharacterFootstepSurfaceEvent();
        [SerializeField] private AurexCharacterFootstepSideEvent onFootstepSide =
            new AurexCharacterFootstepSideEvent();

        private CharacterController characterController;
        private AurexCharacterSurfaceResponseDriver surfaceResponse;
        private AurexPlayerMotor playerMotor;
        private Vector3 previousPosition;
        private Vector3 externalVelocity;
        private float distanceSinceStep;
        private bool externalGrounded = true;
        private bool externalSwimming;
        private bool externalCrouching;
        private bool externalSprinting;
        private bool hasExternalMovement;
        private bool nextFootIsLeft = true;
        private float nextStepAt;
        private AurexCharacterFootstepSurface lastSurface = AurexCharacterFootstepSurface.Default;

        public AurexCharacterFootstepSurface LastSurface => lastSurface;
        public bool NextStepIsLeft => nextFootIsLeft;

        public void Initialize(Animator animator, AurexCharacterSurfaceResponseDriver response,
            AurexPlayerMotor motor = null)
        {
            characterController = GetComponent<CharacterController>();
            surfaceResponse = response;
            playerMotor = motor;
            previousPosition = transform.position;
            if (animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman)
            {
                if (leftFoot == null) leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                if (rightFoot == null) rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        public void SetMovementState(Vector3 worldVelocity, bool grounded, bool sprinting, bool crouching, bool swimming)
        {
            externalVelocity = worldVelocity;
            externalGrounded = grounded;
            externalSprinting = sprinting;
            externalCrouching = crouching;
            externalSwimming = swimming;
            hasExternalMovement = true;
        }

        public void UseAutomaticMovementSampling()
        {
            hasExternalMovement = false;
        }

        public void AnimationEventLeftFoot()
        {
            TriggerFootstep(true);
        }

        public void AnimationEventRightFoot()
        {
            TriggerFootstep(false);
        }

        public void TriggerFootstep(bool isLeftFoot)
        {
            if (Time.time < nextStepAt) return;
            nextStepAt = Time.time + 0.045f;
            Vector3 footPosition = GetFootPosition(isLeftFoot);
            RaycastHit hit;
            Vector3 origin = footPosition + Vector3.up * rayStartHeight;
            AurexCharacterFootstepSurface surface = AurexCharacterFootstepSurface.Default;
            AurexCharacterFootstepProfile profile = null;

            if (Physics.Raycast(origin, Vector3.down, out hit, rayStartHeight + rayDistance,
                groundMask, QueryTriggerInteraction.Ignore))
            {
                footPosition = hit.point + hit.normal * footSurfaceOffset;
                profile = ResolveProfile(hit.collider);
                if (profile != null) surface = profile.surface;
            }

            lastSurface = surface;
            onFootstepSurface.Invoke(surface);
            onFootstepSide.Invoke(isLeftFoot);
            PlaySurfaceAudio(profile);
            ApplySurfaceAccumulation(profile);
            nextFootIsLeft = !isLeftFoot;
        }

        private void Update()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 velocity;
            bool grounded;
            bool swimming;
            bool sprinting;
            bool crouching;

            if (hasExternalMovement)
            {
                velocity = externalVelocity;
                grounded = externalGrounded;
                swimming = externalSwimming;
                sprinting = externalSprinting;
                crouching = externalCrouching;
            }
            else
            {
                velocity = characterController != null
                    ? characterController.velocity
                    : (transform.position - previousPosition) / dt;
                grounded = characterController != null
                    ? characterController.isGrounded
                    : Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down,
                        rayStartHeight + rayDistance, groundMask, QueryTriggerInteraction.Ignore);
                swimming = playerMotor != null && playerMotor.IsSwimming;
                sprinting = false;
                crouching = false;
            }

            previousPosition = transform.position;
            velocity.y = 0f;
            float speed = velocity.magnitude;
            if (!automaticCadence || !grounded || swimming || speed < minimumStepSpeed)
            {
                if (speed < minimumStepSpeed || !grounded || swimming) distanceSinceStep = 0f;
                return;
            }

            float stride = crouching ? crouchStepDistance : (sprinting ? sprintStepDistance : walkStepDistance);
            distanceSinceStep += speed * dt;
            while (distanceSinceStep >= stride)
            {
                distanceSinceStep -= stride;
                TriggerFootstep(nextFootIsLeft);
            }
        }

        private Vector3 GetFootPosition(bool isLeftFoot)
        {
            Transform foot = isLeftFoot ? leftFoot : rightFoot;
            return foot != null ? foot.position : transform.position + Vector3.up * 0.05f;
        }

        private AurexCharacterFootstepProfile ResolveProfile(Collider ground)
        {
            if (ground == null || profiles == null) return null;
            PhysicMaterial material = ground.sharedMaterial;
            for (int i = 0; i < profiles.Length; i++)
            {
                AurexCharacterFootstepProfile profile = profiles[i];
                if (profile == null) continue;
                if (profile.physicMaterial != null && profile.physicMaterial == material) return profile;
                if (!string.IsNullOrEmpty(profile.fallbackTag) && ground.CompareTag(profile.fallbackTag)) return profile;
            }
            return FindProfile(AurexCharacterFootstepSurface.Default);
        }

        private AurexCharacterFootstepProfile FindProfile(AurexCharacterFootstepSurface surface)
        {
            if (profiles == null) return null;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && profiles[i].surface == surface) return profiles[i];
            return null;
        }

        private void PlaySurfaceAudio(AurexCharacterFootstepProfile profile)
        {
            if (audioSource == null || profile == null || profile.clips == null || profile.clips.Length == 0) return;
            AudioClip clip = profile.clips[UnityEngine.Random.Range(0, profile.clips.Length)];
            if (clip == null) return;
            float originalPitch = audioSource.pitch;
            audioSource.pitch = originalPitch + UnityEngine.Random.Range(-profile.pitchJitter, profile.pitchJitter);
            audioSource.PlayOneShot(clip, profile.volume);
            audioSource.pitch = originalPitch;
        }

        private void ApplySurfaceAccumulation(AurexCharacterFootstepProfile profile)
        {
            if (surfaceResponse == null || profile == null) return;
            if (profile.dirtPerStep > 0f) surfaceResponse.AddDirt(profile.dirtPerStep);
            if (profile.wetnessPerStep > 0f)
                surfaceResponse.SetSurfaceState(
                    Mathf.Clamp01(surfaceResponse.Wetness01 + profile.wetnessPerStep),
                    surfaceResponse.Dirt01,
                    surfaceResponse.Snow01);
        }
    }
}
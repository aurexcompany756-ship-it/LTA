using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Adds low-amplitude secondary motion to authored locomotion: acceleration, braking,
    /// pivots, stride rhythm and stop settling. Animator remains authoritative for the main gait.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(892)]
    public sealed class AurexCharacterLocomotionPolishDriver : MonoBehaviour
    {
        [Header("Rig overrides")]
        [SerializeField] private Transform spineRoot;
        [SerializeField] private Transform neckRoot;
        [SerializeField] private Transform leftShoulder;
        [SerializeField] private Transform rightShoulder;
        [Header("Motion response")]
        [SerializeField, Range(0.1f, 24f)] private float response = 10f;
        [SerializeField, Range(0f, 8f)] private float accelerationLean = 2.8f;
        [SerializeField, Range(0f, 8f)] private float brakingLean = 3.2f;
        [SerializeField, Range(0f, 8f)] private float turnLean = 2.4f;
        [SerializeField, Range(0f, 8f)] private float shoulderSwing = 3.2f;
        [SerializeField, Range(0f, 5f)] private float headStabilization = 1.8f;
        [SerializeField, Range(0f, 5f)] private float stopSettle = 1.6f;
        [SerializeField, Range(0.1f, 12f)] private float maximumLean = 6f;
        [SerializeField, Range(0.1f, 8f)] private float gaitFrequency = 2.7f;
        [SerializeField, Range(0f, 1f)] private float swimmingMotionScale = 0.22f;

        private Vector3 requestedVelocity;
        private Vector3 smoothedVelocity;
        private Vector3 previousPosition;
        private Vector3 previousForward;
        private float externalTurnInput;
        private float gaitPhase;
        private float previousSpeed;
        private float stopPulse;
        private float stopPulseVelocity;
        private bool grounded = true;
        private bool sprinting;
        private bool crouching;
        private bool swimming;
        private bool aiming;
        private bool interacting;
        private bool externalMovement;
        private bool initialized;

        private readonly Transform[] bones = new Transform[4];
        private readonly Quaternion[] lastFinal = new Quaternion[4];
        private readonly Quaternion[] lastOffset = new Quaternion[4];
        private readonly Quaternion[] currentOffset = new Quaternion[4];
        private readonly bool[] hasLast = new bool[4];

        public float CurrentSpeed { get; private set; }
        public float CurrentTurnRate { get; private set; }
        public float StopSettle01 => Mathf.Clamp01(stopPulse);

        public void Initialize(Animator targetAnimator, Transform characterRoot, Transform upperBodyFallback)
        {
            Transform root = characterRoot != null ? characterRoot : transform;
            if (targetAnimator != null && targetAnimator.avatar != null && targetAnimator.avatar.isValid && targetAnimator.avatar.isHuman)
            {
                spineRoot = spineRoot != null ? spineRoot : targetAnimator.GetBoneTransform(HumanBodyBones.Spine);
                neckRoot = neckRoot != null ? neckRoot : targetAnimator.GetBoneTransform(HumanBodyBones.Neck);
                leftShoulder = leftShoulder != null ? leftShoulder : targetAnimator.GetBoneTransform(HumanBodyBones.LeftShoulder);
                rightShoulder = rightShoulder != null ? rightShoulder : targetAnimator.GetBoneTransform(HumanBodyBones.RightShoulder);
            }
            Transform[] hierarchy = root.GetComponentsInChildren<Transform>(true);
            spineRoot = spineRoot != null ? spineRoot : FindNamed(hierarchy, "Rig_Spine", "Spine", "Rig_MidSpine");
            neckRoot = neckRoot != null ? neckRoot : FindNamed(hierarchy, "Rig_Neck", "Neck");
            leftShoulder = leftShoulder != null ? leftShoulder : FindNamed(hierarchy, "Rig_Shoulder_L", "Shoulder_L", "LeftShoulder");
            rightShoulder = rightShoulder != null ? rightShoulder : FindNamed(hierarchy, "Rig_Shoulder_R", "Shoulder_R", "RightShoulder");
            if (spineRoot == null) spineRoot = upperBodyFallback;

            bones[0] = spineRoot;
            bones[1] = neckRoot;
            bones[2] = leftShoulder;
            bones[3] = rightShoulder;
            for (int i = 0; i < bones.Length; i++)
            {
                currentOffset[i] = Quaternion.identity;
                lastFinal[i] = Quaternion.identity;
                lastOffset[i] = Quaternion.identity;
                hasLast[i] = false;
            }
            previousPosition = root.position;
            previousForward = root.forward;
            smoothedVelocity = Vector3.zero;
            initialized = true;
        }

        public void SetMovementState(Vector3 worldVelocity, bool isGrounded, bool isSprinting,
            bool isCrouching, bool isSwimming)
        {
            requestedVelocity = worldVelocity;
            grounded = isGrounded;
            sprinting = isSprinting;
            crouching = isCrouching;
            swimming = isSwimming;
            externalMovement = true;
        }

        public void UseRootMotionSampling() { externalMovement = false; }
        public void SetTurnInput(float signedTurn01) { externalTurnInput = Mathf.Clamp(signedTurn01, -1f, 1f); }
        public void SetAiming(bool value) { aiming = value; }
        public void SetInteracting(bool value) { interacting = value; }

        public void ReportStopImpulse(float strength01)
        {
            stopPulse = Mathf.Max(stopPulse, Mathf.Clamp01(strength01));
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 rootPosition = transform.position;
            Vector3 rootVelocity = (rootPosition - previousPosition) / dt;
            previousPosition = rootPosition;
            Vector3 targetVelocity = externalMovement ? requestedVelocity : rootVelocity;
            Vector3 previousSmoothed = smoothedVelocity;
            float velocityBlend = 1f - Mathf.Exp(-response * dt);
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, targetVelocity, velocityBlend);
            Vector3 acceleration = Vector3.ClampMagnitude((smoothedVelocity - previousSmoothed) / dt, 18f);
            Vector3 localAcceleration = transform.InverseTransformDirection(acceleration);
            CurrentSpeed = new Vector3(smoothedVelocity.x, 0f, smoothedVelocity.z).magnitude;

            float yawDelta = Vector3.SignedAngle(previousForward, transform.forward, Vector3.up);
            previousForward = transform.forward;
            CurrentTurnRate = Mathf.Clamp(yawDelta / dt, -180f, 180f);
            float turn = Mathf.Clamp(CurrentTurnRate / 180f + externalTurnInput, -1f, 1f);

            float movementScale = crouching ? 0.55f : (sprinting ? 1.12f : 1f);
            if (swimming) movementScale *= swimmingMotionScale;
            if (aiming) movementScale *= 0.62f;
            if (interacting) movementScale *= 0.35f;

            float forwardAccel = localAcceleration.z;
            if (grounded && previousSpeed > 1.1f && CurrentSpeed < previousSpeed - 0.45f && stopPulse < 0.12f)
                ReportStopImpulse(Mathf.Clamp01((previousSpeed - CurrentSpeed) / 4.5f));
            previousSpeed = CurrentSpeed;

            float pulseAcceleration = 26f;
            float pulseDamping = 8f;
            stopPulseVelocity += -stopPulse * pulseAcceleration * dt - stopPulseVelocity * pulseDamping * dt;
            stopPulse = Mathf.Clamp01(stopPulse + stopPulseVelocity * dt);

            float strideRate = Mathf.Lerp(1f, gaitFrequency, Mathf.Clamp01(CurrentSpeed / 4.5f));
            if (sprinting) strideRate *= 1.28f;
            if (crouching) strideRate *= 0.68f;
            if (!grounded || swimming) strideRate *= 0.45f;
            gaitPhase += dt * strideRate * Mathf.PI * 2f;

            float gaitWeight = Mathf.Clamp01(CurrentSpeed / (sprinting ? 5.2f : 3.8f)) * movementScale;
            float sideAccel = Mathf.Clamp(localAcceleration.x / 12f, -1f, 1f);
            float pitch = Mathf.Clamp(-forwardAccel * accelerationLean * 0.075f, -maximumLean, maximumLean);
            pitch += Mathf.Clamp(-forwardAccel, 0f, 16f) * brakingLean * 0.035f;
            pitch -= stopPulse * stopSettle;
            float roll = Mathf.Clamp(-sideAccel * accelerationLean * 0.55f + turn * turnLean,
                -maximumLean, maximumLean);
            float spineYaw = Mathf.Clamp(turn * turnLean * 0.55f, -maximumLean, maximumLean);
            float shoulderPhase = Mathf.Sin(gaitPhase) * shoulderSwing * gaitWeight;
            float stabilizer = headStabilization * (1f - Mathf.Clamp01(CurrentSpeed / 7f));

            ApplyOffset(0, Quaternion.Euler(pitch, spineYaw, roll), dt);
            ApplyOffset(1, Quaternion.Euler(-pitch * 0.42f, -spineYaw * 0.52f, -roll * stabilizer * 0.22f), dt);
            ApplyOffset(2, Quaternion.Euler(0f, 0f, -shoulderPhase - turn * 0.8f), dt);
            ApplyOffset(3, Quaternion.Euler(0f, 0f, shoulderPhase + turn * 0.8f), dt);
        }

        private void ApplyOffset(int index, Quaternion target, float dt)
        {
            Transform bone = bones[index];
            if (bone == null) return;
            float blend = 1f - Mathf.Exp(-response * dt);
            currentOffset[index] = Quaternion.Slerp(currentOffset[index], target, blend);
            Quaternion current = bone.localRotation;
            Quaternion baseline = current;
            if (hasLast[index] && Quaternion.Angle(current, lastFinal[index]) < 0.9f)
                baseline = current * Quaternion.Inverse(lastOffset[index]);
            Quaternion finalRotation = baseline * currentOffset[index];
            bone.localRotation = finalRotation;
            lastFinal[index] = finalRotation;
            lastOffset[index] = currentOffset[index];
            hasLast[index] = true;
        }

        private static Transform FindNamed(Transform[] hierarchy, params string[] names)
        {
            if (hierarchy == null) return null;
            for (int n = 0; n < names.Length; n++)
                for (int i = 0; i < hierarchy.Length; i++)
                    if (hierarchy[i] != null && hierarchy[i].name == names[n]) return hierarchy[i];
            return null;
        }

        private void OnDisable()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && hasLast[i])
                    bones[i].localRotation = bones[i].localRotation * Quaternion.Inverse(lastOffset[i]);
                currentOffset[i] = Quaternion.identity;
                lastOffset[i] = Quaternion.identity;
                hasLast[i] = false;
            }
        }
    }
}
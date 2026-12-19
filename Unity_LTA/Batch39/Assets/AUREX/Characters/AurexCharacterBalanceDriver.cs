using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Procedural weight shift for acceleration, braking, turns, slopes, carried load and landing.
    /// Offsets are layered over the existing Animator/presence pose and are removed reversibly.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(870)]
    public sealed class AurexCharacterBalanceDriver : MonoBehaviour
    {
        [Header("Rig anchors")]
        [SerializeField] private Transform upperBodyRoot;
        [SerializeField] private Transform hipsRoot;
        [Header("Balance tuning")]
        [SerializeField, Range(0.1f, 16f)] private float response = 7.5f;
        [SerializeField, Range(0f, 14f)] private float accelerationLean = 5.5f;
        [SerializeField, Range(0f, 12f)] private float turningLean = 3.5f;
        [SerializeField, Range(0f, 12f)] private float slopeLean = 4f;
        [SerializeField, Range(0f, 10f)] private float carryingLoadLean = 2.2f;
        [SerializeField, Range(0f, 14f)] private float maximumBodyLean = 9f;
        [SerializeField, Range(0.1f, 12f)] private float impactRecoverySpeed = 4.5f;

        private Vector3 requestedVelocity;
        private Vector3 smoothedVelocity;
        private Vector3 previousPosition;
        private Vector3 previousForward;
        private Vector3 groundNormal = Vector3.up;
        private bool hasExternalVelocity;
        private bool grounded;
        private bool sprinting;
        private bool crouching;
        private float carryingLoad01;
        private float leftLegInjury01;
        private float rightLegInjury01;
        private float impactPulse;
        private Quaternion upperLastFinal;
        private Quaternion upperLastOffset = Quaternion.identity;
        private Quaternion hipsLastFinal;
        private Quaternion hipsLastOffset = Quaternion.identity;
        private bool upperHasLast;
        private bool hipsHasLast;

        public float CarryingLoad01 => carryingLoad01;
        public float ImpactPulse01 => impactPulse;

        public void Initialize(Transform upperBody, Transform characterRoot = null)
        {
            upperBodyRoot = upperBodyRoot != null ? upperBodyRoot : upperBody;
            Transform root = characterRoot != null ? characterRoot : transform;
            if (hipsRoot == null)
                hipsRoot = FindNamed(root, "Rig_Hips", "Rig_Pelvis", "Hips", "Pelvis");
            previousPosition = transform.position;
            previousForward = transform.forward;
            smoothedVelocity = Vector3.zero;
            groundNormal = Vector3.up;
            upperHasLast = false;
            hipsHasLast = false;
        }

        public void SetMovementState(Vector3 worldVelocity, bool isGrounded, bool isSprinting, bool isCrouching)
        {
            requestedVelocity = worldVelocity;
            hasExternalVelocity = true;
            grounded = isGrounded;
            sprinting = isSprinting;
            crouching = isCrouching;
        }

        public void UseRootMotionSampling()
        {
            hasExternalVelocity = false;
        }

        public void SetGroundNormal(Vector3 normal)
        {
            if (normal.sqrMagnitude > 0.0001f) groundNormal = normal.normalized;
        }

        public void SetCarryingLoad01(float value)
        {
            carryingLoad01 = Mathf.Clamp01(value);
        }

        public void SetLegInjury01(float leftSeverity, float rightSeverity)
        {
            leftLegInjury01 = Mathf.Clamp01(leftSeverity);
            rightLegInjury01 = Mathf.Clamp01(rightSeverity);
        }

        public void TriggerLandingImpact(float verticalImpactSpeed)
        {
            float impact = Mathf.Abs(verticalImpactSpeed);
            impactPulse = Mathf.Max(impactPulse, Mathf.Clamp01(impact / 7.5f));
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 rootVelocity = (transform.position - previousPosition) / dt;
            previousPosition = transform.position;
            Vector3 targetVelocity = hasExternalVelocity ? requestedVelocity : rootVelocity;
            float velocityBlend = 1f - Mathf.Exp(-response * dt);
            Vector3 previousSmoothed = smoothedVelocity;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, targetVelocity, velocityBlend);

            Vector3 acceleration = (smoothedVelocity - previousSmoothed) / dt;
            acceleration = Vector3.ClampMagnitude(acceleration, 18f);
            Vector3 localAcceleration = transform.InverseTransformDirection(acceleration);
            float yawDelta = Vector3.SignedAngle(previousForward, transform.forward, Vector3.up);
            previousForward = transform.forward;
            float turnRate = Mathf.Clamp(yawDelta / dt, -150f, 150f);

            Vector3 localNormal = transform.InverseTransformDirection(groundNormal);
            float inclinePitch = Mathf.Atan2(-localNormal.z, Mathf.Max(0.1f, localNormal.y)) * Mathf.Rad2Deg;
            float inclineRoll = Mathf.Atan2(localNormal.x, Mathf.Max(0.1f, localNormal.y)) * Mathf.Rad2Deg;

            float movementScale = crouching ? 0.55f : (sprinting ? 1.12f : 1f);
            float pitch = localAcceleration.z * accelerationLean * 0.12f * movementScale;
            pitch += carryingLoad01 * carryingLoadLean;
            pitch += (leftLegInjury01 + rightLegInjury01) * 0.28f;
            pitch += grounded ? Mathf.Clamp(inclinePitch, -slopeLean, slopeLean) * 0.35f : 0f;
            pitch -= impactPulse * 5.5f;

            float roll = -localAcceleration.x * accelerationLean * 0.12f * movementScale;
            roll += Mathf.Clamp(turnRate / 150f, -1f, 1f) * turningLean;
            roll += (rightLegInjury01 - leftLegInjury01) * 2.4f;
            roll += grounded ? Mathf.Clamp(inclineRoll, -slopeLean, slopeLean) * 0.35f : 0f;
            pitch = Mathf.Clamp(pitch, -maximumBodyLean, maximumBodyLean);
            roll = Mathf.Clamp(roll, -maximumBodyLean, maximumBodyLean);

            impactPulse = Mathf.MoveTowards(impactPulse, 0f, impactRecoverySpeed * dt);
            float blend = 1f - Mathf.Exp(-response * dt);
            Quaternion upperOffset = Quaternion.Euler(pitch, 0f, roll);
            Quaternion hipsOffset = Quaternion.Euler(-pitch * 0.28f, 0f, -roll * 0.32f);
            if (upperBodyRoot != null)
                ApplyLayeredOffset(upperBodyRoot, upperOffset, blend,
                    ref upperLastFinal, ref upperLastOffset, ref upperHasLast);
            if (hipsRoot != null)
                ApplyLayeredOffset(hipsRoot, hipsOffset, blend,
                    ref hipsLastFinal, ref hipsLastOffset, ref hipsHasLast);
        }

        private static void ApplyLayeredOffset(Transform target, Quaternion offset, float blend,
            ref Quaternion lastFinal, ref Quaternion lastOffset, ref bool hasLast)
        {
            Quaternion current = target.localRotation;
            Quaternion baseline = current;
            if (hasLast && Quaternion.Angle(current, lastFinal) < 0.75f)
                baseline = current * Quaternion.Inverse(lastOffset);
            Quaternion finalRotation = baseline * offset;
            target.localRotation = Quaternion.Slerp(current, finalRotation, blend);
            lastFinal = target.localRotation;
            lastOffset = offset;
            hasLast = true;
        }

        private static Transform FindNamed(Transform root, params string[] names)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int n = 0; n < names.Length; n++)
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i].name == names[n]) return all[i];
            return null;
        }

        private void OnDisable()
        {
            if (upperBodyRoot != null && upperHasLast)
                upperBodyRoot.localRotation = upperBodyRoot.localRotation * Quaternion.Inverse(upperLastOffset);
            if (hipsRoot != null && hipsHasLast)
                hipsRoot.localRotation = hipsRoot.localRotation * Quaternion.Inverse(hipsLastOffset);
            upperHasLast = false;
            hipsHasLast = false;
            impactPulse = 0f;
        }
    }
}
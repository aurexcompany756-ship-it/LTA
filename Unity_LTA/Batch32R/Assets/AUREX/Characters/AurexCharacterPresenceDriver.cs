using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterGesture
    {
        None,
        Greeting,
        Nod,
        Deny,
        Point,
        UsePhone,
        Shrug,
        Celebrate,
        Apology
    }

    /// <summary>
    /// Adds a light, procedural presence layer to the Batch 31 character rig:
    /// target-facing head motion, short social gestures and movement-aware upper-body posture.
    /// It does not replace the locomotion presenter or an imported animation controller.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(800)]
    public sealed class AurexCharacterPresenceDriver : MonoBehaviour
    {
        private Transform head;
        private Transform upperBody;
        private Transform[] forearms = new Transform[0];
        private Transform[] upperArms = new Transform[0];
        private Transform lookTarget;
        private Vector3 lookPoint;
        private bool hasLookPoint;
        private Vector3 previousRootPosition;
        private Vector3 smoothedVelocity;
        private Vector3 previousForward;
        private float tension01;
        private bool reachBusy;
        private AurexCharacterGesture activeGesture;
        private float gestureStartedAt;
        private float gestureDuration;
        private int gestureArm = 1;
        private Quaternion headLastFinal;
        private Quaternion headLastOffset = Quaternion.identity;
        private Quaternion bodyLastFinal;
        private Quaternion bodyLastOffset = Quaternion.identity;
        private bool headHasLast;
        private bool bodyHasLast;
        private Quaternion[] armLastFinal = new Quaternion[0];
        private Quaternion[] armLastOffset = new Quaternion[0];
        private Quaternion[] forearmLastFinal = new Quaternion[0];
        private Quaternion[] forearmLastOffset = new Quaternion[0];
        private bool[] armHasLast = new bool[0];
        private bool[] forearmHasLast = new bool[0];

        public bool IsGesturePlaying => activeGesture != AurexCharacterGesture.None
            && Time.time - gestureStartedAt < gestureDuration;

        public void Initialize(Transform headPivot, Transform upperBodyRoot, Transform[] lowerArmRoots)
        {
            head = headPivot;
            upperBody = upperBodyRoot;
            forearms = lowerArmRoots ?? new Transform[0];
            upperArms = new Transform[forearms.Length];
            armLastFinal = new Quaternion[forearms.Length];
            armLastOffset = new Quaternion[forearms.Length];
            forearmLastFinal = new Quaternion[forearms.Length];
            forearmLastOffset = new Quaternion[forearms.Length];
            armHasLast = new bool[forearms.Length];
            forearmHasLast = new bool[forearms.Length];
            for (int i = 0; i < forearms.Length; i++)
                upperArms[i] = forearms[i] != null ? forearms[i].parent : null;
            previousRootPosition = transform.position;
            previousForward = transform.forward;
            smoothedVelocity = Vector3.zero;
            headHasLast = false;
            bodyHasLast = false;
        }

        public void SetLookTarget(Transform target)
        {
            lookTarget = target;
            hasLookPoint = false;
        }

        public void SetLookPoint(Vector3 worldPoint)
        {
            lookTarget = null;
            lookPoint = worldPoint;
            hasLookPoint = true;
        }

        public void ClearLookTarget()
        {
            lookTarget = null;
            hasLookPoint = false;
        }

        public void SetTension01(float value)
        {
            tension01 = Mathf.Clamp01(value);
        }

        public void SetReachBusy(bool value)
        {
            reachBusy = value;
        }

        public void PlayGesture(AurexCharacterGesture gesture, int preferredArm = 1, float durationSeconds = -1f)
        {
            if (gesture == AurexCharacterGesture.None)
            {
                CancelGesture();
                return;
            }

            activeGesture = gesture;
            gestureStartedAt = Time.time;
            gestureArm = preferredArm;
            gestureDuration = durationSeconds > 0f ? durationSeconds : DefaultDuration(gesture);
        }

        public void CancelGesture()
        {
            activeGesture = AurexCharacterGesture.None;
            gestureDuration = 0f;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            UpdateMotionEstimate(dt);

            float gestureT = 0f;
            float gestureEnvelope = 0f;
            if (activeGesture != AurexCharacterGesture.None)
            {
                gestureT = Mathf.Clamp01((Time.time - gestureStartedAt) / Mathf.Max(0.01f, gestureDuration));
                gestureEnvelope = Mathf.Sin(gestureT * Mathf.PI);
                if (gestureT >= 1f) CancelGesture();
            }

            if (head != null)
            {
                Quaternion look = BuildLookOffset();
                Quaternion gestureHead = BuildHeadGestureOffset(gestureT, gestureEnvelope);
                float idleYaw = Mathf.Sin(Time.time * 0.63f) * 0.45f;
                float idlePitch = Mathf.Sin(Time.time * 0.91f) * 0.25f;
                Quaternion micro = Quaternion.Euler(idlePitch, idleYaw, 0f);
                ApplyLocalOffset(head, look * gestureHead * micro,
                    ref headLastFinal, ref headLastOffset, ref headHasLast);
            }

            if (upperBody != null)
            {
                float forwardSpeed = Vector3.Dot(smoothedVelocity, transform.forward);
                float sideSpeed = Vector3.Dot(smoothedVelocity, transform.right);
                float pitch = Mathf.Clamp(-forwardSpeed * 1.25f, -4.5f, 5.5f);
                float roll = Mathf.Clamp(-sideSpeed * 1.45f, -4f, 4f);
                float breathing = Mathf.Sin(Time.time * Mathf.Lerp(1.8f, 2.7f, tension01))
                    * Mathf.Lerp(0.45f, 1.05f, tension01);
                Quaternion bodyMotion = Quaternion.Euler(pitch + breathing, 0f, roll);
                Quaternion bodyGesture = BuildBodyGestureOffset(gestureT, gestureEnvelope);
                ApplyLocalOffset(upperBody, bodyMotion * bodyGesture,
                    ref bodyLastFinal, ref bodyLastOffset, ref bodyHasLast);
            }

            for (int i = 0; i < upperArms.Length; i++)
            {
                if (upperArms[i] == null) continue;
                Quaternion upperOffset = BuildArmGestureOffset(i, gestureT, gestureEnvelope);
                if (reachBusy && i == gestureArm) upperOffset = Quaternion.identity;
                ApplyLocalOffset(upperArms[i], upperOffset,
                    ref armLastFinal[i], ref armLastOffset[i], ref armHasLast[i]);
            }

            for (int i = 0; i < forearms.Length; i++)
            {
                if (forearms[i] == null) continue;
                Quaternion lowerOffset = BuildForearmGestureOffset(i, gestureT, gestureEnvelope);
                if (reachBusy && i == gestureArm) lowerOffset = Quaternion.identity;
                ApplyLocalOffset(forearms[i], lowerOffset,
                    ref forearmLastFinal[i], ref forearmLastOffset[i], ref forearmHasLast[i]);
            }
        }

        private void UpdateMotionEstimate(float dt)
        {
            Vector3 position = transform.position;
            Vector3 velocity = (position - previousRootPosition) / dt;
            velocity.y = 0f;
            float blend = 1f - Mathf.Exp(-10f * dt);
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, blend);
            previousRootPosition = position;
            previousForward = transform.forward;
        }

        private Quaternion BuildLookOffset()
        {
            Vector3 targetPosition;
            if (lookTarget != null) targetPosition = lookTarget.position;
            else if (hasLookPoint) targetPosition = lookPoint;
            else return Quaternion.identity;

            Vector3 direction = targetPosition - head.position;
            if (direction.sqrMagnitude < 0.0001f) return Quaternion.identity;
            Transform basis = head.parent != null ? head.parent : transform;
            Vector3 localDirection = basis.InverseTransformDirection(direction.normalized);
            float yaw = Mathf.Atan2(localDirection.x, Mathf.Max(0.0001f, localDirection.z)) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(localDirection.y,
                Mathf.Sqrt(localDirection.x * localDirection.x + localDirection.z * localDirection.z)) * Mathf.Rad2Deg;
            return Quaternion.Euler(Mathf.Clamp(pitch, -18f, 16f), Mathf.Clamp(yaw, -32f, 32f), 0f);
        }

        private Quaternion BuildHeadGestureOffset(float t, float envelope)
        {
            switch (activeGesture)
            {
                case AurexCharacterGesture.Nod:
                    return Quaternion.Euler(-11f * envelope, 0f, 0f);
                case AurexCharacterGesture.Deny:
                    return Quaternion.Euler(0f, Mathf.Sin(t * Mathf.PI * 2f) * 13f * envelope, 0f);
                case AurexCharacterGesture.Shrug:
                    return Quaternion.Euler(-2f * envelope, 0f, 5f * envelope);
                case AurexCharacterGesture.Apology:
                    return Quaternion.Euler(13f * envelope, 0f, 0f);
                default:
                    return Quaternion.identity;
            }
        }

        private Quaternion BuildBodyGestureOffset(float t, float envelope)
        {
            if (activeGesture == AurexCharacterGesture.Apology)
                return Quaternion.Euler(4.5f * envelope, 0f, 0f);
            if (activeGesture == AurexCharacterGesture.Celebrate)
                return Quaternion.Euler(-2.5f * envelope, 0f, 0f);
            return Quaternion.identity;
        }

        private Quaternion BuildArmGestureOffset(int armIndex, float t, float envelope)
        {
            bool both = activeGesture == AurexCharacterGesture.Shrug
                || activeGesture == AurexCharacterGesture.Celebrate;
            if (!both && armIndex != gestureArm) return Quaternion.identity;
            float side = armIndex == 0 ? -1f : 1f;
            switch (activeGesture)
            {
                case AurexCharacterGesture.Greeting:
                    return Quaternion.Euler(-13f * envelope, 0f, -side * 48f * envelope);
                case AurexCharacterGesture.Point:
                    return Quaternion.Euler(-27f * envelope, side * 5f * envelope, -side * 33f * envelope);
                case AurexCharacterGesture.UsePhone:
                    return Quaternion.Euler(-32f * envelope, side * 13f * envelope, -side * 24f * envelope);
                case AurexCharacterGesture.Shrug:
                    return Quaternion.Euler(-8f * envelope, 0f, -side * 34f * envelope);
                case AurexCharacterGesture.Celebrate:
                    return Quaternion.Euler(-8f * envelope, 0f, -side * 72f * envelope);
                case AurexCharacterGesture.Apology:
                    return Quaternion.Euler(-5f * envelope, 0f, -side * 12f * envelope);
                default:
                    return Quaternion.identity;
            }
        }

        private Quaternion BuildForearmGestureOffset(int armIndex, float t, float envelope)
        {
            bool both = activeGesture == AurexCharacterGesture.Shrug
                || activeGesture == AurexCharacterGesture.Celebrate;
            if (!both && armIndex != gestureArm) return Quaternion.identity;
            float side = armIndex == 0 ? -1f : 1f;
            switch (activeGesture)
            {
                case AurexCharacterGesture.Greeting:
                    return Quaternion.Euler(-22f * envelope,
                        Mathf.Sin(t * Mathf.PI * 5f) * 17f * envelope, side * 8f * envelope);
                case AurexCharacterGesture.Point:
                    return Quaternion.Euler(-18f * envelope, 0f, side * 5f * envelope);
                case AurexCharacterGesture.UsePhone:
                    return Quaternion.Euler(-58f * envelope, side * 8f * envelope, 0f);
                case AurexCharacterGesture.Shrug:
                    return Quaternion.Euler(-18f * envelope, 0f, side * 9f * envelope);
                case AurexCharacterGesture.Celebrate:
                    return Quaternion.Euler(-20f * envelope, 0f, -side * 9f * envelope);
                default:
                    return Quaternion.identity;
            }
        }

        private static void ApplyLocalOffset(Transform target, Quaternion offset,
            ref Quaternion lastFinal, ref Quaternion lastOffset, ref bool hasLast)
        {
            Quaternion current = target.localRotation;
            Quaternion baseline = current;
            if (hasLast && Quaternion.Angle(current, lastFinal) < 0.6f)
                baseline = current * Quaternion.Inverse(lastOffset);
            Quaternion finalRotation = baseline * offset;
            target.localRotation = finalRotation;
            lastFinal = finalRotation;
            lastOffset = offset;
            hasLast = true;
        }

        private static float DefaultDuration(AurexCharacterGesture gesture)
        {
            switch (gesture)
            {
                case AurexCharacterGesture.Greeting: return 1.05f;
                case AurexCharacterGesture.Nod: return 0.58f;
                case AurexCharacterGesture.Deny: return 0.72f;
                case AurexCharacterGesture.Point: return 0.82f;
                case AurexCharacterGesture.UsePhone: return 1.15f;
                case AurexCharacterGesture.Shrug: return 0.86f;
                case AurexCharacterGesture.Celebrate: return 1.35f;
                case AurexCharacterGesture.Apology: return 1.0f;
                default: return 0.5f;
            }
        }
    }
}
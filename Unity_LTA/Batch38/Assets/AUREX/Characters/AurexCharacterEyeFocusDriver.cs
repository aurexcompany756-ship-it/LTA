using System;
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Smooth eye focus for the Batch 31 detail rig. It drives the generated pupil transforms
    /// and forwards the same target to the existing head-presence driver when available.
    /// Missing eye transforms are safe and can be assigned manually in the Inspector.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(845)]
    public sealed class AurexCharacterEyeFocusDriver : MonoBehaviour
    {
        [Header("Optional rig overrides")]
        [SerializeField] private Transform headRoot;
        [SerializeField] private Transform leftPupil;
        [SerializeField] private Transform rightPupil;
        [SerializeField, Range(0.001f, 0.03f)] private float maximumPupilOffset = 0.012f;
        [SerializeField, Range(1f, 40f)] private float eyeResponse = 18f;
        [SerializeField, Range(0f, 1f)] private float focusWeight = 1f;
        [SerializeField] private bool enableMicroSaccades = true;
        [SerializeField, Range(0.5f, 5f)] private float saccadeIntervalMin = 1.4f;
        [SerializeField, Range(0.5f, 6f)] private float saccadeIntervalMax = 3.2f;
        [SerializeField, Range(0f, 0.5f)] private float saccadeStrength = 0.12f;

        private AurexCharacterPresenceDriver presence;
        private Transform lookTarget;
        private Vector3 lookPoint;
        private bool hasLookPoint;
        private bool hasLookTarget;
        private Vector3 leftPupilRest;
        private Vector3 rightPupilRest;
        private Quaternion leftEyeRest;
        private Quaternion rightEyeRest;
        private Transform leftEye;
        private Transform rightEye;
        private Vector3 saccadeOffset;
        private Vector3 currentSaccade;
        private float nextSaccadeAt;
        private bool initialized;

        public bool HasEyeRig => leftPupil != null || rightPupil != null;
        public float FocusWeight => focusWeight;

        public void Initialize(Transform head, AurexCharacterPresenceDriver presenceDriver = null)
        {
            headRoot = headRoot != null ? headRoot : head;
            presence = presenceDriver;
            if (headRoot == null) headRoot = transform;

            Transform[] hierarchy = headRoot.GetComponentsInChildren<Transform>(true);
            if (leftPupil == null) leftPupil = FindNamed(hierarchy, "Rig_Pupil_L");
            if (rightPupil == null) rightPupil = FindNamed(hierarchy, "Rig_Pupil_R");
            if (leftEye == null) leftEye = FindNamed(hierarchy, "Rig_Eye_L", "Eye_L", "LeftEye");
            if (rightEye == null) rightEye = FindNamed(hierarchy, "Rig_Eye_R", "Eye_R", "RightEye");

            if (leftPupil != null) leftPupilRest = leftPupil.localPosition;
            if (rightPupil != null) rightPupilRest = rightPupil.localPosition;
            if (leftEye != null) leftEyeRest = leftEye.localRotation;
            if (rightEye != null) rightEyeRest = rightEye.localRotation;
            initialized = true;
            ScheduleSaccade();
        }

        public void SetLookTarget(Transform target)
        {
            lookTarget = target;
            hasLookTarget = target != null;
            hasLookPoint = false;
            if (presence != null) presence.SetLookTarget(target);
        }

        public void SetLookPoint(Vector3 worldPoint)
        {
            lookTarget = null;
            lookPoint = worldPoint;
            hasLookTarget = false;
            hasLookPoint = true;
            if (presence != null) presence.SetLookPoint(worldPoint);
        }

        public void ClearLookTarget()
        {
            lookTarget = null;
            hasLookTarget = false;
            hasLookPoint = false;
            if (presence != null) presence.ClearLookTarget();
        }

        public void SetFocusWeight(float value)
        {
            focusWeight = Mathf.Clamp01(value);
        }

        public void SetMicroSaccadesEnabled(bool enabled)
        {
            enableMicroSaccades = enabled;
            if (!enabled)
            {
                saccadeOffset = Vector3.zero;
                currentSaccade = Vector3.zero;
            }
            else ScheduleSaccade();
        }

        private void LateUpdate()
        {
            if (!initialized || headRoot == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            UpdateSaccades();

            Vector3 direction;
            if (hasLookTarget && lookTarget != null)
                direction = lookTarget.position - headRoot.position;
            else if (hasLookPoint)
                direction = lookPoint - headRoot.position;
            else
                direction = headRoot.forward * 5f;

            if (direction.sqrMagnitude < 0.0001f) direction = headRoot.forward;
            Vector3 localDirection = headRoot.InverseTransformDirection(direction.normalized);
            float horizontal = Mathf.Sqrt(localDirection.x * localDirection.x + localDirection.z * localDirection.z);
            float yaw = Mathf.Atan2(localDirection.x, Mathf.Max(0.0001f, localDirection.z));
            float pitch = Mathf.Atan2(localDirection.y, Mathf.Max(0.0001f, horizontal));
            float eyeYaw = Mathf.Clamp(yaw, -0.46f, 0.46f);
            float eyePitch = Mathf.Clamp(pitch, -0.32f, 0.32f);
            Vector3 gaze = new Vector3(eyeYaw / 0.46f, eyePitch / 0.32f, 0f) * focusWeight;
            gaze += currentSaccade * focusWeight;
            gaze = Vector3.ClampMagnitude(gaze, 1f);

            Vector3 offset = new Vector3(gaze.x, gaze.y, 0f) * maximumPupilOffset;
            float blend = 1f - Mathf.Exp(-Mathf.Max(1f, eyeResponse) * dt);
            if (leftPupil != null)
                leftPupil.localPosition = Vector3.Lerp(leftPupil.localPosition, leftPupilRest + offset, blend);
            if (rightPupil != null)
                rightPupil.localPosition = Vector3.Lerp(rightPupil.localPosition, rightPupilRest + offset, blend);

            Quaternion eyeOffset = Quaternion.Euler(-eyePitch * Mathf.Rad2Deg * 0.45f,
                eyeYaw * Mathf.Rad2Deg * 0.55f, 0f);
            if (leftEye != null)
                leftEye.localRotation = Quaternion.Slerp(leftEye.localRotation, leftEyeRest * eyeOffset, blend);
            if (rightEye != null)
                rightEye.localRotation = Quaternion.Slerp(rightEye.localRotation, rightEyeRest * eyeOffset, blend);
        }

        private void UpdateSaccades()
        {
            if (!enableMicroSaccades)
            {
                currentSaccade = Vector3.zero;
                return;
            }
            if (Time.time >= nextSaccadeAt)
            {
                saccadeOffset = new Vector3(UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-0.65f, 0.65f), 0f) * saccadeStrength;
                ScheduleSaccade();
            }
            float blend = 1f - Mathf.Exp(-22f * Mathf.Clamp(Time.deltaTime, 0f, 0.05f));
            currentSaccade = Vector3.Lerp(currentSaccade, saccadeOffset, blend);
        }

        private void ScheduleSaccade()
        {
            float minimum = Mathf.Max(0.5f, saccadeIntervalMin);
            float maximum = Mathf.Max(minimum + 0.1f, saccadeIntervalMax);
            nextSaccadeAt = Time.time + UnityEngine.Random.Range(minimum, maximum);
        }

        private static Transform FindNamed(Transform[] hierarchy, params string[] names)
        {
            if (hierarchy == null) return null;
            for (int n = 0; n < names.Length; n++)
                for (int i = 0; i < hierarchy.Length; i++)
                    if (hierarchy[i] != null && string.Equals(hierarchy[i].name, names[n], StringComparison.OrdinalIgnoreCase))
                        return hierarchy[i];
            return null;
        }

        private void OnDisable()
        {
            if (leftPupil != null) leftPupil.localPosition = leftPupilRest;
            if (rightPupil != null) rightPupil.localPosition = rightPupilRest;
            if (leftEye != null) leftEye.localRotation = leftEyeRest;
            if (rightEye != null) rightEye.localRotation = rightEyeRest;
        }
    }
}
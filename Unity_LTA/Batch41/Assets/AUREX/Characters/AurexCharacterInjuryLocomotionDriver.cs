using System;
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Converts saved injury severities into visible protective posture and asymmetric gait offsets.
    /// It layers over the active Animator pose and returns smoothly toward neutral as injuries heal.
    /// This is presentation-only; it does not change health, speed or Player Motor authority.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(890)]
    public sealed class AurexCharacterInjuryLocomotionDriver : MonoBehaviour
    {
        private enum BoneSlot
        {
            Head, Torso, Hips, LeftUpperArm, RightUpperArm, LeftForearm, RightForearm,
            LeftUpperLeg, RightUpperLeg, LeftLowerLeg, RightLowerLeg, Count
        }

        [Header("Rig overrides (optional)")]
        [SerializeField] private Transform headRoot;
        [SerializeField] private Transform torsoRoot;
        [SerializeField] private Transform hipsRoot;
        [SerializeField] private Transform leftUpperArm;
        [SerializeField] private Transform rightUpperArm;
        [SerializeField] private Transform leftForearm;
        [SerializeField] private Transform rightForearm;
        [SerializeField] private Transform leftUpperLeg;
        [SerializeField] private Transform rightUpperLeg;
        [SerializeField] private Transform leftLowerLeg;
        [SerializeField] private Transform rightLowerLeg;

        [Header("Presentation tuning")]
        [SerializeField, Range(0.1f, 24f)] private float blendSpeed = 10f;
        [SerializeField, Range(0f, 18f)] private float armGuardDegrees = 9f;
        [SerializeField, Range(0f, 16f)] private float legLimpDegrees = 7f;
        [SerializeField, Range(0f, 12f)] private float torsoGuardDegrees = 5f;
        [SerializeField, Range(0f, 10f)] private float headGuardDegrees = 3.5f;
        [SerializeField, Range(0f, 8f)] private float hipShiftDegrees = 3.5f;
        [SerializeField, Range(0f, 5f)] private float gaitPulseDegrees = 1.8f;
        [SerializeField, Range(0.1f, 8f)] private float gaitFrequency = 2.6f;
        [SerializeField] private bool applyLegLimp = true;
        [SerializeField] private bool applyArmGuard = true;
        [SerializeField] private bool applyTorsoGuard = true;

        private readonly Transform[] bones = new Transform[(int)BoneSlot.Count];
        private readonly Quaternion[] currentOffsets = new Quaternion[(int)BoneSlot.Count];
        private readonly Quaternion[] computedTargets = new Quaternion[(int)BoneSlot.Count];
        private readonly Quaternion[] lastFinal = new Quaternion[(int)BoneSlot.Count];
        private readonly Quaternion[] lastOffset = new Quaternion[(int)BoneSlot.Count];
        private readonly bool[] hasLast = new bool[(int)BoneSlot.Count];

        private AurexCharacterInjuryMobilityDriver injuries;
        private Vector3 movementVelocity;
        private float gaitPhase;
        private bool initialized;
        private bool presentationEnabled = true;

        public bool HasRigBindings
        {
            get
            {
                for (int i = 0; i < bones.Length; i++) if (bones[i] != null) return true;
                return false;
            }
        }

        public void Initialize(AurexCharacterInjuryMobilityDriver injuryDriver, Transform characterRoot,
            Transform torso, Transform[] armRoots)
        {
            injuries = injuryDriver;
            Transform root = characterRoot != null ? characterRoot : transform;
            if (torsoRoot == null) torsoRoot = torso;

            Transform[] hierarchy = root.GetComponentsInChildren<Transform>(true);
            headRoot = headRoot != null ? headRoot : FindNamed(hierarchy, "Rig_Head", "Head");
            torsoRoot = torsoRoot != null ? torsoRoot : FindNamed(hierarchy, "Rig_UpperBody", "UpperBody", "Rig_Chest");
            hipsRoot = hipsRoot != null ? hipsRoot : FindNamed(hierarchy, "Rig_Hips", "Rig_Pelvis", "Hips", "Pelvis");
            leftUpperArm = leftUpperArm != null ? leftUpperArm : FindNamed(hierarchy, "Rig_UpperArm_0", "LeftArm", "UpperArm_L");
            rightUpperArm = rightUpperArm != null ? rightUpperArm : FindNamed(hierarchy, "Rig_UpperArm_1", "RightArm", "UpperArm_R");
            if (armRoots != null)
            {
                if (leftForearm == null && armRoots.Length > 0) leftForearm = armRoots[0];
                if (rightForearm == null && armRoots.Length > 1) rightForearm = armRoots[1];
            }
            leftLowerLeg = leftLowerLeg != null ? leftLowerLeg : FindNamed(hierarchy, "Rig_LowerLeg_0", "LeftLowerLeg", "LowerLeg_L", "Calf_L");
            rightLowerLeg = rightLowerLeg != null ? rightLowerLeg : FindNamed(hierarchy, "Rig_LowerLeg_1", "RightLowerLeg", "LowerLeg_R", "Calf_R");
            leftUpperLeg = leftUpperLeg != null ? leftUpperLeg : FindNamed(hierarchy, "Rig_UpperLeg_0", "LeftLeg", "UpperLeg_L", "Thigh_L");
            rightUpperLeg = rightUpperLeg != null ? rightUpperLeg : FindNamed(hierarchy, "Rig_UpperLeg_1", "RightLeg", "UpperLeg_R", "Thigh_R");

            bones[(int)BoneSlot.Head] = headRoot;
            bones[(int)BoneSlot.Torso] = torsoRoot;
            bones[(int)BoneSlot.Hips] = hipsRoot;
            bones[(int)BoneSlot.LeftUpperArm] = leftUpperArm;
            bones[(int)BoneSlot.RightUpperArm] = rightUpperArm;
            bones[(int)BoneSlot.LeftForearm] = leftForearm;
            bones[(int)BoneSlot.RightForearm] = rightForearm;
            bones[(int)BoneSlot.LeftUpperLeg] = leftUpperLeg;
            bones[(int)BoneSlot.RightUpperLeg] = rightUpperLeg;
            bones[(int)BoneSlot.LeftLowerLeg] = leftLowerLeg;
            bones[(int)BoneSlot.RightLowerLeg] = rightLowerLeg;

            for (int i = 0; i < bones.Length; i++)
            {
                currentOffsets[i] = Quaternion.identity;
                lastFinal[i] = Quaternion.identity;
                lastOffset[i] = Quaternion.identity;
                hasLast[i] = false;
            }
            initialized = true;
        }

        public void SetMovementVelocity(Vector3 worldVelocity)
        {
            movementVelocity = worldVelocity;
        }

        public void SetPresentationEnabled(bool enabled)
        {
            presentationEnabled = enabled;
        }

        public void SetPresentationTuning(float armGuard, float legLimp, float torsoGuard)
        {
            armGuardDegrees = Mathf.Clamp(armGuard, 0f, 18f);
            legLimpDegrees = Mathf.Clamp(legLimp, 0f, 16f);
            torsoGuardDegrees = Mathf.Clamp(torsoGuard, 0f, 12f);
        }

        private void LateUpdate()
        {
            if (!initialized || injuries == null) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            float speed = new Vector3(movementVelocity.x, 0f, movementVelocity.z).magnitude;
            gaitPhase += dt * Mathf.Lerp(1f, gaitFrequency, Mathf.Clamp01(speed / 4f)) * Mathf.PI * 2f;

            float head = injuries.GetSeverity(AurexCharacterInjuryZone.Head);
            float torso = injuries.GetSeverity(AurexCharacterInjuryZone.Torso);
            float leftArm = injuries.GetSeverity(AurexCharacterInjuryZone.LeftArm);
            float rightArm = injuries.GetSeverity(AurexCharacterInjuryZone.RightArm);
            float leftLeg = injuries.GetSeverity(AurexCharacterInjuryZone.LeftLeg);
            float rightLeg = injuries.GetSeverity(AurexCharacterInjuryZone.RightLeg);

            for (int i = 0; i < computedTargets.Length; i++) computedTargets[i] = Quaternion.identity;

            if (presentationEnabled && applyTorsoGuard)
            {
                computedTargets[(int)BoneSlot.Head] = Quaternion.Euler(head * headGuardDegrees + torso * 0.6f, 0f, head * 0.9f);
                computedTargets[(int)BoneSlot.Torso] = Quaternion.Euler(torso * torsoGuardDegrees + head * 0.55f,
                    0f, (rightArm - leftArm) * 1.8f);
                computedTargets[(int)BoneSlot.Hips] = Quaternion.Euler(0f, 0f, (rightLeg - leftLeg) * hipShiftDegrees);
            }

            if (presentationEnabled && applyArmGuard)
            {
                computedTargets[(int)BoneSlot.LeftUpperArm] = Quaternion.Euler(-leftArm * armGuardDegrees,
                    -leftArm * 2f, leftArm * 1.25f);
                computedTargets[(int)BoneSlot.RightUpperArm] = Quaternion.Euler(-rightArm * armGuardDegrees,
                    rightArm * 2f, -rightArm * 1.25f);
                computedTargets[(int)BoneSlot.LeftForearm] = Quaternion.Euler(-leftArm * armGuardDegrees * 1.4f, 0f, leftArm * 2f);
                computedTargets[(int)BoneSlot.RightForearm] = Quaternion.Euler(-rightArm * armGuardDegrees * 1.4f, 0f, -rightArm * 2f);
            }

            if (presentationEnabled && applyLegLimp)
            {
                float gait = Mathf.Sin(gaitPhase) * gaitPulseDegrees;
                computedTargets[(int)BoneSlot.LeftUpperLeg] = Quaternion.Euler(leftLeg * legLimpDegrees + leftLeg * gait, 0f, 0f);
                computedTargets[(int)BoneSlot.RightUpperLeg] = Quaternion.Euler(rightLeg * legLimpDegrees - rightLeg * gait, 0f, 0f);
                computedTargets[(int)BoneSlot.LeftLowerLeg] = Quaternion.Euler(-leftLeg * legLimpDegrees * 0.72f, 0f, 0f);
                computedTargets[(int)BoneSlot.RightLowerLeg] = Quaternion.Euler(-rightLeg * legLimpDegrees * 0.72f, 0f, 0f);
            }

            float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, blendSpeed) * dt);
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                currentOffsets[i] = Quaternion.Slerp(currentOffsets[i], computedTargets[i], blend);
                ApplyLayeredOffset(i, currentOffsets[i]);
            }
        }

        private void ApplyLayeredOffset(int index, Quaternion offset)
        {
            Transform bone = bones[index];
            if (bone == null) return;
            Quaternion current = bone.localRotation;
            Quaternion baseline = current;
            if (hasLast[index] && Quaternion.Angle(current, lastFinal[index]) < 0.85f)
                baseline = current * Quaternion.Inverse(lastOffset[index]);
            Quaternion finalRotation = baseline * offset;
            bone.localRotation = finalRotation;
            lastFinal[index] = finalRotation;
            lastOffset[index] = offset;
            hasLast[index] = true;
        }

        private void RestoreAllOffsets()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && hasLast[i])
                    bones[i].localRotation = bones[i].localRotation * Quaternion.Inverse(lastOffset[i]);
                currentOffsets[i] = Quaternion.identity;
                computedTargets[i] = Quaternion.identity;
                lastOffset[i] = Quaternion.identity;
                lastFinal[i] = Quaternion.identity;
                hasLast[i] = false;
            }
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
            RestoreAllOffsets();
        }
    }
}
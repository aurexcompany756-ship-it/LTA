using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Adds restrained aiming posture, breathing sway and recoverable weapon recoil.
    /// Weapon spread and gameplay accuracy remain owned by the weapon system via AimStability01.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(894)]
    public sealed class AurexCharacterAimPostureDriver : MonoBehaviour
    {
        [SerializeField] private Transform chestRoot;
        [SerializeField] private Transform weaponPivot;
        [SerializeField] private Transform supportShoulder;
        [SerializeField, Range(0.1f, 24f)] private float response = 12f;
        [SerializeField, Range(0f, 5f)] private float chestAimRaise = 1.2f;
        [SerializeField, Range(0f, 5f)] private float breathingSway = 0.75f;
        [SerializeField, Range(0f, 4f)] private float movementSway = 1.2f;
        [SerializeField, Range(0f, 4f)] private float stressSway = 1.1f;
        [SerializeField, Range(0f, 4f)] private float injurySway = 1.3f;
        [SerializeField, Range(0f, 18f)] private float maximumWeaponRecoil = 9f;
        [SerializeField, Range(1f, 30f)] private float recoilRecovery = 12f;
        [SerializeField, Range(0f, 1f)] private float movingAimPenalty = 0.48f;

        private Vector3 aimInput;
        private Vector3 recoilAngle;
        private Vector3 recoilVelocity;
        private Vector3 movementVelocity;
        private float stamina = 1f;
        private float stress;
        private float breath = 1f;
        private float injuryAimFactor = 1f;
        private float injuryGripFactor = 1f;
        private float aimBlend;
        private Quaternion chestCurrentOffset = Quaternion.identity;
        private Quaternion supportCurrentOffset = Quaternion.identity;
        private Quaternion weaponCurrentOffset = Quaternion.identity;
        private float breathingPhase;
        private bool aiming;
        private bool grounded = true;

        private readonly Transform[] layeredBones = new Transform[2];
        private readonly Quaternion[] lastFinal = new Quaternion[2];
        private readonly Quaternion[] lastOffset = new Quaternion[2];
        private readonly bool[] hasLast = new bool[2];
        private Quaternion weaponLastFinal;
        private Quaternion weaponLastOffset = Quaternion.identity;
        private bool hasWeaponLast;

        public float AimStability01 { get; private set; } = 1f;
        public float GripCapability01 => injuryGripFactor;
        public bool IsAiming => aiming;

        public void Initialize(Animator animator, Transform characterRoot, Transform upperBodyFallback)
        {
            Transform root = characterRoot != null ? characterRoot : transform;
            if (animator != null && animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman)
            {
                chestRoot = chestRoot != null ? chestRoot : animator.GetBoneTransform(HumanBodyBones.Chest);
                supportShoulder = supportShoulder != null ? supportShoulder : animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            }
            Transform[] hierarchy = root.GetComponentsInChildren<Transform>(true);
            chestRoot = chestRoot != null ? chestRoot : FindNamed(hierarchy, "Rig_Chest", "Chest", "Rig_UpperBody", "UpperBody");
            supportShoulder = supportShoulder != null ? supportShoulder : FindNamed(hierarchy, "Rig_Shoulder_L", "Shoulder_L");
            layeredBones[0] = chestRoot != null ? chestRoot : upperBodyFallback;
            layeredBones[1] = supportShoulder;
            for (int i = 0; i < hasLast.Length; i++) hasLast[i] = false;
            weaponLastOffset = Quaternion.identity;
            hasWeaponLast = false;
            AimStability01 = 1f;
        }

        public void SetAiming(bool value) { aiming = value; }
        public void SetWeaponPivot(Transform pivot)
        {
            if (weaponPivot != null && hasWeaponLast)
                weaponPivot.localRotation = weaponPivot.localRotation * Quaternion.Inverse(weaponLastOffset);
            weaponPivot = pivot;
            hasWeaponLast = false;
            weaponLastOffset = Quaternion.identity;
            weaponCurrentOffset = Quaternion.identity;
        }
        public void SetAimInput(Vector2 input) { aimInput = new Vector3(Mathf.Clamp(input.x, -1f, 1f), Mathf.Clamp(input.y, -1f, 1f), 0f); }
        public void SetMovementState(Vector3 velocity, bool isGrounded) { movementVelocity = velocity; grounded = isGrounded; }

        public void SetCondition(float stamina01, float stress01, float breath01)
        {
            stamina = Mathf.Clamp01(stamina01);
            stress = Mathf.Clamp01(stress01);
            breath = Mathf.Clamp01(breath01);
        }

        public void SetInjuryFactors(float aimFactor01, float gripFactor01)
        {
            injuryAimFactor = Mathf.Clamp01(aimFactor01);
            injuryGripFactor = Mathf.Clamp01(gripFactor01);
        }

        public void ApplyShotRecoil(float strength01, Vector3 localKickDirection)
        {
            float strength = Mathf.Clamp01(strength01) * maximumWeaponRecoil;
            Vector3 direction = localKickDirection.sqrMagnitude > 0.0001f
                ? localKickDirection.normalized : Vector3.left;
            recoilVelocity += new Vector3(-Mathf.Abs(direction.y), direction.x, direction.z) * strength * 5f;
            recoilVelocity = Vector3.ClampMagnitude(recoilVelocity, maximumWeaponRecoil * 5f);
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            float planarSpeed = new Vector3(movementVelocity.x, 0f, movementVelocity.z).magnitude;
            float moving = Mathf.Clamp01(planarSpeed / 4.5f);
            float staminaPenalty = 1f - stamina;
            float breathPenalty = 1f - breath;
            float swayScale = Mathf.Clamp01(breathingSway + staminaPenalty * 0.85f
                + stress * stressSway + (1f - injuryAimFactor) * injurySway);
            breathingPhase += dt * Mathf.Lerp(1.05f, 2.7f, staminaPenalty + breathPenalty * 0.5f);
            float breathWave = Mathf.Sin(breathingPhase * Mathf.PI * 2f) * swayScale;
            float movementWave = Mathf.Sin(Time.time * 8.5f) * moving * movementSway;

            float targetStability = injuryAimFactor * (1f - moving * movingAimPenalty)
                * (1f - stress * 0.22f) * (1f - staminaPenalty * 0.14f)
                * (grounded ? 1f : 0.72f);
            if (!aiming) targetStability = Mathf.Lerp(1f, targetStability, 0.25f);
            AimStability01 = Mathf.Lerp(AimStability01, Mathf.Clamp(targetStability, 0.12f, 1f),
                1f - Mathf.Exp(-response * dt));

            float targetAim = aiming ? 1f : 0f;
            aimBlend = Mathf.Lerp(aimBlend, targetAim, 1f - Mathf.Exp(-response * dt));
            Vector3 chestEuler = new Vector3(-chestAimRaise * aimBlend + breathWave * 0.28f,
                aimInput.x * 2.2f * aimBlend, aimInput.x * -1.5f * aimBlend + movementWave * 0.18f);
            Quaternion chestOffset = Quaternion.Euler(chestEuler);
            Quaternion supportOffset = Quaternion.Euler(-0.4f * aimBlend, 0f, -1.8f * aimBlend + breathWave * 0.35f);
            float poseBlend = 1f - Mathf.Exp(-response * dt);
            chestCurrentOffset = Quaternion.Slerp(chestCurrentOffset, chestOffset, poseBlend);
            supportCurrentOffset = Quaternion.Slerp(supportCurrentOffset, supportOffset, poseBlend);
            ApplyLayered(0, chestCurrentOffset);
            ApplyLayered(1, supportCurrentOffset);

            recoilVelocity = Vector3.MoveTowards(recoilVelocity, Vector3.zero, recoilRecovery * maximumWeaponRecoil * dt);
            recoilAngle = Vector3.MoveTowards(recoilAngle, Vector3.zero, recoilRecovery * maximumWeaponRecoil * dt);
            recoilAngle += recoilVelocity * dt;
            recoilAngle = Vector3.ClampMagnitude(recoilAngle, maximumWeaponRecoil);
            weaponCurrentOffset = Quaternion.Slerp(weaponCurrentOffset, Quaternion.Euler(recoilAngle), poseBlend);
            ApplyWeaponRecoil(weaponCurrentOffset);
        }

        private void ApplyLayered(int index, Quaternion offset)
        {
            Transform bone = layeredBones[index];
            if (bone == null) return;
            Quaternion current = bone.localRotation;
            Quaternion baseline = current;
            if (hasLast[index] && Quaternion.Angle(current, lastFinal[index]) < 0.9f)
                baseline = current * Quaternion.Inverse(lastOffset[index]);
            Quaternion target = baseline * offset;
            bone.localRotation = target;
            lastFinal[index] = bone.localRotation;
            lastOffset[index] = offset;
            hasLast[index] = true;
        }

        private void ApplyWeaponRecoil(Quaternion offset)
        {
            if (weaponPivot == null) return;
            Quaternion current = weaponPivot.localRotation;
            Quaternion baseline = current;
            if (hasWeaponLast && Quaternion.Angle(current, weaponLastFinal) < 0.9f)
                baseline = current * Quaternion.Inverse(weaponLastOffset);
            weaponPivot.localRotation = baseline * offset;
            weaponLastFinal = weaponPivot.localRotation;
            weaponLastOffset = offset;
            hasWeaponLast = true;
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
            for (int i = 0; i < layeredBones.Length; i++)
            {
                if (layeredBones[i] != null && hasLast[i])
                    layeredBones[i].localRotation = layeredBones[i].localRotation * Quaternion.Inverse(lastOffset[i]);
                hasLast[i] = false;
                lastOffset[i] = Quaternion.identity;
            }
            if (weaponPivot != null && hasWeaponLast)
                weaponPivot.localRotation = weaponPivot.localRotation * Quaternion.Inverse(weaponLastOffset);
            hasWeaponLast = false;
            weaponLastOffset = Quaternion.identity;
            recoilAngle = Vector3.zero;
            recoilVelocity = Vector3.zero;
            chestCurrentOffset = Quaternion.identity;
            supportCurrentOffset = Quaternion.identity;
            weaponCurrentOffset = Quaternion.identity;
        }
    }
}
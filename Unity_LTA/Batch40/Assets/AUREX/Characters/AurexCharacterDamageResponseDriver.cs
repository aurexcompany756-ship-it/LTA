using System;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [Serializable]
    public sealed class AurexCharacterDamageEvent : UnityEvent<AurexCharacterInjuryZone, float> { }

    /// <summary>
    /// Zone-aware hit reaction with optional bone recoil, injury accumulation, facial response,
    /// balance pulse, Animator triggers and audio. Gameplay damage/health remains external.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(865)]
    public sealed class AurexCharacterDamageResponseDriver : MonoBehaviour
    {
        [Header("Optional rig overrides in injury-zone order")]
        [SerializeField] private Transform headRoot;
        [SerializeField] private Transform torsoRoot;
        [SerializeField] private Transform leftArmRoot;
        [SerializeField] private Transform rightArmRoot;
        [SerializeField] private Transform leftLegRoot;
        [SerializeField] private Transform rightLegRoot;
        [SerializeField, Range(0f, 24f)] private float maximumRecoilDegrees = 10f;
        [SerializeField, Min(0.1f)] private float recoilResponse = 18f;
        [SerializeField, Min(0.1f)] private float recoverySpeed = 7f;
        [SerializeField, Range(0f, 1f)] private float injuryPerHit = 0.38f;
        [SerializeField] private string hitTrigger = "HitReact";
        [SerializeField] private string hardHitTrigger = "HardHit";
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip[] hitClips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] private float hitVolume = 0.75f;
        [SerializeField] private AurexCharacterDamageEvent onDamage = new AurexCharacterDamageEvent();
        [SerializeField] private AurexCharacterDamageEvent onHardDamage = new AurexCharacterDamageEvent();

        private Animator animator;
        private AurexCharacterInjuryMobilityDriver injuries;
        private AurexCharacterBalanceDriver balance;
        private AurexCharacterConditionResponseDriver condition;
        private readonly Transform[] bones = new Transform[6];
        private readonly Quaternion[] currentOffsets = new Quaternion[6];
        private readonly Quaternion[] targetOffsets = new Quaternion[6];
        private readonly Quaternion[] lastFinal = new Quaternion[6];
        private readonly Quaternion[] lastOffset = new Quaternion[6];
        private readonly bool[] hasLast = new bool[6];
        private bool hasHitTrigger;
        private bool hasHardHitTrigger;
        private float nextAllowedAt;
        private float hitCooldown = 0.08f;

        public void Initialize(Animator targetAnimator, AurexCharacterInjuryMobilityDriver injuryDriver,
            AurexCharacterBalanceDriver balanceDriver, AurexCharacterConditionResponseDriver conditionDriver)
        {
            animator = targetAnimator;
            injuries = injuryDriver;
            balance = balanceDriver;
            condition = conditionDriver;
            bones[0] = headRoot != null ? headRoot : FindNamed(transform, "Rig_Head", "Head");
            bones[1] = torsoRoot != null ? torsoRoot : FindNamed(transform, "Rig_UpperBody", "UpperBody", "Rig_Chest");
            bones[2] = leftArmRoot != null ? leftArmRoot : FindNamed(transform, "Rig_UpperArm_0", "LeftArm", "UpperArm_L");
            bones[3] = rightArmRoot != null ? rightArmRoot : FindNamed(transform, "Rig_UpperArm_1", "RightArm", "UpperArm_R");
            bones[4] = leftLegRoot != null ? leftLegRoot : FindNamed(transform, "Rig_UpperLeg_0", "LeftLeg", "UpperLeg_L");
            bones[5] = rightLegRoot != null ? rightLegRoot : FindNamed(transform, "Rig_UpperLeg_1", "RightLeg", "UpperLeg_R");
            for (int i = 0; i < 6; i++)
            {
                currentOffsets[i] = Quaternion.identity;
                targetOffsets[i] = Quaternion.identity;
                lastFinal[i] = Quaternion.identity;
                lastOffset[i] = Quaternion.identity;
                hasLast[i] = false;
            }
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            CacheAnimatorTriggers();
        }

        public bool ApplyHit(AurexCharacterInjuryZone zone, Vector3 worldImpulse, float severity01)
        {
            float severity = Mathf.Clamp01(severity01);
            if (severity <= 0f || Time.time < nextAllowedAt) return false;
            nextAllowedAt = Time.time + hitCooldown;

            int index = Mathf.Clamp((int)zone, 0, bones.Length - 1);
            Vector3 localImpulse = transform.InverseTransformDirection(worldImpulse);
            if (localImpulse.sqrMagnitude < 0.0001f) localImpulse = Vector3.back;
            localImpulse.Normalize();
            Vector3 recoilEuler = new Vector3(-localImpulse.z, 0f, localImpulse.x)
                * maximumRecoilDegrees * severity;
            targetOffsets[index] = Quaternion.Euler(recoilEuler);

            if (injuries != null) injuries.AddInjury(zone, severity * injuryPerHit);
            if (balance != null) balance.TriggerLandingImpact(Mathf.Lerp(2.2f, 7.5f, severity));
            if (condition != null)
                condition.SetTemporaryExpression(severity >= 0.72f ? AurexCharacterExpression.Surprised
                    : AurexCharacterExpression.Focused, Mathf.Lerp(0.28f, 0.62f, severity), severity);

            if (animator != null)
            {
                if (severity >= 0.72f && hasHardHitTrigger) animator.SetTrigger(hardHitTrigger);
                else if (hasHitTrigger) animator.SetTrigger(hitTrigger);
            }
            PlayImpactAudio();
            onDamage.Invoke(zone, severity);
            if (severity >= 0.72f) onHardDamage.Invoke(zone, severity);
            return true;
        }

        public bool ApplyHitAtPoint(Vector3 worldPoint, Vector3 worldImpulse, float severity01)
        {
            AurexCharacterInjuryZone zone = ResolveZone(worldPoint);
            return ApplyHit(zone, worldImpulse, severity01);
        }

        public void ClearRecoil()
        {
            for (int i = 0; i < targetOffsets.Length; i++) targetOffsets[i] = Quaternion.identity;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            float inBlend = 1f - Mathf.Exp(-recoilResponse * dt);
            float outBlend = 1f - Mathf.Exp(-recoverySpeed * dt);
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                if (bone == null) continue;
                currentOffsets[i] = Quaternion.Slerp(currentOffsets[i], targetOffsets[i], inBlend);
                targetOffsets[i] = Quaternion.Slerp(targetOffsets[i], Quaternion.identity, outBlend);

                Quaternion current = bone.localRotation;
                Quaternion baseline = current;
                if (hasLast[i] && Quaternion.Angle(current, lastFinal[i]) < 0.8f)
                    baseline = current * Quaternion.Inverse(lastOffset[i]);
                Quaternion finalRotation = baseline * currentOffsets[i];
                bone.localRotation = finalRotation;
                lastFinal[i] = finalRotation;
                lastOffset[i] = currentOffsets[i];
                hasLast[i] = true;
            }
        }

        private void CacheAnimatorTriggers()
        {
            hasHitTrigger = false;
            hasHardHitTrigger = false;
            if (animator == null) return;
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].type != AnimatorControllerParameterType.Trigger) continue;
                if (parameters[i].name == hitTrigger) hasHitTrigger = true;
                if (parameters[i].name == hardHitTrigger) hasHardHitTrigger = true;
            }
        }

        private void PlayImpactAudio()
        {
            if (audioSource == null || hitClips == null || hitClips.Length == 0) return;
            AudioClip clip = hitClips[UnityEngine.Random.Range(0, hitClips.Length)];
            if (clip != null) audioSource.PlayOneShot(clip, hitVolume);
        }

        private AurexCharacterInjuryZone ResolveZone(Vector3 worldPoint)
        {
            int bestIndex = 1;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] == null) continue;
                float distance = (bones[i].position - worldPoint).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; bestIndex = i; }
            }
            return (AurexCharacterInjuryZone)bestIndex;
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
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && hasLast[i])
                    bones[i].localRotation = bones[i].localRotation * Quaternion.Inverse(lastOffset[i]);
                currentOffsets[i] = Quaternion.identity;
                targetOffsets[i] = Quaternion.identity;
                hasLast[i] = false;
            }
        }
    }
}
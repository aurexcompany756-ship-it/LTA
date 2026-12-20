using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    public enum AurexCharacterWeaponMode
    {
        Unarmed, Sidearm, Compact, LongGun, Heavy, Tool
    }

    public enum AurexCharacterWeaponReadyState
    {
        Stowed, LowReady, HighReady, Aiming, Reloading
    }

    [Serializable]
    public sealed class AurexCharacterWeaponHandlingProfile
    {
        public string profileId;
        public AurexCharacterWeaponMode mode = AurexCharacterWeaponMode.Sidearm;
        public bool usesSupportHand;
        [Range(0, 1)] public int supportHandIndex;
        public AurexCharacterHandPose primaryGrip = AurexCharacterHandPose.Grip;
        public AurexCharacterHandPose supportGrip = AurexCharacterHandPose.Support;
        [Range(0.25f, 2f)] public float recoilScale = 1f;
        [Range(0.25f, 2f)] public float aimStabilityScale = 1f;
        [Range(0.25f, 2f)] public float gripScale = 1f;
        [Range(0.25f, 2f)] public float reloadHandlingScale = 1f;
        public string weaponPivotPath = "AimPivot";
    }

    [Serializable]
    public sealed class AurexCharacterWeaponStateEvent : UnityEvent<AurexCharacterWeaponReadyState> { }

    /// <summary>
    /// Presentation-only weapon handling adapter. It coordinates loadout hand poses, ready states,
    /// aim posture and recoil, while the actual weapon/combat system remains authoritative.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(896)]
    public sealed class AurexCharacterWeaponHandlingDriver : MonoBehaviour
    {
        [SerializeField] private AurexCharacterWeaponHandlingProfile[] profiles = new AurexCharacterWeaponHandlingProfile[0];
        [SerializeField] private AurexCharacterWeaponReadyState defaultReadyState = AurexCharacterWeaponReadyState.LowReady;
        [SerializeField] private bool restoreHandsWhenCleared = true;
        [SerializeField] private AurexCharacterWeaponStateEvent onReadyStateChanged = new AurexCharacterWeaponStateEvent();

        private AurexCharacterMotionStateRouter router;
        private AurexCharacterHandPoseDriver handPose;
        private AurexCharacterLoadoutDriver loadout;
        private AurexCharacterAimPostureDriver aimPosture;
        private AurexCharacterWeaponHandlingProfile activeProfile;
        private AurexCharacterWeaponReadyState readyState = AurexCharacterWeaponReadyState.Stowed;
        private Transform activeWeaponPivot;
        private bool hasWeapon;
        private bool reloading;
        private float reloadProgress;

        public AurexCharacterWeaponMode CurrentMode => activeProfile != null
            ? activeProfile.mode : AurexCharacterWeaponMode.Unarmed;
        public AurexCharacterWeaponReadyState CurrentReadyState => readyState;
        public bool HasWeapon => hasWeapon;
        public bool IsReloading => reloading;
        public float ReloadProgress01 => reloadProgress;
        public float RecoilScale => activeProfile != null ? activeProfile.recoilScale : 1f;
        public float AimStability01 => Mathf.Clamp01(
            (router != null ? router.CurrentAimStabilityFactor : 1f)
            * (activeProfile != null ? activeProfile.aimStabilityScale : 1f));
        public float GripCapability01 => Mathf.Clamp01(
            (router != null ? router.CurrentGripFactor : 1f)
            * (activeProfile != null ? activeProfile.gripScale : 1f));
        public float ReloadHandlingFactor => Mathf.Clamp(
            (router != null ? router.CurrentGripFactor : 1f)
            * (activeProfile != null ? activeProfile.reloadHandlingScale : 1f), 0.1f, 2f);
        public bool UsesSupportHand => activeProfile != null && (activeProfile.usesSupportHand
            || activeProfile.mode == AurexCharacterWeaponMode.LongGun
            || activeProfile.mode == AurexCharacterWeaponMode.Heavy);
        public AurexCharacterWeaponHandlingProfile ActiveProfile => activeProfile;

        public void Initialize(AurexCharacterMotionStateRouter motionRouter,
            AurexCharacterHandPoseDriver handPoseDriver,
            AurexCharacterLoadoutDriver loadoutDriver,
            AurexCharacterAimPostureDriver aimPostureDriver)
        {
            router = motionRouter != null ? motionRouter : GetComponent<AurexCharacterMotionStateRouter>();
            handPose = handPoseDriver != null ? handPoseDriver : GetComponent<AurexCharacterHandPoseDriver>();
            loadout = loadoutDriver != null ? loadoutDriver : GetComponent<AurexCharacterLoadoutDriver>();
            aimPosture = aimPostureDriver != null ? aimPostureDriver : GetComponent<AurexCharacterAimPostureDriver>();
            if (loadout != null) loadout.SetWeaponHandlingDriver(this);
            readyState = AurexCharacterWeaponReadyState.Stowed;
            hasWeapon = false;
            reloading = false;
            reloadProgress = 0f;
            SetWeaponFromPrimaryLoadout();
        }

        public bool RegisterProfile(AurexCharacterWeaponHandlingProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.profileId)) return false;
            List<AurexCharacterWeaponHandlingProfile> entries = new List<AurexCharacterWeaponHandlingProfile>(
                profiles ?? new AurexCharacterWeaponHandlingProfile[0]);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] == null || !string.Equals(entries[i].profileId, profile.profileId, StringComparison.Ordinal))
                    continue;
                entries[i] = profile;
                profiles = entries.ToArray();
                if (activeProfile != null && string.Equals(activeProfile.profileId, profile.profileId, StringComparison.Ordinal))
                    SetWeaponProfile(profile, activeWeaponPivot);
                return true;
            }
            entries.Add(profile);
            profiles = entries.ToArray();
            return true;
        }

        public bool UnregisterProfile(string profileId)
        {
            if (string.IsNullOrEmpty(profileId) || profiles == null) return false;
            List<AurexCharacterWeaponHandlingProfile> entries = new List<AurexCharacterWeaponHandlingProfile>(profiles);
            int removed = entries.RemoveAll(item => item != null
                && string.Equals(item.profileId, profileId, StringComparison.Ordinal));
            if (removed <= 0) return false;
            profiles = entries.ToArray();
            if (activeProfile != null && string.Equals(activeProfile.profileId, profileId, StringComparison.Ordinal))
                ClearWeapon();
            return true;
        }

        public bool SetWeaponProfile(string profileId, Transform weaponPivot = null)
        {
            if (string.IsNullOrEmpty(profileId) || profiles == null) return false;
            for (int i = 0; i < profiles.Length; i++)
            {
                if (profiles[i] == null || !string.Equals(profiles[i].profileId, profileId, StringComparison.Ordinal))
                    continue;
                return SetWeaponProfile(profiles[i], weaponPivot);
            }
            return false;
        }

        public bool SetWeaponProfile(AurexCharacterWeaponHandlingProfile profile, Transform weaponPivot = null)
        {
            if (profile == null) return false;
            if (profile.mode == AurexCharacterWeaponMode.Unarmed)
            {
                ClearWeapon();
                return true;
            }
            activeProfile = profile;
            hasWeapon = true;
            reloading = false;
            reloadProgress = 0f;
            activeWeaponPivot = weaponPivot != null ? weaponPivot : ResolveWeaponPivot(profile);
            if (router != null) router.SetWeaponAimPivot(activeWeaponPivot);
            else if (aimPosture != null) aimPosture.SetWeaponPivot(activeWeaponPivot);
            ApplyReadyState(defaultReadyState, false);
            ApplyHandPoses();
            return true;
        }

        public bool SetWeaponFromPrimaryLoadout()
        {
            if (loadout == null) return false;
            string itemId = loadout.GetEquippedItemId(AurexCharacterLoadoutSlot.Primary);
            if (string.IsNullOrEmpty(itemId))
            {
                if (hasWeapon) ClearWeapon();
                return false;
            }
            if (SetWeaponProfile(itemId)) return true;
            if (hasWeapon) ClearWeapon();
            return false;
        }

        public void ClearWeapon()
        {
            hasWeapon = false;
            reloading = false;
            reloadProgress = 0f;
            activeProfile = null;
            activeWeaponPivot = null;
            if (router != null)
            {
                router.SetWeaponAimPivot(null);
                router.SetAiming(false);
            }
            else if (aimPosture != null)
            {
                aimPosture.SetWeaponPivot(null);
                aimPosture.SetAiming(false);
            }
            readyState = AurexCharacterWeaponReadyState.Stowed;
            if (restoreHandsWhenCleared && handPose != null)
            {
                handPose.SetHandPose(0, AurexCharacterHandPose.Relaxed);
                handPose.SetHandPose(1, AurexCharacterHandPose.Relaxed);
            }
            onReadyStateChanged.Invoke(readyState);
        }

        public void SetReadyState(AurexCharacterWeaponReadyState state)
        {
            ApplyReadyState(state, true);
        }

        public void ToggleAim()
        {
            if (!hasWeapon || reloading || readyState == AurexCharacterWeaponReadyState.Stowed) return;
            SetReadyState(readyState == AurexCharacterWeaponReadyState.Aiming
                ? AurexCharacterWeaponReadyState.HighReady
                : AurexCharacterWeaponReadyState.Aiming);
        }

        public void SetAimInput(Vector2 input)
        {
            if (router != null) router.SetAimInput(input);
        }

        public void SetReloading(bool value)
        {
            if (!hasWeapon) return;
            reloading = value;
            if (value)
            {
                reloadProgress = 0f;
                ApplyReadyState(AurexCharacterWeaponReadyState.Reloading, true);
            }
            else if (readyState == AurexCharacterWeaponReadyState.Reloading)
            {
                ApplyReadyState(AurexCharacterWeaponReadyState.LowReady, true);
            }
            ApplyHandPoses();
        }

        public void SetReloadProgress(float value01)
        {
            reloadProgress = reloading ? Mathf.Clamp01(value01) : 0f;
        }

        public void ReportShot(float strength01, Vector3 localKickDirection)
        {
            if (!hasWeapon || reloading) return;
            float strength = Mathf.Clamp01(strength01) * RecoilScale;
            if (router != null) router.ReportShotRecoil(strength, localKickDirection);
        }

        public void SetSupportGrip(bool enabled)
        {
            if (!hasWeapon || activeProfile == null || handPose == null) return;
            if (!UsesSupportHand) return;
            int supportIndex = Mathf.Clamp(activeProfile.supportHandIndex, 0, 1);
            handPose.SetHandPose(supportIndex, enabled
                ? activeProfile.supportGrip : AurexCharacterHandPose.Open);
        }

        private void ApplyReadyState(AurexCharacterWeaponReadyState state, bool notify)
        {
            if (!hasWeapon && state != AurexCharacterWeaponReadyState.Stowed) return;
            if (reloading && state != AurexCharacterWeaponReadyState.Reloading) return;
            bool changed = readyState != state;
            readyState = state;
            bool aiming = state == AurexCharacterWeaponReadyState.Aiming;
            if (router != null) router.SetAiming(aiming);
            else if (aimPosture != null) aimPosture.SetAiming(aiming);
            ApplyHandPoses();
            if (notify && changed) onReadyStateChanged.Invoke(readyState);
        }

        private void ApplyHandPoses()
        {
            if (!hasWeapon || activeProfile == null || handPose == null) return;
            AurexCharacterHandPose primary = activeProfile.primaryGrip;
            AurexCharacterHandPose support = AurexCharacterHandPose.Relaxed;
            if (readyState == AurexCharacterWeaponReadyState.Stowed)
            {
                primary = AurexCharacterHandPose.Relaxed;
            }
            else if (readyState == AurexCharacterWeaponReadyState.Reloading)
            {
                support = AurexCharacterHandPose.Open;
                primary = AurexCharacterHandPose.Grip;
            }
            else if (readyState == AurexCharacterWeaponReadyState.LowReady)
            {
                primary = AurexCharacterHandPose.Grip;
                support = UsesSupportHand ? activeProfile.supportGrip : AurexCharacterHandPose.Relaxed;
            }
            else if (readyState == AurexCharacterWeaponReadyState.HighReady || readyState == AurexCharacterWeaponReadyState.Aiming)
            {
                primary = activeProfile.primaryGrip;
                support = UsesSupportHand ? activeProfile.supportGrip : AurexCharacterHandPose.Relaxed;
            }

            int supportIndex = Mathf.Clamp(activeProfile.supportHandIndex, 0, 1);
            int primaryIndex = 1 - supportIndex;
            handPose.SetHandPose(primaryIndex, primary);
            handPose.SetHandPose(supportIndex, UsesSupportHand ? support : AurexCharacterHandPose.Relaxed);
        }

        private void OnEnable()
        {
            if (!hasWeapon) return;
            if (router != null)
            {
                router.SetWeaponAimPivot(activeWeaponPivot);
                router.SetAiming(readyState == AurexCharacterWeaponReadyState.Aiming);
            }
            else if (aimPosture != null)
            {
                aimPosture.SetWeaponPivot(activeWeaponPivot);
                aimPosture.SetAiming(readyState == AurexCharacterWeaponReadyState.Aiming);
            }
            ApplyHandPoses();
        }

        private void OnDisable()
        {
            if (router != null)
            {
                router.SetWeaponAimPivot(null);
                router.SetAiming(false);
            }
            else if (aimPosture != null)
            {
                aimPosture.SetWeaponPivot(null);
                aimPosture.SetAiming(false);
            }
            if (restoreHandsWhenCleared && handPose != null)
            {
                handPose.SetHandPose(0, AurexCharacterHandPose.Relaxed);
                handPose.SetHandPose(1, AurexCharacterHandPose.Relaxed);
            }
            activeWeaponPivot = null;
        }

        private Transform ResolveWeaponPivot(AurexCharacterWeaponHandlingProfile profile)
        {
            if (loadout == null || string.IsNullOrEmpty(profile.weaponPivotPath)) return null;
            GameObject item = loadout.GetEquippedInstance(AurexCharacterLoadoutSlot.Primary);
            if (item == null) return null;
            Transform candidate = item.transform.Find(profile.weaponPivotPath);
            if (candidate != null) return candidate;
            Transform[] hierarchy = item.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < hierarchy.Length; i++)
                if (hierarchy[i] != null && string.Equals(hierarchy[i].name, profile.weaponPivotPath, StringComparison.Ordinal))
                    return hierarchy[i];
            return null;
        }
    }
}
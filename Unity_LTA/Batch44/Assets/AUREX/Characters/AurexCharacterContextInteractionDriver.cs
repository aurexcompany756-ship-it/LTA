using System;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    public enum AurexCharacterInteractionType
    {
        Door, Pickup, Phone, Dialogue, VehicleEntry, VehicleExit, Console, Sit,
        Ladder, PushObject, Inspect, ShopCounter, Custom
    }

    public enum AurexCharacterInteractionPhase
    {
        Idle, Reaching, Performing, Completed, Cancelled
    }

    [Serializable]
    public sealed class AurexCharacterInteractionProfile
    {
        public string interactionId;
        public AurexCharacterInteractionType type = AurexCharacterInteractionType.Custom;
        [Range(0, 1)] public int primaryHandIndex = 1;
        public AurexCharacterHandPose primaryHandPose = AurexCharacterHandPose.Open;
        public bool useSupportHand;
        [Range(0, 1)] public int supportHandIndex;
        public AurexCharacterHandPose supportHandPose = AurexCharacterHandPose.Support;
        public bool requireReach = true;
        public bool lookAtTarget = true;
        public AurexCharacterGesture startGesture = AurexCharacterGesture.None;
        [Range(0.1f, 20f)] public float suggestedDurationSeconds = 1.2f;
    }

    [Serializable]
    public sealed class AurexCharacterInteractionTypeEvent : UnityEvent<AurexCharacterInteractionType> { }

    [Serializable]
    public sealed class AurexCharacterInteractionPhaseEvent : UnityEvent<AurexCharacterInteractionPhase> { }

    [Serializable]
    public sealed class AurexCharacterInteractionProgressEvent : UnityEvent<float> { }

    /// <summary>
    /// Data-driven coordinator for contextual world interactions. It uses the existing reach bridge,
    /// hand-pose system, gaze router and interaction state instead of owning movement or gameplay logic.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(898)]
    public sealed class AurexCharacterContextInteractionDriver : MonoBehaviour
    {
        [SerializeField] private AurexCharacterInteractionProfile[] profiles = new AurexCharacterInteractionProfile[0];
        [SerializeField] private bool cancelPreviousOnNewInteraction = true;
        [SerializeField] private bool restoreHandsOnFinish = true;
        [SerializeField] private AurexCharacterInteractionTypeEvent onInteractionStarted = new AurexCharacterInteractionTypeEvent();
        [SerializeField] private AurexCharacterInteractionTypeEvent onInteractionFinished = new AurexCharacterInteractionTypeEvent();
        [SerializeField] private AurexCharacterInteractionPhaseEvent onPhaseChanged = new AurexCharacterInteractionPhaseEvent();
        [SerializeField] private AurexCharacterInteractionProgressEvent onProgressChanged = new AurexCharacterInteractionProgressEvent();

        private AurexCharacterMotionStateRouter router;
        private AurexCharacterInteractionBridge interactionBridge;
        private AurexCharacterHandPoseDriver handPose;
        private AurexCharacterInteractionProfile activeProfile;
        private AurexCharacterInteractionPhase phase = AurexCharacterInteractionPhase.Idle;
        private float progress;
        private Transform activeTarget;
        private bool hasWorldPoint;
        private Vector3 activeWorldPoint;
        private AurexCharacterHandPose previousLeftHandPose = AurexCharacterHandPose.Relaxed;
        private AurexCharacterHandPose previousRightHandPose = AurexCharacterHandPose.Relaxed;
        private bool hasSavedHandPoses;

        public bool IsBusy => activeProfile != null && phase != AurexCharacterInteractionPhase.Completed
            && phase != AurexCharacterInteractionPhase.Cancelled && phase != AurexCharacterInteractionPhase.Idle;
        public AurexCharacterInteractionPhase CurrentPhase => phase;
        public AurexCharacterInteractionType CurrentType => activeProfile != null
            ? activeProfile.type : AurexCharacterInteractionType.Custom;
        public string CurrentInteractionId => activeProfile != null ? activeProfile.interactionId : string.Empty;
        public float Progress01 => progress;
        public AurexCharacterInteractionProfile ActiveProfile => activeProfile;
        public Transform CurrentTarget => activeTarget;
        public bool UsesWorldPoint => hasWorldPoint;
        public Vector3 CurrentWorldPoint => activeWorldPoint;

        public void Initialize(AurexCharacterMotionStateRouter motionRouter,
            AurexCharacterInteractionBridge bridge, AurexCharacterHandPoseDriver handPoseDriver)
        {
            router = motionRouter != null ? motionRouter : GetComponent<AurexCharacterMotionStateRouter>();
            interactionBridge = bridge != null ? bridge : GetComponent<AurexCharacterInteractionBridge>();
            handPose = handPoseDriver != null ? handPoseDriver : GetComponent<AurexCharacterHandPoseDriver>();
            activeProfile = null;
            activeTarget = null;
            hasWorldPoint = false;
            progress = 0f;
            phase = AurexCharacterInteractionPhase.Idle;
        }

        public bool RegisterProfile(AurexCharacterInteractionProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.interactionId)) return false;
            AurexCharacterInteractionProfile[] existing = profiles ?? new AurexCharacterInteractionProfile[0];
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] == null || !string.Equals(existing[i].interactionId, profile.interactionId, StringComparison.Ordinal))
                    continue;
                existing[i] = profile;
                profiles = existing;
                return true;
            }
            AurexCharacterInteractionProfile[] expanded = new AurexCharacterInteractionProfile[existing.Length + 1];
            Array.Copy(existing, expanded, existing.Length);
            expanded[expanded.Length - 1] = profile;
            profiles = expanded;
            return true;
        }

        public bool UnregisterProfile(string interactionId)
        {
            if (string.IsNullOrEmpty(interactionId) || profiles == null) return false;
            int keep = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && !string.Equals(profiles[i].interactionId, interactionId, StringComparison.Ordinal)) keep++;
            if (keep == profiles.Length) return false;
            AurexCharacterInteractionProfile[] reduced = new AurexCharacterInteractionProfile[keep];
            int index = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && !string.Equals(profiles[i].interactionId, interactionId, StringComparison.Ordinal))
                    reduced[index++] = profiles[i];
            profiles = reduced;
            if (activeProfile != null && string.Equals(activeProfile.interactionId, interactionId, StringComparison.Ordinal))
                CancelInteraction();
            return true;
        }

        public bool BeginInteraction(string interactionId, Transform target)
        {
            AurexCharacterInteractionProfile profile = FindProfile(interactionId);
            if (profile == null) return false;
            return BeginInternal(profile, target, Vector3.zero, false);
        }

        public bool BeginInteractionAt(string interactionId, Vector3 worldPoint)
        {
            AurexCharacterInteractionProfile profile = FindProfile(interactionId);
            if (profile == null) return false;
            return BeginInternal(profile, null, worldPoint, true);
        }

        public bool BeginInteraction(AurexCharacterInteractionProfile profile, Transform target)
        {
            return BeginInternal(profile, target, Vector3.zero, false);
        }

        public bool BeginInteractionAt(AurexCharacterInteractionProfile profile, Vector3 worldPoint)
        {
            return BeginInternal(profile, null, worldPoint, true);
        }

        public void MarkPerforming()
        {
            if (!IsBusy) return;
            SetPhase(AurexCharacterInteractionPhase.Performing);
        }

        public void SetProgress(float value01)
        {
            if (!IsBusy) return;
            float next = Mathf.Clamp01(value01);
            if (Mathf.Abs(next - progress) < 0.001f) return;
            progress = next;
            onProgressChanged.Invoke(progress);
        }

        public void CompleteInteraction(bool accepted = true)
        {
            if (activeProfile == null) return;
            AurexCharacterInteractionType completedType = activeProfile.type;
            if (interactionBridge != null) interactionBridge.CompleteInteraction(accepted);
            if (router != null)
            {
                router.SetInteracting(false);
                router.ClearLookTarget();
            }
            RestoreHands();
            progress = accepted ? 1f : progress;
            onProgressChanged.Invoke(progress);
            SetPhase(AurexCharacterInteractionPhase.Completed);
            onInteractionFinished.Invoke(completedType);
            activeProfile = null;
            activeTarget = null;
            hasWorldPoint = false;
        }

        public void CancelInteraction()
        {
            if (activeProfile == null) return;
            AurexCharacterInteractionType cancelledType = activeProfile.type;
            if (interactionBridge != null) interactionBridge.CancelInteraction();
            if (router != null)
            {
                router.SetInteracting(false);
                router.ClearLookTarget();
            }
            RestoreHands();
            SetPhase(AurexCharacterInteractionPhase.Cancelled);
            onInteractionFinished.Invoke(cancelledType);
            activeProfile = null;
            activeTarget = null;
            hasWorldPoint = false;
            progress = 0f;
        }

        private bool BeginInternal(AurexCharacterInteractionProfile profile, Transform target,
            Vector3 worldPoint, bool useWorldPoint)
        {
            if (profile == null || string.IsNullOrEmpty(profile.interactionId)) return false;
            if (IsBusy)
            {
                if (!cancelPreviousOnNewInteraction) return false;
                CancelInteraction();
            }

            bool reachStarted = true;
            int armIndex = Mathf.Clamp(profile.primaryHandIndex, 0, 1);
            if (profile.requireReach)
            {
                if (interactionBridge == null) return false;
                reachStarted = useWorldPoint
                    ? interactionBridge.BeginInteractionAt(worldPoint, armIndex)
                    : interactionBridge.BeginInteraction(target, armIndex);
            }
            if (!reachStarted) return false;

            SaveCurrentHandPoses();
            activeProfile = profile;
            activeTarget = target;
            activeWorldPoint = worldPoint;
            hasWorldPoint = useWorldPoint;
            progress = 0f;
            if (router != null)
            {
                router.SetInteracting(true);
                if (profile.lookAtTarget)
                {
                    if (useWorldPoint) router.SetLookPoint(worldPoint);
                    else if (target != null) router.SetLookTarget(target);
                }
                if (profile.startGesture != AurexCharacterGesture.None)
                    router.PlayGesture(profile.startGesture, armIndex, profile.suggestedDurationSeconds);
            }
            ApplyHandPoses(profile);
            SetPhase(profile.requireReach ? AurexCharacterInteractionPhase.Reaching
                : AurexCharacterInteractionPhase.Performing);
            onInteractionStarted.Invoke(profile.type);
            onProgressChanged.Invoke(progress);
            return true;
        }

        private void ApplyHandPoses(AurexCharacterInteractionProfile profile)
        {
            if (handPose == null) return;
            int primary = Mathf.Clamp(profile.primaryHandIndex, 0, 1);
            handPose.SetHandPose(primary, profile.primaryHandPose);
            if (profile.useSupportHand)
            {
                int support = Mathf.Clamp(profile.supportHandIndex, 0, 1);
                if (support == primary) support = 1 - primary;
                handPose.SetHandPose(support, profile.supportHandPose);
            }
        }

        private void SaveCurrentHandPoses()
        {
            if (handPose == null) return;
            previousLeftHandPose = handPose.GetHandPose(0);
            previousRightHandPose = handPose.GetHandPose(1);
            hasSavedHandPoses = true;
        }

        private void RestoreHands()
        {
            if (!restoreHandsOnFinish || handPose == null || !hasSavedHandPoses) return;
            handPose.SetHandPose(0, previousLeftHandPose);
            handPose.SetHandPose(1, previousRightHandPose);
            hasSavedHandPoses = false;
        }

        private void SetPhase(AurexCharacterInteractionPhase next)
        {
            if (phase == next) return;
            phase = next;
            onPhaseChanged.Invoke(phase);
        }

        private AurexCharacterInteractionProfile FindProfile(string interactionId)
        {
            if (string.IsNullOrEmpty(interactionId) || profiles == null) return null;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && string.Equals(profiles[i].interactionId, interactionId, StringComparison.Ordinal))
                    return profiles[i];
            return null;
        }

        private void OnDisable()
        {
            if (activeProfile != null) CancelInteraction();
        }
    }
}
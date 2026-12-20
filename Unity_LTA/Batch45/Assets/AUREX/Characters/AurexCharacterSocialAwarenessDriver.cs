using System;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    public enum AurexCharacterSocialStimulusType
    {
        Greeting, Farewell, CallAttention, LoudSound, NearbyImpact, NearMiss,
        SuspiciousMovement, VehicleHorn, WeatherShift, PetApproach, Conversation, Custom
    }

    [Serializable]
    public sealed class AurexCharacterSocialReactionProfile
    {
        public string profileId;
        public AurexCharacterSocialStimulusType stimulus = AurexCharacterSocialStimulusType.Custom;
        [Range(0, 100)] public int priority = 25;
        [Range(0f, 1f)] public float minimumIntensity;
        [Min(0f)] public float maximumDistance = 18f;
        [Range(0.1f, 12f)] public float focusDurationSeconds = 1.8f;
        [Min(0f)] public float cooldownSeconds = 1.2f;
        public bool requireTarget;
        public bool lookAtStimulus = true;
        public bool clearFocusOnEnd = true;
        public AurexCharacterGesture gesture = AurexCharacterGesture.None;
        [Range(0, 1)] public int preferredArmIndex = 1;
    }

    [Serializable]
    public sealed class AurexCharacterSocialStimulusEvent : UnityEvent<AurexCharacterSocialStimulusType> { }

    [Serializable]
    public sealed class AurexCharacterConversationTurnEvent : UnityEvent<bool> { }

    /// <summary>
    /// Receives perception/social signals from NPC and world systems and turns them into
    /// short, priority-aware character attention and conversation reactions.
    /// It does not implement perception or NPC decision-making itself.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(899)]
    public sealed class AurexCharacterSocialAwarenessDriver : MonoBehaviour
    {
        [SerializeField] private AurexCharacterSocialReactionProfile[] profiles = new AurexCharacterSocialReactionProfile[0];
        [SerializeField] private string loudSoundProfileId = "loud_sound";
        [SerializeField] private string nearbyImpactProfileId = "nearby_impact";
        [SerializeField] private string greetingProfileId = "greeting";
        [SerializeField, Range(0, 100)] private int conversationPriority = 45;
        [SerializeField] private AurexCharacterGesture listeningGesture = AurexCharacterGesture.Nod;
        [SerializeField] private AurexCharacterGesture speakingGesture = AurexCharacterGesture.None;
        [SerializeField] private AurexCharacterSocialStimulusEvent onReactionStarted = new AurexCharacterSocialStimulusEvent();
        [SerializeField] private AurexCharacterSocialStimulusEvent onReactionFinished = new AurexCharacterSocialStimulusEvent();
        [SerializeField] private UnityEvent onConversationStarted = new UnityEvent();
        [SerializeField] private UnityEvent onConversationFinished = new UnityEvent();
        [SerializeField] private AurexCharacterConversationTurnEvent onConversationTurnChanged = new AurexCharacterConversationTurnEvent();

        private AurexCharacterMotionStateRouter router;
        private AurexCharacterSocialReactionProfile activeProfile;
        private float activeUntil;
        private float[] nextAllowedTimes = new float[0];
        private Transform activeTarget;
        private bool hasWorldPoint;
        private Vector3 activeWorldPoint;
        private Transform conversationPartner;
        private bool conversationActive;
        private bool characterSpeaking;
        private bool awarenessEnabled = true;

        public bool AwarenessEnabled => awarenessEnabled;
        public bool IsReacting => activeProfile != null && Time.time < activeUntil;
        public bool IsConversationActive => conversationActive;
        public bool CharacterIsSpeaking => characterSpeaking;
        public AurexCharacterSocialStimulusType CurrentStimulus => activeProfile != null
            ? activeProfile.stimulus : AurexCharacterSocialStimulusType.Custom;
        public int CurrentPriority => activeProfile != null ? activeProfile.priority
            : (conversationActive ? conversationPriority : 0);
        public Transform CurrentFocusTarget => conversationActive ? conversationPartner : activeTarget;

        public void Initialize(AurexCharacterMotionStateRouter motionRouter)
        {
            router = motionRouter != null ? motionRouter : GetComponent<AurexCharacterMotionStateRouter>();
            activeProfile = null;
            activeTarget = null;
            conversationPartner = null;
            conversationActive = false;
            characterSpeaking = false;
            hasWorldPoint = false;
            activeUntil = 0f;
            ResizeCooldowns();
        }

        public bool RegisterProfile(AurexCharacterSocialReactionProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.profileId)) return false;
            AurexCharacterSocialReactionProfile[] existing = profiles ?? new AurexCharacterSocialReactionProfile[0];
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i] == null || !string.Equals(existing[i].profileId, profile.profileId, StringComparison.Ordinal))
                    continue;
                existing[i] = profile;
                profiles = existing;
                return true;
            }
            AurexCharacterSocialReactionProfile[] expanded = new AurexCharacterSocialReactionProfile[existing.Length + 1];
            Array.Copy(existing, expanded, existing.Length);
            expanded[expanded.Length - 1] = profile;
            profiles = expanded;
            ResizeCooldowns();
            return true;
        }

        public bool UnregisterProfile(string profileId)
        {
            if (string.IsNullOrEmpty(profileId) || profiles == null) return false;
            int keep = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && !string.Equals(profiles[i].profileId, profileId, StringComparison.Ordinal)) keep++;
            if (keep == profiles.Length) return false;
            AurexCharacterSocialReactionProfile[] reduced = new AurexCharacterSocialReactionProfile[keep];
            int index = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && !string.Equals(profiles[i].profileId, profileId, StringComparison.Ordinal))
                    reduced[index++] = profiles[i];
            profiles = reduced;
            nextAllowedTimes = new float[0];
            ResizeCooldowns();
            if (activeProfile != null && string.Equals(activeProfile.profileId, profileId, StringComparison.Ordinal))
                FinishReaction();
            return true;
        }

        public bool TryReact(string profileId, Transform target, float intensity01 = 1f)
        {
            return TryReactInternal(profileId, target, Vector3.zero, false, intensity01);
        }

        public bool TryReactAt(string profileId, Vector3 worldPoint, float intensity01 = 1f)
        {
            return TryReactInternal(profileId, null, worldPoint, true, intensity01);
        }

        public bool ReactToLoudSound(Vector3 soundOrigin, float loudness01)
        {
            return TryReactAt(loudSoundProfileId, soundOrigin, loudness01);
        }

        public bool ReactToNearbyImpact(Vector3 impactPoint, float severity01)
        {
            return TryReactAt(nearbyImpactProfileId, impactPoint, severity01);
        }

        public bool ReactToGreeting(Transform speaker, float friendliness01 = 1f)
        {
            return TryReact(greetingProfileId, speaker, friendliness01);
        }

        public bool BeginConversation(Transform partner)
        {
            if (!awarenessEnabled || partner == null) return false;
            if (activeProfile != null && activeProfile.priority > conversationPriority) return false;
            if (activeProfile != null) FinishReaction();
            conversationPartner = partner;
            conversationActive = true;
            characterSpeaking = false;
            if (router != null)
            {
                router.SetInteracting(true);
                router.SetLookTarget(partner);
                if (listeningGesture != AurexCharacterGesture.None)
                    router.PlayGesture(listeningGesture, 1, -1f);
            }
            onConversationStarted.Invoke();
            onConversationTurnChanged.Invoke(false);
            return true;
        }

        public void SetConversationTurn(bool playerCharacterSpeaking)
        {
            if (!conversationActive) return;
            characterSpeaking = playerCharacterSpeaking;
            if (router != null)
            {
                if (conversationPartner != null) router.SetLookTarget(conversationPartner);
                AurexCharacterGesture gesture = characterSpeaking ? speakingGesture : listeningGesture;
                if (gesture != AurexCharacterGesture.None) router.PlayGesture(gesture, 1, -1f);
            }
            onConversationTurnChanged.Invoke(characterSpeaking);
        }

        public void EndConversation()
        {
            if (!conversationActive) return;
            conversationActive = false;
            characterSpeaking = false;
            conversationPartner = null;
            if (router != null)
            {
                router.SetInteracting(false);
                router.ClearLookTarget();
            }
            onConversationFinished.Invoke();
            onConversationTurnChanged.Invoke(false);
        }

        public void SetAwarenessEnabled(bool enabled)
        {
            awarenessEnabled = enabled;
            if (enabled) return;
            if (conversationActive) EndConversation();
            if (activeProfile != null) FinishReaction();
        }

        private void Update()
        {
            if (!awarenessEnabled || activeProfile == null || Time.time < activeUntil) return;
            FinishReaction();
        }

        private bool TryReactInternal(string profileId, Transform target, Vector3 point,
            bool usePoint, float intensity01)
        {
            if (!awarenessEnabled || string.IsNullOrEmpty(profileId)) return false;
            int index = FindProfileIndex(profileId);
            if (index < 0) return false;
            AurexCharacterSocialReactionProfile profile = profiles[index];
            if (profile == null || Mathf.Clamp01(intensity01) < profile.minimumIntensity) return false;
            if (profile.requireTarget && target == null && !usePoint) return false;
            if (Time.time < nextAllowedTimes[index]) return false;
            if (conversationActive && profile.priority <= conversationPriority) return false;
            if (activeProfile != null && profile.priority < activeProfile.priority) return false;

            Vector3 focusPosition = usePoint ? point : (target != null ? target.position : transform.position);
            if (profile.maximumDistance > 0f
                && (focusPosition - transform.position).sqrMagnitude > profile.maximumDistance * profile.maximumDistance)
                return false;

            if (conversationActive) EndConversation();
            if (activeProfile != null) FinishReaction();

            activeProfile = profile;
            activeTarget = target;
            activeWorldPoint = point;
            hasWorldPoint = usePoint;
            activeUntil = Time.time + Mathf.Max(0.1f, profile.focusDurationSeconds);
            nextAllowedTimes[index] = Time.time + Mathf.Max(0f, profile.cooldownSeconds);

            if (router != null && profile.lookAtStimulus)
            {
                if (usePoint) router.SetLookPoint(point);
                else if (target != null) router.SetLookTarget(target);
                if (profile.gesture != AurexCharacterGesture.None)
                    router.PlayGesture(profile.gesture, Mathf.Clamp(profile.preferredArmIndex, 0, 1), profile.focusDurationSeconds);
            }
            onReactionStarted.Invoke(profile.stimulus);
            return true;
        }

        private void FinishReaction()
        {
            if (activeProfile == null) return;
            AurexCharacterSocialStimulusType type = activeProfile.stimulus;
            bool clearFocus = activeProfile.clearFocusOnEnd;
            activeProfile = null;
            activeTarget = null;
            hasWorldPoint = false;
            activeUntil = 0f;
            if (clearFocus && !conversationActive && router != null) router.ClearLookTarget();
            onReactionFinished.Invoke(type);
        }

        private int FindProfileIndex(string profileId)
        {
            if (profiles == null) return -1;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && string.Equals(profiles[i].profileId, profileId, StringComparison.Ordinal))
                    return i;
            return -1;
        }

        private void ResizeCooldowns()
        {
            float[] resized = new float[profiles != null ? profiles.Length : 0];
            int count = Mathf.Min(resized.Length, nextAllowedTimes.Length);
            for (int i = 0; i < count; i++) resized[i] = nextAllowedTimes[i];
            nextAllowedTimes = resized;
        }

        private void OnDisable()
        {
            if (conversationActive) EndConversation();
            if (activeProfile != null) FinishReaction();
        }
    }
}
using System;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    public enum AurexCharacterInteractionOutcome
    {
        Succeeded, Failed, Blocked, Cancelled, Interrupted
    }

    [Serializable]
    public sealed class AurexCharacterInteractionOutcomeProfile
    {
        public AurexCharacterInteractionType interactionType = AurexCharacterInteractionType.Custom;
        public AurexCharacterGesture successGesture = AurexCharacterGesture.Nod;
        public AurexCharacterGesture failureGesture = AurexCharacterGesture.Shrug;
        public AurexCharacterGesture blockedGesture = AurexCharacterGesture.Deny;
        public AurexCharacterGesture cancelledGesture = AurexCharacterGesture.None;
        public AurexCharacterExpression successExpression = AurexCharacterExpression.Smile;
        public AurexCharacterExpression failureExpression = AurexCharacterExpression.Sad;
        public AurexCharacterExpression blockedExpression = AurexCharacterExpression.Focused;
        public AurexCharacterExpression cancelledExpression = AurexCharacterExpression.Neutral;
        [Range(0.1f, 6f)] public float successDuration = 1.15f;
        [Range(0.1f, 6f)] public float failureDuration = 1.25f;
        [Range(0.1f, 6f)] public float blockedDuration = 0.9f;
        [Range(0.1f, 6f)] public float cancelledDuration = 0.7f;
        [Range(0f, 1f)] public float expressionIntensity = 0.75f;
        [Range(0, 1)] public int preferredArm = 1;
        public bool lookAtTarget = true;
        public AudioClip successAudio;
        public AudioClip failureAudio;
        public AudioClip blockedAudio;
        public AudioClip cancelledAudio;
        [Range(0f, 1f)] public float audioVolume = 0.75f;
    }

    [Serializable]
    public sealed class AurexCharacterInteractionOutcomeEvent : UnityEvent<AurexWorldInteractable, AurexCharacterInteractionOutcome> { }

    /// <summary>
    /// Converts interaction lifecycle results into a short character gesture, expression and optional
    /// audio response. It listens to the animation action bridge for automatic success/cancel results;
    /// gameplay can explicitly report failure or blocked outcomes as needed.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(900)]
    public sealed class AurexCharacterInteractionOutcomeDriver : MonoBehaviour
    {
        [SerializeField] private AurexCharacterInteractionOutcomeProfile[] profiles = new AurexCharacterInteractionOutcomeProfile[0];
        [SerializeField] private AurexCharacterGesture fallbackSuccessGesture = AurexCharacterGesture.Nod;
        [SerializeField] private AurexCharacterGesture fallbackFailureGesture = AurexCharacterGesture.Shrug;
        [SerializeField] private AurexCharacterGesture fallbackBlockedGesture = AurexCharacterGesture.Deny;
        [SerializeField] private AurexCharacterExpression fallbackSuccessExpression = AurexCharacterExpression.Smile;
        [SerializeField] private AurexCharacterExpression fallbackFailureExpression = AurexCharacterExpression.Sad;
        [SerializeField] private AurexCharacterExpression fallbackBlockedExpression = AurexCharacterExpression.Focused;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AurexCharacterInteractionOutcomeEvent onOutcome = new AurexCharacterInteractionOutcomeEvent();

        private AurexCharacterInteractionActionBridge actionBridge;
        private AurexCharacterMotionStateRouter router;
        private AurexCharacterConditionResponseDriver conditionResponse;
        private bool subscribed;
        private bool initialized;

        public AurexCharacterInteractionOutcomeEvent OnOutcome => onOutcome;

        public void Initialize(AurexCharacterInteractionActionBridge bridge,
            AurexCharacterMotionStateRouter motionRouter,
            AurexCharacterConditionResponseDriver conditionDriver)
        {
            Unsubscribe();
            actionBridge = bridge != null ? bridge : GetComponent<AurexCharacterInteractionActionBridge>();
            router = motionRouter != null ? motionRouter : GetComponent<AurexCharacterMotionStateRouter>();
            conditionResponse = conditionDriver != null ? conditionDriver : GetComponent<AurexCharacterConditionResponseDriver>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            initialized = true;
            Subscribe();
        }

        public bool RegisterProfile(AurexCharacterInteractionOutcomeProfile profile)
        {
            if (profile == null) return false;
            AurexCharacterInteractionOutcomeProfile[] current = profiles ?? new AurexCharacterInteractionOutcomeProfile[0];
            for (int i = 0; i < current.Length; i++)
            {
                if (current[i] == null || current[i].interactionType != profile.interactionType) continue;
                current[i] = profile;
                profiles = current;
                return true;
            }
            AurexCharacterInteractionOutcomeProfile[] expanded = new AurexCharacterInteractionOutcomeProfile[current.Length + 1];
            Array.Copy(current, expanded, current.Length);
            expanded[expanded.Length - 1] = profile;
            profiles = expanded;
            return true;
        }

        public bool UnregisterProfile(AurexCharacterInteractionType type)
        {
            if (profiles == null) return false;
            int keep = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && profiles[i].interactionType != type) keep++;
            if (keep == profiles.Length) return false;
            AurexCharacterInteractionOutcomeProfile[] reduced = new AurexCharacterInteractionOutcomeProfile[keep];
            int index = 0;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && profiles[i].interactionType != type) reduced[index++] = profiles[i];
            profiles = reduced;
            return true;
        }

        public void ReportOutcome(AurexWorldInteractable target, AurexCharacterInteractionOutcome outcome)
        {
            AurexCharacterInteractionType type = target != null
                ? target.InteractionType : AurexCharacterInteractionType.Custom;
            AurexCharacterInteractionOutcomeProfile profile = FindProfile(type);
            AurexCharacterGesture gesture;
            AurexCharacterExpression expression;
            AudioClip clip;
            float duration;
            float intensity = profile != null ? profile.expressionIntensity : 0.75f;
            int arm = profile != null ? Mathf.Clamp(profile.preferredArm, 0, 1) : 1;
            bool lookAtTarget = profile == null || profile.lookAtTarget;
            float volume = profile != null ? profile.audioVolume : 0.75f;
            ResolveResponse(profile, outcome, out gesture, out expression, out clip, out duration);

            if (router != null)
            {
                if (gesture != AurexCharacterGesture.None) router.PlayGesture(gesture, arm, duration);
                if (lookAtTarget && target != null && target.FocusTarget != null) router.SetLookTarget(target.FocusTarget);
            }
            if (conditionResponse != null)
                conditionResponse.SetTemporaryExpression(expression, duration, intensity);
            if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
            onOutcome.Invoke(target, outcome);
        }

        private void Subscribe()
        {
            if (subscribed || actionBridge == null) return;
            actionBridge.OnSequenceCompleted.AddListener(HandleSequenceCompleted);
            actionBridge.OnSequenceCancelled.AddListener(HandleSequenceCancelled);
            subscribed = true;
        }

        private void HandleSequenceCompleted(AurexWorldInteractable target)
        {
            ReportOutcome(target, AurexCharacterInteractionOutcome.Succeeded);
        }

        private void HandleSequenceCancelled(AurexWorldInteractable target)
        {
            ReportOutcome(target, AurexCharacterInteractionOutcome.Cancelled);
        }

        private void ResolveResponse(AurexCharacterInteractionOutcomeProfile profile,
            AurexCharacterInteractionOutcome outcome, out AurexCharacterGesture gesture,
            out AurexCharacterExpression expression, out AudioClip clip, out float duration)
        {
            gesture = AurexCharacterGesture.None;
            expression = AurexCharacterExpression.Neutral;
            clip = null;
            duration = 0.8f;
            switch (outcome)
            {
                case AurexCharacterInteractionOutcome.Succeeded:
                    gesture = profile != null ? profile.successGesture : fallbackSuccessGesture;
                    expression = profile != null ? profile.successExpression : fallbackSuccessExpression;
                    clip = profile != null ? profile.successAudio : null;
                    duration = profile != null ? profile.successDuration : 1.1f;
                    break;
                case AurexCharacterInteractionOutcome.Failed:
                    gesture = profile != null ? profile.failureGesture : fallbackFailureGesture;
                    expression = profile != null ? profile.failureExpression : fallbackFailureExpression;
                    clip = profile != null ? profile.failureAudio : null;
                    duration = profile != null ? profile.failureDuration : 1.2f;
                    break;
                case AurexCharacterInteractionOutcome.Blocked:
                    gesture = profile != null ? profile.blockedGesture : fallbackBlockedGesture;
                    expression = profile != null ? profile.blockedExpression : fallbackBlockedExpression;
                    clip = profile != null ? profile.blockedAudio : null;
                    duration = profile != null ? profile.blockedDuration : 0.9f;
                    break;
                case AurexCharacterInteractionOutcome.Cancelled:
                case AurexCharacterInteractionOutcome.Interrupted:
                    gesture = profile != null ? profile.cancelledGesture : AurexCharacterGesture.None;
                    expression = profile != null ? profile.cancelledExpression : AurexCharacterExpression.Neutral;
                    clip = profile != null ? profile.cancelledAudio : null;
                    duration = profile != null ? profile.cancelledDuration : 0.7f;
                    break;
            }
        }

        private AurexCharacterInteractionOutcomeProfile FindProfile(AurexCharacterInteractionType type)
        {
            if (profiles == null) return null;
            for (int i = 0; i < profiles.Length; i++)
                if (profiles[i] != null && profiles[i].interactionType == type) return profiles[i];
            return null;
        }

        private void Unsubscribe()
        {
            if (!subscribed || actionBridge == null) return;
            actionBridge.OnSequenceCompleted.RemoveListener(HandleSequenceCompleted);
            actionBridge.OnSequenceCancelled.RemoveListener(HandleSequenceCancelled);
            subscribed = false;
        }

        private void OnEnable()
        {
            if (initialized) Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }
    }
}
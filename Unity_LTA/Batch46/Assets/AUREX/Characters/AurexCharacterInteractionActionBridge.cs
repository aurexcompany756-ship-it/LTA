using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [System.Serializable]
    public sealed class AurexCharacterInteractionActionEvent : UnityEvent<AurexWorldInteractable> { }

    [System.Serializable]
    public sealed class AurexCharacterInteractionActionProgressEvent : UnityEvent<float> { }

    /// <summary>
    /// Animation-event bridge for contextual world actions. It separates hand contact, action commit
    /// and sequence completion so gameplay changes occur at an authored animation moment.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(899)]
    public sealed class AurexCharacterInteractionActionBridge : MonoBehaviour
    {
        [Header("Animation timing")]
        [SerializeField] private bool useAnimationEvents = true;
        [SerializeField] private bool autoAdvanceWhenEventsAreDisabled = true;
        [SerializeField, Min(0.01f)] private float fallbackActionCommitDelay = 0.28f;
        [SerializeField, Min(0.05f)] private float fallbackCompleteDelay = 1.15f;
        [SerializeField, Min(0.5f)] private float reservationLeaseSeconds = 4f;
        [SerializeField, Min(1f)] private float maximumSequenceDurationSeconds = 12f;
        [SerializeField] private AurexCharacterInteractionActionEvent onSequenceStarted = new AurexCharacterInteractionActionEvent();
        [SerializeField] private AurexCharacterInteractionActionEvent onActionCommitted = new AurexCharacterInteractionActionEvent();
        [SerializeField] private AurexCharacterInteractionActionEvent onSequenceCompleted = new AurexCharacterInteractionActionEvent();
        [SerializeField] private AurexCharacterInteractionActionEvent onSequenceCancelled = new AurexCharacterInteractionActionEvent();
        [SerializeField] private AurexCharacterInteractionActionProgressEvent onSequenceProgress = new AurexCharacterInteractionActionProgressEvent();

        private AurexCharacterContextInteractionDriver contextInteractions;
        private AurexWorldInteractable activeTarget;
        private float elapsed;
        private bool sequenceActive;
        private bool actionCommitted;

        public bool IsSequenceActive => sequenceActive;
        public bool IsActionCommitted => actionCommitted;
        public AurexWorldInteractable ActiveTarget => activeTarget;
        public AurexCharacterInteractionActionEvent OnSequenceCompleted => onSequenceCompleted;
        public AurexCharacterInteractionActionEvent OnSequenceCancelled => onSequenceCancelled;

        public void Initialize(AurexCharacterContextInteractionDriver contextDriver,
            AurexCharacterMotionStateRouter motionRouter)
        {
            contextInteractions = contextDriver != null
                ? contextDriver : GetComponent<AurexCharacterContextInteractionDriver>();
            activeTarget = null;
            elapsed = 0f;
            sequenceActive = false;
            actionCommitted = false;
        }

        public bool BeginSequence(AurexWorldInteractable target)
        {
            if (sequenceActive || target == null || !target.IsAvailable
                || contextInteractions == null || !contextInteractions.IsBusy)
                return false;
            if (!target.TryReserve(transform, reservationLeaseSeconds)) return false;
            activeTarget = target;
            elapsed = 0f;
            actionCommitted = false;
            sequenceActive = true;
            onSequenceStarted.Invoke(activeTarget);
            onSequenceProgress.Invoke(0f);
            return true;
        }

        public void SetAnimationEventMode(bool enabled)
        {
            useAnimationEvents = enabled;
        }

        // Add this function to the reach/contact frame of the interaction animation clip.
        public void AnimationEvent_ReachContact()
        {
            if (!sequenceActive) return;
            if (contextInteractions != null) contextInteractions.MarkPerforming();
            SetProgress(0.25f);
        }

        // Add this function to the frame where the hand actually presses, grabs, turns or activates.
        public bool AnimationEvent_ActionCommit()
        {
            return CommitAction();
        }

        public void AnimationEvent_SetProgress(float normalizedProgress)
        {
            if (!sequenceActive) return;
            SetProgress(normalizedProgress);
        }

        // Add this function to the final release/settle frame of the animation clip.
        public void AnimationEvent_Complete()
        {
            CompleteSequence();
        }

        // Add this function to any interruption or abort animation/state transition.
        public void AnimationEvent_Cancel()
        {
            CancelSequence();
        }

        public bool CommitAction()
        {
            if (!sequenceActive || actionCommitted || activeTarget == null || !activeTarget.IsAvailable)
                return false;
            actionCommitted = true;
            activeTarget.NotifyActionCommitted();
            onActionCommitted.Invoke(activeTarget);
            if (contextInteractions != null) contextInteractions.SetProgress(0.72f);
            onSequenceProgress.Invoke(0.72f);
            return true;
        }

        public void CompleteSequence()
        {
            if (!sequenceActive) return;
            if (!actionCommitted && !CommitAction())
            {
                CancelSequence();
                return;
            }
            AurexWorldInteractable completed = activeTarget;
            if (contextInteractions != null) contextInteractions.CompleteInteraction(true);
            if (completed != null) completed.NotifyCompleted();
            onSequenceProgress.Invoke(1f);
            onSequenceCompleted.Invoke(completed);
            ResetSequence();
        }

        public void CancelSequence()
        {
            if (!sequenceActive) return;
            AurexWorldInteractable cancelled = activeTarget;
            if (contextInteractions != null) contextInteractions.CancelInteraction();
            if (cancelled != null) cancelled.NotifyCancelled();
            onSequenceCancelled.Invoke(cancelled);
            ResetSequence();
        }

        private void Update()
        {
            if (!sequenceActive) return;
            elapsed += Time.deltaTime;
            if (elapsed >= Mathf.Max(1f, maximumSequenceDurationSeconds))
            {
                CancelSequence();
                return;
            }
            if (activeTarget == null || !activeTarget.IsAvailable
                || !activeTarget.RefreshReservation(transform, reservationLeaseSeconds))
            {
                CancelSequence();
                return;
            }
            if (useAnimationEvents || !autoAdvanceWhenEventsAreDisabled) return;
            if (!actionCommitted && elapsed >= fallbackActionCommitDelay) CommitAction();
            if (sequenceActive && elapsed >= Mathf.Max(fallbackCompleteDelay, fallbackActionCommitDelay + 0.02f))
                CompleteSequence();
        }

        private void SetProgress(float value)
        {
            float normalized = Mathf.Clamp01(value);
            if (contextInteractions != null) contextInteractions.SetProgress(normalized);
            onSequenceProgress.Invoke(normalized);
        }

        private void ResetSequence()
        {
            if (activeTarget != null) activeTarget.ReleaseReservation(transform);
            sequenceActive = false;
            actionCommitted = false;
            elapsed = 0f;
            activeTarget = null;
        }

        private void OnDisable()
        {
            if (sequenceActive) CancelSequence();
        }
    }
}
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [DisallowMultipleComponent]
    public sealed class AurexWorldInteractable : MonoBehaviour
    {
        [Header("Interaction identity")]
        [SerializeField] private string interactionId = "interact.default";
        [SerializeField] private AurexCharacterInteractionType interactionType = AurexCharacterInteractionType.Custom;
        [SerializeField] private string displayName = "Object";
        [SerializeField] private string prompt = "Interact";
        [Header("Target anchors")]
        [SerializeField] private Transform interactionAnchor;
        [SerializeField] private Transform focusAnchor;
        [SerializeField] private Collider[] interactionColliders;
        [Header("Detection rules")]
        [SerializeField] private bool available = true;
        [SerializeField, Range(-10, 10)] private int priority;
        [SerializeField, Min(0.25f)] private float maximumDistance = 2.8f;
        [SerializeField, Range(5f, 180f)] private float maximumViewAngle = 100f;
        [SerializeField] private bool requireLineOfSight = true;
        [SerializeField] private AurexWorldInteractableEvent onFocused = new AurexWorldInteractableEvent();
        [SerializeField] private AurexWorldInteractableEvent onUnfocused = new AurexWorldInteractableEvent();
        [SerializeField] private AurexWorldInteractableEvent onInteractionRequested = new AurexWorldInteractableEvent();
        [SerializeField] private AurexWorldInteractableEvent onActionCommitted = new AurexWorldInteractableEvent();
        [SerializeField] private AurexWorldInteractableEvent onCompleted = new AurexWorldInteractableEvent();
        [SerializeField] private AurexWorldInteractableEvent onCancelled = new AurexWorldInteractableEvent();

        public string InteractionId => interactionId;
        public AurexCharacterInteractionType InteractionType => interactionType;
        public string DisplayName => displayName;
        public string Prompt => prompt;
        public int Priority => priority;
        public float MaximumDistance => maximumDistance;
        public float MaximumViewAngle => maximumViewAngle;
        public bool RequireLineOfSight => requireLineOfSight;
        public bool IsAvailable => available && isActiveAndEnabled && gameObject.activeInHierarchy
            && !string.IsNullOrEmpty(interactionId);
        public Transform InteractionTarget => interactionAnchor != null ? interactionAnchor : transform;
        public Transform FocusTarget => focusAnchor != null ? focusAnchor : InteractionTarget;

        public Vector3 GetFocusPoint()
        {
            if (focusAnchor != null) return focusAnchor.position;
            if (interactionAnchor != null) return interactionAnchor.position;
            if (interactionColliders != null)
            {
                for (int i = 0; i < interactionColliders.Length; i++)
                    if (interactionColliders[i] != null && interactionColliders[i].enabled)
                        return interactionColliders[i].bounds.center;
            }
            return transform.position;
        }

        public void SetAvailable(bool value) { available = value; }
        public void SetPriority(int value) { priority = Mathf.Clamp(value, -10, 10); }
        public void SetPrompt(string title, string actionPrompt)
        {
            displayName = title ?? string.Empty;
            prompt = actionPrompt ?? string.Empty;
        }

        public void NotifyFocused(bool focused)
        {
            if (focused) onFocused.Invoke(this);
            else onUnfocused.Invoke(this);
        }

        public void NotifyInteractionRequested()
        {
            onInteractionRequested.Invoke(this);
        }

        public void NotifyActionCommitted()
        {
            onActionCommitted.Invoke(this);
        }

        public void NotifyCompleted()
        {
            onCompleted.Invoke(this);
        }

        public void NotifyCancelled()
        {
            onCancelled.Invoke(this);
        }
    }

    [System.Serializable]
    public sealed class AurexWorldInteractableEvent : UnityEvent<AurexWorldInteractable> { }
}
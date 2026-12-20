using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [System.Serializable]
    public sealed class AurexCharacterInteractionFocusEvent : UnityEvent<AurexWorldInteractable> { }

    [System.Serializable]
    public sealed class AurexCharacterInteractionPromptEvent : UnityEvent<string, string> { }

    /// <summary>
    /// Finds nearby world interactables without allocating per frame, scores them by range,
    /// view direction, priority and line of sight, then starts the matching contextual profile.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(885)]
    public sealed class AurexCharacterInteractionSensorDriver : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField, Min(0.5f)] private float scanRadius = 3.25f;
        [SerializeField, Range(0.03f, 0.5f)] private float scanInterval = 0.12f;
        [SerializeField, Range(8, 128)] private int overlapCapacity = 64;
        [SerializeField] private LayerMask interactableLayers = ~0;
        [SerializeField] private LayerMask lineOfSightMask = ~0;
        [SerializeField, Range(0f, 0.5f)] private float targetSurfacePadding = 0.08f;
        [SerializeField, Range(0f, 1f)] private float distanceWeight = 0.45f;
        [SerializeField, Range(0f, 1f)] private float viewWeight = 0.35f;
        [SerializeField, Range(0f, 1f)] private float priorityWeight = 0.20f;
        [Header("Presentation")]
        [SerializeField] private bool maintainGazeOnFocusedTarget = true;
        [SerializeField] private AurexCharacterInteractionFocusEvent onFocusChanged = new AurexCharacterInteractionFocusEvent();
        [SerializeField] private AurexCharacterInteractionPromptEvent onPromptChanged = new AurexCharacterInteractionPromptEvent();
        [SerializeField] private AurexCharacterInteractionFocusEvent onInteractionStarted = new AurexCharacterInteractionFocusEvent();

        private AurexCharacterContextInteractionDriver contextInteractions;
        private AurexCharacterMotionStateRouter router;
        private AurexCharacterInteractionActionBridge actionBridge;
        private Transform characterRoot;
        private Camera viewCamera;
        private Collider[] overlapBuffer;
        private RaycastHit[] rayBuffer;
        private Collider[] selfColliders;
        private readonly List<AurexWorldInteractable> candidates = new List<AurexWorldInteractable>(64);
        private readonly HashSet<AurexWorldInteractable> uniqueCandidates = new HashSet<AurexWorldInteractable>();
        private AurexWorldInteractable focused;
        private float nextScanAt;
        private bool inputQueued;
        private bool initialized;

        public AurexWorldInteractable FocusedInteractable => focused;
        public bool HasFocus => focused != null && focused.IsAvailable;
        public bool CanInteract => HasFocus && !focused.IsReservedByOther(characterRoot) && contextInteractions != null && !contextInteractions.IsBusy;

        public void Initialize(AurexCharacterContextInteractionDriver interactionDriver,
            AurexCharacterMotionStateRouter motionRouter, Transform root, Camera cameraOverride = null,
            AurexCharacterInteractionActionBridge actionBridgeOverride = null)
        {
            contextInteractions = interactionDriver != null
                ? interactionDriver : GetComponent<AurexCharacterContextInteractionDriver>();
            router = motionRouter != null ? motionRouter : GetComponent<AurexCharacterMotionStateRouter>();
            actionBridge = actionBridgeOverride != null ? actionBridgeOverride : GetComponent<AurexCharacterInteractionActionBridge>();
            characterRoot = root != null ? root : transform;
            viewCamera = cameraOverride != null ? cameraOverride : ResolveCamera(characterRoot);
            overlapBuffer = new Collider[Mathf.Clamp(overlapCapacity, 8, 128)];
            rayBuffer = new RaycastHit[24];
            selfColliders = characterRoot.GetComponentsInChildren<Collider>(true);
            candidates.Clear();
            uniqueCandidates.Clear();
            focused = null;
            nextScanAt = 0f;
            initialized = true;
        }

        public void SetViewCamera(Camera cameraOverride)
        {
            viewCamera = cameraOverride != null ? cameraOverride : ResolveCamera(characterRoot);
        }

        public void RequestInteract()
        {
            inputQueued = true;
        }

        public bool TryBeginFocusedInteraction()
        {
            if (!CanInteract) return false;
            AurexWorldInteractable selected = focused;
            if (!selected.IsAvailable || selected.IsReservedByOther(characterRoot)) return false;
            bool started = contextInteractions.BeginInteraction(
                selected.InteractionId, selected.InteractionTarget);
            if (!started) return false;
            if (actionBridge != null && !actionBridge.BeginSequence(selected))
            {
                contextInteractions.CancelInteraction();
                return false;
            }
            selected.NotifyInteractionRequested();
            onInteractionStarted.Invoke(selected);
            return true;
        }

        public void ClearFocus()
        {
            SetFocus(null);
        }

        private void Update()
        {
            if (!initialized) return;
            if (contextInteractions != null && contextInteractions.IsBusy)
            {
                inputQueued = false;
                return;
            }

            if (Time.unscaledTime >= nextScanAt)
            {
                nextScanAt = Time.unscaledTime + Mathf.Max(0.03f, scanInterval);
                ScanForBestCandidate();
            }

            if (inputQueued)
            {
                inputQueued = false;
                TryBeginFocusedInteraction();
            }
        }

        private void ScanForBestCandidate()
        {
            if (characterRoot == null || viewCamera == null)
            {
                SetFocus(null);
                return;
            }

            candidates.Clear();
            uniqueCandidates.Clear();
            int hitCount = Physics.OverlapSphereNonAlloc(characterRoot.position, scanRadius,
                overlapBuffer, interactableLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = overlapBuffer[i];
                if (hit == null) continue;
                AurexWorldInteractable interactable = hit.GetComponentInParent<AurexWorldInteractable>();
                if (interactable == null || !interactable.IsAvailable) continue;
                if (uniqueCandidates.Add(interactable)) candidates.Add(interactable);
            }

            AurexWorldInteractable best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < candidates.Count; i++)
            {
                AurexWorldInteractable candidate = candidates[i];
                if (!TryScore(candidate, out float score)) continue;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }
            SetFocus(best);
        }

        private bool TryScore(AurexWorldInteractable candidate, out float score)
        {
            score = float.NegativeInfinity;
            if (candidate == null || !candidate.IsAvailable || candidate.IsReservedByOther(characterRoot)) return false;
            Vector3 point = candidate.GetFocusPoint();
            Vector3 toPoint = point - viewCamera.transform.position;
            float viewDistance = toPoint.magnitude;
            float rootDistance = Vector3.Distance(characterRoot.position, point);
            float allowedDistance = Mathf.Min(scanRadius, candidate.MaximumDistance);
            if (rootDistance > allowedDistance || viewDistance < 0.001f) return false;

            Vector3 direction = toPoint / viewDistance;
            float dot = Vector3.Dot(viewCamera.transform.forward, direction);
            float minimumDot = Mathf.Cos(Mathf.Clamp(candidate.MaximumViewAngle, 5f, 180f) * Mathf.Deg2Rad);
            if (dot < minimumDot) return false;
            if (candidate.RequireLineOfSight && !HasLineOfSight(point, viewDistance, candidate)) return false;

            float distanceScore = 1f - Mathf.Clamp01(rootDistance / Mathf.Max(0.25f, allowedDistance));
            float viewScore = Mathf.InverseLerp(minimumDot, 1f, dot);
            float priorityScore = Mathf.InverseLerp(-10f, 10f, candidate.Priority);
            score = distanceScore * distanceWeight + viewScore * viewWeight + priorityScore * priorityWeight;
            return true;
        }

        private bool HasLineOfSight(Vector3 targetPoint, float viewDistance, AurexWorldInteractable candidate)
        {
            Vector3 origin = viewCamera.transform.position;
            Vector3 direction = (targetPoint - origin).normalized;
            int count = Physics.RaycastNonAlloc(origin, direction, rayBuffer,
                Mathf.Max(0f, viewDistance - targetSurfacePadding), lineOfSightMask,
                QueryTriggerInteraction.Ignore);
            if (count >= rayBuffer.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Collider hit = rayBuffer[i].collider;
                if (hit == null || IsSelfCollider(hit)) continue;
                if (hit.transform == candidate.transform || hit.transform.IsChildOf(candidate.transform)) continue;
                AurexWorldInteractable parentInteractable = hit.GetComponentInParent<AurexWorldInteractable>();
                if (parentInteractable == candidate) continue;
                if (rayBuffer[i].distance < viewDistance - targetSurfacePadding) return false;
            }
            return true;
        }

        private bool IsSelfCollider(Collider candidate)
        {
            if (candidate == null) return false;
            for (int i = 0; i < selfColliders.Length; i++)
                if (selfColliders[i] == candidate) return true;
            return candidate.transform == characterRoot || candidate.transform.IsChildOf(characterRoot);
        }

        private void SetFocus(AurexWorldInteractable next)
        {
            if (focused == next) return;
            AurexWorldInteractable previous = focused;
            focused = next;
            if (previous != null) previous.NotifyFocused(false);
            if (next != null) next.NotifyFocused(true);
            onFocusChanged.Invoke(next);
            onPromptChanged.Invoke(next != null ? next.DisplayName : string.Empty,
                next != null ? next.Prompt : string.Empty);
            if (maintainGazeOnFocusedTarget && router != null && (contextInteractions == null || !contextInteractions.IsBusy))
            {
                if (next != null) router.SetLookTarget(next.FocusTarget);
                else router.ClearLookTarget();
            }
        }

        private static Camera ResolveCamera(Transform root)
        {
            if (root != null)
            {
                Camera child = root.GetComponentInChildren<Camera>(true);
                if (child != null) return child;
            }
            return Camera.main;
        }

        private void OnDisable()
        {
            inputQueued = false;
            SetFocus(null);
        }

        private void OnDrawGizmosSelected()
        {
            Transform root = characterRoot != null ? characterRoot : transform;
            Gizmos.DrawWireSphere(root.position, scanRadius);
        }
    }
}
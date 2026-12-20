using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [System.Serializable]
    public sealed class AurexSocialFocusEvent : UnityEvent<AurexSocialCharacterAgent> { }

    [System.Serializable]
    public sealed class AurexSocialPromptEvent : UnityEvent<string> { }

    /// <summary>
    /// Low-cost nearby social awareness: chooses a person to acknowledge, uses gaze with dwell/break
    /// timing to avoid staring, and exposes greeting/conversation actions for gameplay input.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(887)]
    public sealed class AurexCharacterSocialAwarenessDriver : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField, Min(1f)] private float awarenessRadius = 7f;
        [SerializeField, Range(0.05f, 1f)] private float scanInterval = 0.3f;
        [SerializeField, Range(8, 128)] private int overlapCapacity = 48;
        [SerializeField] private LayerMask socialLayers = ~0;
        [SerializeField, Range(10f, 180f)] private float maximumViewAngle = 135f;
        [SerializeField, Range(0f, 1f)] private float distanceWeight = 0.48f;
        [SerializeField, Range(0f, 1f)] private float viewWeight = 0.34f;
        [SerializeField, Range(0f, 1f)] private float friendlinessWeight = 0.18f;
        [Header("Natural gaze")]
        [SerializeField] private bool useAutomaticAcknowledgement = true;
        [SerializeField, Min(0.2f)] private float acknowledgementDwell = 0.9f;
        [SerializeField, Min(0.2f)] private float gazeHoldSeconds = 1.6f;
        [SerializeField, Min(0.1f)] private float gazeBreakSeconds = 2.4f;
        [SerializeField, Range(0f, 1f)] private float acknowledgementExpressionIntensity = 0.42f;
        [SerializeField] private AurexCharacterGesture greetingGesture = AurexCharacterGesture.Nod;
        [SerializeField] private AurexCharacterExpression greetingExpression = AurexCharacterExpression.Smile;
        [Header("Events")]
        [SerializeField] private AurexSocialFocusEvent onSocialFocusChanged = new AurexSocialFocusEvent();
        [SerializeField] private AurexSocialPromptEvent onSocialPromptChanged = new AurexSocialPromptEvent();
        [SerializeField] private AurexSocialFocusEvent onGreetingSent = new AurexSocialFocusEvent();
        [SerializeField] private AurexSocialFocusEvent onConversationStarted = new AurexSocialFocusEvent();
        [SerializeField] private AurexSocialFocusEvent onConversationEnded = new AurexSocialFocusEvent();

        private AurexCharacterMotionStateRouter router;
        private AurexCharacterConditionResponseDriver conditionResponse;
        private Transform characterRoot;
        private Camera viewCamera;
        private Collider[] overlapBuffer;
        private Collider[] selfColliders;
        private readonly List<AurexSocialCharacterAgent> candidates = new List<AurexSocialCharacterAgent>(48);
        private readonly HashSet<AurexSocialCharacterAgent> uniqueCandidates = new HashSet<AurexSocialCharacterAgent>();
        private AurexSocialCharacterAgent focusedAgent;
        private AurexSocialCharacterAgent greetedAgent;
        private float nextScanAt;
        private float dwellTimer;
        private float gazeUntil;
        private float nextAcknowledgementAt;
        private bool conversationActive;
        private bool externallyBusy;
        private bool initialized;

        public AurexSocialCharacterAgent FocusedAgent => focusedAgent;
        public bool HasSocialFocus => focusedAgent != null && focusedAgent.IsSociallyAvailable;
        public bool IsConversationActive => conversationActive;
        public bool CanGreet => HasSocialFocus && !conversationActive && !externallyBusy;

        public void Initialize(AurexCharacterMotionStateRouter motionRouter,
            AurexCharacterConditionResponseDriver conditionDriver, Transform root, Camera cameraOverride = null)
        {
            router = motionRouter != null ? motionRouter : GetComponent<AurexCharacterMotionStateRouter>();
            conditionResponse = conditionDriver != null ? conditionDriver : GetComponent<AurexCharacterConditionResponseDriver>();
            characterRoot = root != null ? root : transform;
            viewCamera = cameraOverride != null ? cameraOverride : ResolveCamera(characterRoot);
            overlapBuffer = new Collider[Mathf.Clamp(overlapCapacity, 8, 128)];
            selfColliders = characterRoot.GetComponentsInChildren<Collider>(true);
            candidates.Clear();
            uniqueCandidates.Clear();
            focusedAgent = null;
            greetedAgent = null;
            dwellTimer = 0f;
            gazeUntil = 0f;
            nextAcknowledgementAt = 0f;
            conversationActive = false;
            initialized = true;
        }

        public void SetViewCamera(Camera cameraOverride)
        {
            viewCamera = cameraOverride != null ? cameraOverride : ResolveCamera(characterRoot);
        }

        public void SetExternallyBusy(bool busy)
        {
            externallyBusy = busy;
            if (busy && !conversationActive) ClearSocialFocus();
        }

        public bool GreetFocused()
        {
            if (!CanGreet) return false;
            AurexSocialCharacterAgent target = focusedAgent;
            if (router != null)
            {
                router.PlayGesture(greetingGesture, 1, 0.95f);
                if (target.FocusTarget != null) router.SetLookTarget(target.FocusTarget);
            }
            if (conditionResponse != null)
                conditionResponse.SetTemporaryExpression(greetingExpression, 0.95f, acknowledgementExpressionIntensity);
            target.NotifyGreetingReceived();
            greetedAgent = target;
            gazeUntil = Time.unscaledTime + gazeHoldSeconds;
            nextAcknowledgementAt = Time.unscaledTime + gazeBreakSeconds;
            onGreetingSent.Invoke(target);
            return true;
        }

        public bool BeginConversation()
        {
            if (!CanGreet) return false;
            conversationActive = true;
            AurexSocialCharacterAgent target = focusedAgent;
            if (router != null)
            {
                router.SetInteracting(true);
                if (target.ConversationTarget != null) router.SetLookTarget(target.ConversationTarget);
            }
            target.NotifyConversationStarted();
            onConversationStarted.Invoke(target);
            onSocialPromptChanged.Invoke("Talking to " + target.DisplayName);
            return true;
        }

        public void EndConversation(bool accepted = true)
        {
            if (!conversationActive) return;
            AurexSocialCharacterAgent target = focusedAgent;
            conversationActive = false;
            if (router != null)
            {
                router.SetInteracting(false);
                if (target != null && target.IsSociallyAvailable && target.FocusTarget != null)
                    router.SetLookTarget(target.FocusTarget);
                else router.ClearLookTarget();
            }
            if (target != null) target.NotifyConversationEnded();
            onConversationEnded.Invoke(target);
            onSocialPromptChanged.Invoke(string.Empty);
            if (accepted && router != null) router.PlayGesture(AurexCharacterGesture.Nod, 1, 0.65f);
            gazeUntil = Time.unscaledTime + 0.4f;
        }

        public void ClearSocialFocus()
        {
            SetFocus(null);
        }

        private void Update()
        {
            if (!initialized || conversationActive || externallyBusy) return;
            if (Time.unscaledTime >= nextScanAt)
            {
                nextScanAt = Time.unscaledTime + Mathf.Max(0.05f, scanInterval);
                ScanForBestAgent();
            }
            UpdateAcknowledgement();
        }

        private void ScanForBestAgent()
        {
            if (characterRoot == null || viewCamera == null)
            {
                SetFocus(null);
                return;
            }

            candidates.Clear();
            uniqueCandidates.Clear();
            int hitCount = Physics.OverlapSphereNonAlloc(characterRoot.position, awarenessRadius,
                overlapBuffer, socialLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = overlapBuffer[i];
                if (hit == null || IsSelfCollider(hit)) continue;
                AurexSocialCharacterAgent agent = hit.GetComponentInParent<AurexSocialCharacterAgent>();
                if (agent == null || !agent.IsSociallyAvailable || agent.transform == characterRoot) continue;
                if (uniqueCandidates.Add(agent)) candidates.Add(agent);
            }

            AurexSocialCharacterAgent best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < candidates.Count; i++)
            {
                AurexSocialCharacterAgent candidate = candidates[i];
                if (!TryScore(candidate, out float score)) continue;
                if (score > bestScore) { bestScore = score; best = candidate; }
            }
            SetFocus(best);
        }

        private bool TryScore(AurexSocialCharacterAgent candidate, out float score)
        {
            score = float.NegativeInfinity;
            if (candidate == null || !candidate.IsSociallyAvailable) return false;
            Vector3 point = candidate.FocusTarget != null ? candidate.FocusTarget.position : candidate.transform.position;
            Vector3 offset = point - viewCamera.transform.position;
            float distance = Vector3.Distance(characterRoot.position, point);
            if (distance < candidate.PersonalSpace * 0.45f || distance > awarenessRadius || offset.sqrMagnitude < 0.0001f)
                return false;
            float dot = Vector3.Dot(viewCamera.transform.forward, offset.normalized);
            float minimumDot = Mathf.Cos(maximumViewAngle * Mathf.Deg2Rad);
            if (dot < minimumDot) return false;
            float distanceScore = 1f - Mathf.Clamp01(distance / awarenessRadius);
            float viewScore = Mathf.InverseLerp(minimumDot, 1f, dot);
            float friendlyScore = Mathf.InverseLerp(-1f, 1f, candidate.Friendliness);
            score = distanceScore * distanceWeight + viewScore * viewWeight + friendlyScore * friendlinessWeight;
            return true;
        }

        private void UpdateAcknowledgement()
        {
            if (!useAutomaticAcknowledgement || focusedAgent == null) { dwellTimer = 0f; return; }
            if (Time.unscaledTime < nextAcknowledgementAt) return;
            dwellTimer += Time.deltaTime;
            if (dwellTimer < acknowledgementDwell) return;
            if (router != null && focusedAgent.FocusTarget != null)
                router.SetLookTarget(focusedAgent.FocusTarget);
            if (conditionResponse != null)
                conditionResponse.SetTemporaryExpression(greetingExpression, 0.55f, acknowledgementExpressionIntensity * 0.6f);
            gazeUntil = Time.unscaledTime + gazeHoldSeconds;
            nextAcknowledgementAt = Time.unscaledTime + gazeHoldSeconds + gazeBreakSeconds;
            dwellTimer = 0f;
            greetedAgent = focusedAgent;
        }

        private void SetFocus(AurexSocialCharacterAgent next)
        {
            if (focusedAgent == next) return;
            AurexSocialCharacterAgent previous = focusedAgent;
            focusedAgent = next;
            greetedAgent = null;
            dwellTimer = 0f;
            if (previous != null) previous.NotifyObserved(false);
            if (next != null) next.NotifyObserved(true);
            onSocialFocusChanged.Invoke(next);
            onSocialPromptChanged.Invoke(next != null ? "Greet " + next.DisplayName : string.Empty);
            if (router != null && !conversationActive)
            {
                if (next != null && next.FocusTarget != null) router.SetLookTarget(next.FocusTarget);
                else router.ClearLookTarget();
            }
        }

        private bool IsSelfCollider(Collider candidate)
        {
            if (candidate == null) return false;
            for (int i = 0; i < selfColliders.Length; i++)
                if (selfColliders[i] == candidate) return true;
            return candidate.transform == characterRoot || candidate.transform.IsChildOf(characterRoot);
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
            if (conversationActive) EndConversation(false);
            SetFocus(null);
        }

        private void OnDrawGizmosSelected()
        {
            Transform root = characterRoot != null ? characterRoot : transform;
            Gizmos.DrawWireSphere(root.position, awarenessRadius);
        }
    }
}
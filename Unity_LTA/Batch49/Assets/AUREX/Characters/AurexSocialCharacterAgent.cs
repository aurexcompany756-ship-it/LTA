using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [System.Serializable]
    public sealed class AurexSocialAgentEvent : UnityEvent<AurexSocialCharacterAgent> { }

    [DisallowMultipleComponent]
    public sealed class AurexSocialCharacterAgent : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string agentId = "npc.default";
        [SerializeField] private string displayName = "Person";
        [SerializeField] private string role = "Citizen";
        [Header("Social availability")]
        [SerializeField] private bool sociallyAvailable = true;
        [SerializeField, Range(-1f, 1f)] private float friendliness = 0.25f;
        [SerializeField, Min(0.5f)] private float personalSpace = 1.1f;
        [Header("Focus anchors")]
        [SerializeField] private Transform focusAnchor;
        [SerializeField] private Transform conversationAnchor;
        [SerializeField] private AurexSocialAgentEvent onObserved = new AurexSocialAgentEvent();
        [SerializeField] private AurexSocialAgentEvent onUnobserved = new AurexSocialAgentEvent();
        [SerializeField] private AurexSocialAgentEvent onGreetingReceived = new AurexSocialAgentEvent();
        [SerializeField] private AurexSocialAgentEvent onConversationStarted = new AurexSocialAgentEvent();
        [SerializeField] private AurexSocialAgentEvent onConversationEnded = new AurexSocialAgentEvent();

        public string AgentId => agentId;
        public string DisplayName => displayName;
        public string Role => role;
        public float Friendliness => friendliness;
        public float PersonalSpace => personalSpace;
        public bool IsSociallyAvailable => sociallyAvailable && isActiveAndEnabled && gameObject.activeInHierarchy;
        public Transform FocusTarget => focusAnchor != null ? focusAnchor : transform;
        public Transform ConversationTarget => conversationAnchor != null ? conversationAnchor : transform;

        public void SetSocialAvailability(bool value) { sociallyAvailable = value; }
        public void SetFriendliness(float value) { friendliness = Mathf.Clamp(value, -1f, 1f); }

        public void NotifyObserved(bool observed)
        {
            if (observed) onObserved.Invoke(this);
            else onUnobserved.Invoke(this);
        }

        public void NotifyGreetingReceived() { onGreetingReceived.Invoke(this); }
        public void NotifyConversationStarted() { onConversationStarted.Invoke(this); }
        public void NotifyConversationEnded() { onConversationEnded.Invoke(this); }
    }
}
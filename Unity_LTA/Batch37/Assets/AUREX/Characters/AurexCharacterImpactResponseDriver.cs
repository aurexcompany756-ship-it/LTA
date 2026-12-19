using UnityEngine;
using UnityEngine.Events;

namespace AUREX.Engine
{
    [System.Serializable]
    public sealed class AurexCharacterImpactEvent : UnityEvent<float> { }

    /// <summary>
    /// Landing/impact response hook for the player motor. Call ReportLanding from the motor
    /// after a grounded transition; the component maps impact strength to a brief expression
    /// and optional audio/event feedback.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterImpactResponseDriver : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float minimumLandingSpeed = 2.2f;
        [SerializeField, Min(0.05f)] private float hardLandingSpeed = 6.5f;
        [SerializeField, Min(0f)] private float eventCooldown = 0.28f;
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip softLandingClip;
        [SerializeField] private AudioClip hardLandingClip;
        [SerializeField, Range(0f, 1f)] private float softLandingVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float hardLandingVolume = 0.9f;
        [SerializeField] private AurexCharacterImpactEvent onLanding = new AurexCharacterImpactEvent();
        [SerializeField] private AurexCharacterImpactEvent onHardLanding = new AurexCharacterImpactEvent();

        private AurexCharacterConditionResponseDriver conditionResponse;
        private AurexCharacterBalanceDriver balance;
        private float nextAllowedAt;

        public void Initialize(AurexCharacterConditionResponseDriver response)
        {
            conditionResponse = response;
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        public void SetBalanceDriver(AurexCharacterBalanceDriver balanceDriver)
        {
            balance = balanceDriver;
        }

        public bool ReportLanding(float verticalImpactSpeed)
        {
            float impact = Mathf.Abs(verticalImpactSpeed);
            if (impact < minimumLandingSpeed || Time.time < nextAllowedAt) return false;
            nextAllowedAt = Time.time + eventCooldown;
            if (balance != null) balance.TriggerLandingImpact(impact);

            float severity = Mathf.InverseLerp(minimumLandingSpeed, Mathf.Max(minimumLandingSpeed + 0.01f, hardLandingSpeed), impact);
            float expressionIntensity = Mathf.Lerp(0.25f, 0.9f, severity);
            if (conditionResponse != null)
                conditionResponse.SetTemporaryExpression(AurexCharacterExpression.Focused,
                    Mathf.Lerp(0.22f, 0.55f, severity), expressionIntensity);

            if (severity >= 0.7f)
            {
                if (audioSource != null && hardLandingClip != null)
                    audioSource.PlayOneShot(hardLandingClip, hardLandingVolume);
                onHardLanding.Invoke(impact);
            }
            else if (audioSource != null && softLandingClip != null)
            {
                audioSource.PlayOneShot(softLandingClip, softLandingVolume);
            }

            onLanding.Invoke(impact);
            return true;
        }
    }
}
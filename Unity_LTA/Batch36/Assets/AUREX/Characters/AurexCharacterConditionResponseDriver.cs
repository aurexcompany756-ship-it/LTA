using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Central low-cost condition director. It translates stamina, health, stress and breath
    /// into the existing character presence and expression systems, avoiding isolated controllers.
    /// Actual gameplay values remain owned by the player/health/survival systems.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(835)]
    public sealed class AurexCharacterConditionResponseDriver : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float tiredStaminaThreshold = 0.24f;
        [SerializeField, Range(0f, 1f)] private float criticalHealthThreshold = 0.28f;
        [SerializeField, Range(0f, 1f)] private float angryStressThreshold = 0.76f;
        [SerializeField, Range(0f, 1f)] private float focusedStressThreshold = 0.38f;
        [SerializeField, Min(0f)] private float responseInterval = 0.12f;

        private AurexCharacterPresenceDriver presence;
        private AurexCharacterFacialExpressionDriver face;
        private AurexCharacterSurfaceResponseDriver surface;
        private AurexCharacterHairMotionDriver hair;
        private AurexCharacterClothMotionDriver cloth;
        private AurexCharacterHandPoseDriver hands;
        private float stamina = 1f;
        private float health = 1f;
        private float stress;
        private float breath = 1f;
        private bool underwater;
        private float nextUpdateAt;
        private float expressionOverrideUntil;
        private AurexCharacterExpression overrideExpression;
        private float overrideIntensity = 1f;
        private bool hasOverride;
        private AurexCharacterExpression lastExpression = AurexCharacterExpression.Neutral;

        public float Tension01 => Mathf.Clamp01(stress * 0.58f + (1f - stamina) * 0.24f + (1f - breath) * 0.18f);

        public void Initialize(AurexCharacterPresenceDriver presenceDriver,
            AurexCharacterFacialExpressionDriver facialDriver,
            AurexCharacterSurfaceResponseDriver surfaceDriver,
            AurexCharacterHairMotionDriver hairDriver,
            AurexCharacterClothMotionDriver clothDriver,
            AurexCharacterHandPoseDriver handPoseDriver)
        {
            presence = presenceDriver;
            face = facialDriver;
            surface = surfaceDriver;
            hair = hairDriver;
            cloth = clothDriver;
            hands = handPoseDriver;
            ApplyConditionResponse(true);
        }

        public void SetEnvironmentalState(Vector3 movementVelocity, Vector3 windDirection,
            float wind01, float wetness01, float dirt01, float snow01, bool isSwimming)
        {
            if (hair != null) hair.SetEnvironment(windDirection, wind01, wetness01, isSwimming);
            if (cloth != null) cloth.SetEnvironment(movementVelocity, windDirection, wind01, wetness01, isSwimming);
            if (surface != null) surface.SetSurfaceState(wetness01, dirt01, snow01);
        }

        public void TriggerHairGrooming(int groomingHandIndex, float strength01 = 0.75f)
        {
            if (hair != null) hair.TriggerGroomingMotion(strength01, groomingHandIndex == 0 ? -1 : 1);
            if (hands != null) hands.SetHandPose(groomingHandIndex, AurexCharacterHandPose.Open);
        }

        public void SetCondition(float stamina01, float health01, float stress01, float breath01, bool isUnderwater)
        {
            stamina = Mathf.Clamp01(stamina01);
            health = Mathf.Clamp01(health01);
            stress = Mathf.Clamp01(stress01);
            breath = Mathf.Clamp01(breath01);
            underwater = isUnderwater;
        }

        public void SetTemporaryExpression(AurexCharacterExpression expression, float durationSeconds, float intensity = 1f)
        {
            hasOverride = durationSeconds > 0f;
            overrideExpression = expression;
            overrideIntensity = Mathf.Clamp01(intensity);
            expressionOverrideUntil = Time.time + Mathf.Max(0f, durationSeconds);
            if (face != null) face.SetExpression(expression, overrideIntensity);
        }

        public void ClearTemporaryExpression()
        {
            hasOverride = false;
            ApplyConditionResponse(true);
        }

        public void SetDirtAndWetness(float dirt01, float wetness01, float snow01)
        {
            if (surface != null) surface.SetSurfaceState(wetness01, dirt01, snow01);
        }

        private void LateUpdate()
        {
            if (Time.time < nextUpdateAt) return;
            nextUpdateAt = Time.time + Mathf.Max(0.02f, responseInterval);
            if (hasOverride && Time.time >= expressionOverrideUntil) hasOverride = false;
            ApplyConditionResponse(false);
        }

        private void ApplyConditionResponse(bool force)
        {
            if (presence != null) presence.SetTension01(Tension01);
            if (face == null) return;

            if (hasOverride)
            {
                if (force || face.CurrentExpression != overrideExpression)
                    face.SetExpression(overrideExpression, overrideIntensity);
                return;
            }

            AurexCharacterExpression expression;
            float intensity;
            if (underwater || breath < 0.22f)
            {
                expression = AurexCharacterExpression.Focused;
                intensity = Mathf.Lerp(0.45f, 1f, 1f - breath);
            }
            else if (health <= criticalHealthThreshold)
            {
                expression = AurexCharacterExpression.Sad;
                intensity = Mathf.Lerp(0.45f, 1f, 1f - health);
            }
            else if (stamina <= tiredStaminaThreshold)
            {
                expression = AurexCharacterExpression.Tired;
                intensity = Mathf.Lerp(0.45f, 1f, 1f - stamina);
            }
            else if (stress >= angryStressThreshold)
            {
                expression = AurexCharacterExpression.Angry;
                intensity = Mathf.Lerp(0.5f, 1f, stress);
            }
            else if (stress >= focusedStressThreshold)
            {
                expression = AurexCharacterExpression.Focused;
                intensity = Mathf.InverseLerp(focusedStressThreshold, angryStressThreshold, stress);
            }
            else
            {
                expression = AurexCharacterExpression.Neutral;
                intensity = 1f;
            }

            if (force || expression != lastExpression || face.CurrentExpression != expression)
            {
                face.SetExpression(expression, intensity);
                lastExpression = expression;
            }
        }

        private void OnDisable()
        {
            hasOverride = false;
        }
    }
}
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Single gameplay-facing entry point for character presentation state. It fans movement,
    /// aiming, interaction, dialogue, environment and landing signals into the existing systems.
    /// Player motor code can call this component instead of managing every visual subsystem itself.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(875)]
    public sealed class AurexCharacterMotionStateRouter : MonoBehaviour
    {
        private AurexPlayerMotor playerMotor;
        private CharacterController characterController;
        private AurexCharacterAnimationSignalBridge animationSignals;
        private AurexCharacterFootstepDriver footsteps;
        private AurexCharacterBalanceDriver balance;
        private AurexCharacterPresenceDriver presence;
        private AurexCharacterHandPoseDriver handPose;
        private AurexCharacterConditionResponseDriver conditionResponse;
        private AurexCharacterImpactResponseDriver impactResponse;
        private AurexCharacterEyeFocusDriver eyeFocus;
        private AurexCharacterSpeechVisemeDriver speechVisemes;
        private AurexCharacterInjuryMobilityDriver injuryMobility;
        private AurexCharacterDamageResponseDriver damageResponse;
        private AurexCharacterInjuryLocomotionDriver injuryLocomotion;
        private AurexCharacterLocomotionPolishDriver locomotionPolish;
        private AurexCharacterAimPostureDriver aimPosture;

        private Vector3 externalVelocity;
        private float externalVerticalSpeed;
        private bool externalGrounded;
        private bool externalSprinting;
        private bool externalCrouching;
        private bool hasExternalMovement;
        private bool aiming;
        private bool interacting;
        private Vector3 previousPosition;
        private Vector3 cachedGroundNormal = Vector3.up;

        public bool HasExternalMovementState => hasExternalMovement;
        public Vector3 CurrentVelocity { get; private set; }
        public float CurrentMovementFactor => injuryMobility != null ? injuryMobility.MovementFactor : 1f;
        public float CurrentSprintFactor => injuryMobility != null ? injuryMobility.SprintFactor : 1f;
        public float CurrentGripFactor => injuryMobility != null ? injuryMobility.GripFactor : 1f;
        public float CurrentAimFactor => injuryMobility != null ? injuryMobility.AimFactor : 1f;
        public float CurrentAimStabilityFactor => CurrentAimFactor * (aimPosture != null ? aimPosture.AimStability01 : 1f);

        public void Initialize(Animator animator, CharacterController controller, AurexPlayerMotor motor,
            AurexCharacterAnimationSignalBridge animationBridge, AurexCharacterFootstepDriver footstepDriver,
            AurexCharacterBalanceDriver balanceDriver, AurexCharacterPresenceDriver presenceDriver,
            AurexCharacterHandPoseDriver handDriver, AurexCharacterConditionResponseDriver conditionDriver,
            AurexCharacterImpactResponseDriver impactDriver, AurexCharacterEyeFocusDriver eyeDriver,
            AurexCharacterSpeechVisemeDriver speechDriver, AurexCharacterInjuryMobilityDriver injuryDriver,
            AurexCharacterDamageResponseDriver damageDriver,
            AurexCharacterInjuryLocomotionDriver injuryLocomotionDriver,
            AurexCharacterLocomotionPolishDriver locomotionPolishDriver,
            AurexCharacterAimPostureDriver aimPostureDriver)
        {
            playerMotor = motor;
            characterController = controller;
            animationSignals = animationBridge != null ? animationBridge : GetComponent<AurexCharacterAnimationSignalBridge>();
            footsteps = footstepDriver != null ? footstepDriver : GetComponent<AurexCharacterFootstepDriver>();
            balance = balanceDriver != null ? balanceDriver : GetComponent<AurexCharacterBalanceDriver>();
            presence = presenceDriver != null ? presenceDriver : GetComponent<AurexCharacterPresenceDriver>();
            handPose = handDriver != null ? handDriver : GetComponent<AurexCharacterHandPoseDriver>();
            conditionResponse = conditionDriver != null ? conditionDriver : GetComponent<AurexCharacterConditionResponseDriver>();
            impactResponse = impactDriver != null ? impactDriver : GetComponent<AurexCharacterImpactResponseDriver>();
            eyeFocus = eyeDriver != null ? eyeDriver : GetComponent<AurexCharacterEyeFocusDriver>();
            speechVisemes = speechDriver != null ? speechDriver : GetComponent<AurexCharacterSpeechVisemeDriver>();
            injuryMobility = injuryDriver != null ? injuryDriver : GetComponent<AurexCharacterInjuryMobilityDriver>();
            damageResponse = damageDriver != null ? damageDriver : GetComponent<AurexCharacterDamageResponseDriver>();
            injuryLocomotion = injuryLocomotionDriver != null ? injuryLocomotionDriver : GetComponent<AurexCharacterInjuryLocomotionDriver>();
            locomotionPolish = locomotionPolishDriver != null ? locomotionPolishDriver : GetComponent<AurexCharacterLocomotionPolishDriver>();
            aimPosture = aimPostureDriver != null ? aimPostureDriver : GetComponent<AurexCharacterAimPostureDriver>();
            previousPosition = transform.position;
            RefreshAimInjuryFactors();
        }

        public void SetLocomotionState(Vector3 worldVelocity, float verticalSpeed, bool grounded,
            bool sprinting, bool crouching, bool swimming)
        {
            externalVelocity = worldVelocity;
            externalVerticalSpeed = verticalSpeed;
            externalGrounded = grounded;
            externalSprinting = sprinting;
            externalCrouching = crouching;
            hasExternalMovement = true;
            ApplyMovement(worldVelocity, verticalSpeed, grounded, sprinting, crouching, swimming);
        }

        public void UseAutomaticMovementSampling()
        {
            hasExternalMovement = false;
            if (footsteps != null) footsteps.UseAutomaticMovementSampling();
            if (balance != null) balance.UseRootMotionSampling();
            if (locomotionPolish != null) locomotionPolish.UseRootMotionSampling();
        }

        public void SetInjuryPresentationEnabled(bool enabled)
        {
            if (injuryLocomotion != null) injuryLocomotion.SetPresentationEnabled(enabled);
        }

        public void SetTurnInput(float signedTurn01)
        {
            if (locomotionPolish != null) locomotionPolish.SetTurnInput(signedTurn01);
        }

        public void ReportStopImpulse(float strength01)
        {
            if (locomotionPolish != null) locomotionPolish.ReportStopImpulse(strength01);
        }

        public void SetMovementMode(bool sprinting, bool crouching)
        {
            externalSprinting = sprinting;
            externalCrouching = crouching;
        }

        public void SetAiming(bool value)
        {
            aiming = value;
            if (animationSignals != null) animationSignals.SetAiming(value);
            if (aimPosture != null) aimPosture.SetAiming(value);
            if (locomotionPolish != null) locomotionPolish.SetAiming(value);
        }

        public void SetInteracting(bool value)
        {
            interacting = value;
            if (animationSignals != null) animationSignals.SetInteractionState(value);
            if (presence != null) presence.SetReachBusy(value);
            if (locomotionPolish != null) locomotionPolish.SetInteracting(value);
        }

        public void PlayGesture(AurexCharacterGesture gesture, int preferredArm = 1, float durationSeconds = -1f)
        {
            if (presence != null) presence.PlayGesture(gesture, preferredArm, durationSeconds);
        }

        public bool SetHandPose(int handIndex, AurexCharacterHandPose pose)
        {
            return handPose != null && handPose.SetHandPose(handIndex, pose);
        }

        public void SetLookTarget(Transform target)
        {
            if (eyeFocus != null) eyeFocus.SetLookTarget(target);
            else if (presence != null) presence.SetLookTarget(target);
        }

        public void SetLookPoint(Vector3 worldPoint)
        {
            if (eyeFocus != null) eyeFocus.SetLookPoint(worldPoint);
            else if (presence != null) presence.SetLookPoint(worldPoint);
        }

        public void ClearLookTarget()
        {
            if (eyeFocus != null) eyeFocus.ClearLookTarget();
            else if (presence != null) presence.ClearLookTarget();
        }

        public void SetSpeechViseme(AurexCharacterViseme viseme, float intensity01 = 1f)
        {
            if (speechVisemes != null) speechVisemes.SetViseme(viseme, intensity01);
        }

        public bool SetSpeechViseme(string phonemeName, float intensity01 = 1f)
        {
            return speechVisemes != null && speechVisemes.SetViseme(phonemeName, intensity01);
        }

        public void SetSpeechAmplitude(float amplitude01)
        {
            if (speechVisemes != null) speechVisemes.SetSpeechAmplitude(amplitude01);
        }

        public void SetSpeechSilence()
        {
            if (speechVisemes != null) speechVisemes.SetSilence();
        }

        public void SetCondition(float stamina01, float health01, float stress01, float breath01, bool underwater)
        {
            if (conditionResponse != null)
                conditionResponse.SetCondition(stamina01, health01, stress01, breath01, underwater);
            if (aimPosture != null) aimPosture.SetCondition(stamina01, stress01, breath01);
            RefreshAimInjuryFactors();
        }

        public void SetEnvironment(Vector3 movementVelocity, Vector3 windDirection, float wind01,
            float wetness01, float dirt01, float snow01, bool swimming)
        {
            if (conditionResponse != null)
                conditionResponse.SetEnvironmentalState(movementVelocity, windDirection, wind01,
                    wetness01, dirt01, snow01, swimming);
        }

        public void SetAimInput(Vector2 input)
        {
            if (aimPosture != null) aimPosture.SetAimInput(input);
        }

        public void SetWeaponAimPivot(Transform weaponPivot)
        {
            if (aimPosture != null) aimPosture.SetWeaponPivot(weaponPivot);
        }

        public void ReportShotRecoil(float strength01, Vector3 localKickDirection)
        {
            if (aimPosture != null) aimPosture.ApplyShotRecoil(strength01, localKickDirection);
        }

        public void SetGroundNormal(Vector3 normal)
        {
            if (normal.sqrMagnitude < 0.0001f) return;
            cachedGroundNormal = normal.normalized;
            if (balance != null) balance.SetGroundNormal(cachedGroundNormal);
        }

        public void SetCarryingLoad(float load01)
        {
            if (balance != null) balance.SetCarryingLoad01(load01);
        }

        public bool ReportLanding(float verticalImpactSpeed)
        {
            return impactResponse != null && impactResponse.ReportLanding(verticalImpactSpeed);
        }

        public void SetInjury(AurexCharacterInjuryZone zone, float severity01)
        {
            if (injuryMobility != null) injuryMobility.SetInjury(zone, severity01);
            RefreshAimInjuryFactors();
        }

        public void AddInjury(AurexCharacterInjuryZone zone, float amount01)
        {
            if (injuryMobility != null) injuryMobility.AddInjury(zone, amount01);
            RefreshAimInjuryFactors();
        }

        public void HealInjury(AurexCharacterInjuryZone zone, float amount01)
        {
            if (injuryMobility != null) injuryMobility.Heal(zone, amount01);
            RefreshAimInjuryFactors();
        }

        public void SetRestingForInjuryRecovery(bool resting)
        {
            if (injuryMobility != null) injuryMobility.SetResting(resting);
        }

        public bool ApplyDamage(AurexCharacterInjuryZone zone, Vector3 worldImpulse, float severity01)
        {
            return damageResponse != null && damageResponse.ApplyHit(zone, worldImpulse, severity01);
        }

        public bool ApplyDamageAtPoint(Vector3 worldPoint, Vector3 worldImpulse, float severity01)
        {
            return damageResponse != null && damageResponse.ApplyHitAtPoint(worldPoint, worldImpulse, severity01);
        }

        private void Update()
        {
            if (hasExternalMovement) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            Vector3 velocity = characterController != null
                ? characterController.velocity
                : (transform.position - previousPosition) / dt;
            previousPosition = transform.position;
            bool grounded = characterController != null && characterController.isGrounded;
            bool swimming = playerMotor != null && playerMotor.IsSwimming;
            ApplyMovement(velocity, velocity.y, grounded, externalSprinting, externalCrouching, swimming);
        }

        private void RefreshAimInjuryFactors()
        {
            if (aimPosture != null)
                aimPosture.SetInjuryFactors(CurrentAimFactor, CurrentGripFactor);
        }

        private void ApplyMovement(Vector3 worldVelocity, float verticalSpeed, bool grounded,
            bool sprinting, bool crouching, bool swimming)
        {
            CurrentVelocity = worldVelocity;
            if (injuryLocomotion != null) injuryLocomotion.SetMovementVelocity(worldVelocity);
            if (locomotionPolish != null)
                locomotionPolish.SetMovementState(worldVelocity, grounded, sprinting, crouching, swimming);
            if (aimPosture != null)
            {
                aimPosture.SetMovementState(worldVelocity, grounded);
                aimPosture.SetInjuryFactors(CurrentAimFactor, CurrentGripFactor);
            }
            if (animationSignals != null)
                animationSignals.SetLocomotion(new Vector3(worldVelocity.x, 0f, worldVelocity.z).magnitude,
                    verticalSpeed, grounded, sprinting, swimming, crouching);
            if (footsteps != null)
                footsteps.SetMovementState(worldVelocity, grounded, sprinting, crouching, swimming);
            if (balance != null)
            {
                balance.SetMovementState(worldVelocity, grounded, sprinting, crouching);
                balance.SetGroundNormal(cachedGroundNormal);
            }
        }
    }
}
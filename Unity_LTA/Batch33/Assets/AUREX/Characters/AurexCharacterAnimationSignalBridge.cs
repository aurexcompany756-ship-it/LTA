using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Optional, name-safe adapter from gameplay movement signals to an Animator controller.
    /// Missing parameters are ignored so projects can use different animation controller layouts.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(780)]
    public sealed class AurexCharacterAnimationSignalBridge : MonoBehaviour
    {
        [SerializeField] private string speedParameter = "MoveSpeed";
        [SerializeField] private string verticalSpeedParameter = "VerticalSpeed";
        [SerializeField] private string groundedParameter = "Grounded";
        [SerializeField] private string sprintParameter = "Sprinting";
        [SerializeField] private string swimParameter = "Swimming";
        [SerializeField] private string crouchParameter = "Crouching";
        [SerializeField] private string interactParameter = "Interacting";
        [SerializeField] private string aimParameter = "Aiming";
        [SerializeField, Min(0f)] private float speedDampTime = 0.12f;

        private Animator animator;
        private readonly HashSet<int> floatParameters = new HashSet<int>();
        private readonly HashSet<int> boolParameters = new HashSet<int>();
        private float targetSpeed;
        private float targetVerticalSpeed;
        private bool grounded;
        private bool sprinting;
        private bool swimming;
        private bool crouching;
        private bool interacting;
        private bool aiming;

        public bool HasAnimator => animator != null;

        public void Initialize(Animator targetAnimator)
        {
            animator = targetAnimator;
            floatParameters.Clear();
            boolParameters.Clear();
            if (animator == null) return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                int hash = parameters[i].nameHash;
                if (parameters[i].type == AnimatorControllerParameterType.Float) floatParameters.Add(hash);
                else if (parameters[i].type == AnimatorControllerParameterType.Bool) boolParameters.Add(hash);
            }
        }

        public void SetLocomotion(float horizontalSpeed, float verticalSpeed, bool isGrounded,
            bool isSprinting, bool isSwimming, bool isCrouching)
        {
            targetSpeed = Mathf.Max(0f, horizontalSpeed);
            targetVerticalSpeed = verticalSpeed;
            grounded = isGrounded;
            sprinting = isSprinting;
            swimming = isSwimming;
            crouching = isCrouching;
        }

        public void SetInteractionState(bool isInteracting) { interacting = isInteracting; }
        public void SetAiming(bool isAiming) { aiming = isAiming; }

        private void Update()
        {
            if (animator == null || !animator.isActiveAndEnabled) return;
            SetFloat(speedParameter, targetSpeed);
            SetFloat(verticalSpeedParameter, targetVerticalSpeed);
            SetBool(groundedParameter, grounded);
            SetBool(sprintParameter, sprinting);
            SetBool(swimParameter, swimming);
            SetBool(crouchParameter, crouching);
            SetBool(interactParameter, interacting);
            SetBool(aimParameter, aiming);
        }

        private void SetFloat(string parameterName, float value)
        {
            if (string.IsNullOrEmpty(parameterName)) return;
            int hash = Animator.StringToHash(parameterName);
            if (!floatParameters.Contains(hash)) return;
            if (speedDampTime > 0f) animator.SetFloat(hash, value, speedDampTime, Time.deltaTime);
            else animator.SetFloat(hash, value);
        }

        private void SetBool(string parameterName, bool value)
        {
            if (string.IsNullOrEmpty(parameterName)) return;
            int hash = Animator.StringToHash(parameterName);
            if (boolParameters.Contains(hash)) animator.SetBool(hash, value);
        }
    }
}
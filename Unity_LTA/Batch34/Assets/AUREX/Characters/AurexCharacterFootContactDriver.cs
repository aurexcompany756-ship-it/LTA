using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Optional Humanoid Animator foot IK for uneven ground and slopes. Enable IK Pass on the
    /// Animator layer. Non-Humanoid avatars and missing foot targets are safely ignored.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterFootContactDriver : MonoBehaviour
    {
        private sealed class FootState
        {
            public AvatarIKGoal goal;
            public Vector3 position;
            public Vector3 velocity;
            public Quaternion rotation;
            public float weight;
            public bool initialized;
        }

        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField, Min(0.05f)] private float rayStartHeight = 0.32f;
        [SerializeField, Min(0.05f)] private float rayDepth = 0.48f;
        [SerializeField, Range(0f, 0.15f)] private float footOffset = 0.025f;
        [SerializeField, Range(0f, 75f)] private float maximumGroundSlope = 52f;
        [SerializeField, Range(0f, 1f)] private float positionWeight = 0.82f;
        [SerializeField, Range(0f, 1f)] private float rotationWeight = 0.58f;
        [SerializeField, Min(0.01f)] private float smoothingTime = 0.075f;
        [SerializeField, Min(0.1f)] private float blendSpeed = 9f;

        private Animator animator;
        private bool supported;
        private readonly FootState left = new FootState { goal = AvatarIKGoal.LeftFoot };
        private readonly FootState right = new FootState { goal = AvatarIKGoal.RightFoot };

        public bool IsSupported => supported;

        public bool Initialize(Animator targetAnimator)
        {
            animator = targetAnimator;
            supported = animator != null && animator.avatar != null
                && animator.avatar.isValid && animator.avatar.isHuman;
            ResetFoot(left);
            ResetFoot(right);
            return supported;
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (!supported || animator == null || !animator.isActiveAndEnabled) return;
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            UpdateFoot(left, dt);
            UpdateFoot(right, dt);
        }

        private void UpdateFoot(FootState foot, float dt)
        {
            Vector3 animatedPosition = animator.GetIKPosition(foot.goal);
            Quaternion animatedRotation = animator.GetIKRotation(foot.goal);
            if (!foot.initialized)
            {
                foot.position = animatedPosition;
                foot.rotation = animatedRotation;
                foot.initialized = true;
            }

            Vector3 origin = animatedPosition + Vector3.up * rayStartHeight;
            RaycastHit hit;
            bool grounded = Physics.Raycast(origin, Vector3.down, out hit,
                rayStartHeight + rayDepth, groundMask, QueryTriggerInteraction.Ignore)
                && Vector3.Angle(hit.normal, Vector3.up) <= maximumGroundSlope;

            float targetWeight = grounded ? positionWeight : 0f;
            foot.weight = Mathf.MoveTowards(foot.weight, targetWeight, blendSpeed * dt);
            if (grounded)
            {
                Vector3 targetPosition = hit.point + hit.normal * footOffset;
                Quaternion align = Quaternion.FromToRotation(animatedRotation * Vector3.up, hit.normal);
                Quaternion targetRotation = align * animatedRotation;
                foot.position = Vector3.SmoothDamp(foot.position, targetPosition,
                    ref foot.velocity, smoothingTime, Mathf.Infinity, dt);
                foot.rotation = Quaternion.Slerp(foot.rotation, targetRotation,
                    1f - Mathf.Exp(-blendSpeed * dt));
            }
            else
            {
                foot.position = Vector3.SmoothDamp(foot.position, animatedPosition,
                    ref foot.velocity, smoothingTime, Mathf.Infinity, dt);
                foot.rotation = Quaternion.Slerp(foot.rotation, animatedRotation,
                    1f - Mathf.Exp(-blendSpeed * dt));
            }

            animator.SetIKPositionWeight(foot.goal, foot.weight);
            animator.SetIKRotationWeight(foot.goal, foot.weight * rotationWeight);
            if (foot.weight > 0.001f)
            {
                animator.SetIKPosition(foot.goal, foot.position);
                animator.SetIKRotation(foot.goal, foot.rotation);
            }
        }

        private static void ResetFoot(FootState foot)
        {
            foot.position = Vector3.zero;
            foot.velocity = Vector3.zero;
            foot.rotation = Quaternion.identity;
            foot.weight = 0f;
            foot.initialized = false;
        }

        private void OnDisable()
        {
            if (animator == null) return;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 0f);
        }
    }
}
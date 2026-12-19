using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Optional procedural arm reach for doors, counters, phones and other interaction anchors.
    /// The driver expects the Batch 31 detail hierarchy: lower arm with a Rig_Hand_{index} child.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(820)]
    public sealed class AurexCharacterReachDriver : MonoBehaviour
    {
        private sealed class ArmChain
        {
            public Transform upperArm;
            public Transform forearm;
            public Transform hand;
            public Quaternion baseUpperLocal;
            public Quaternion baseForearmLocal;
            public Vector3 bendHint;
            public bool valid;
        }

        private ArmChain[] chains = new ArmChain[0];
        private AurexCharacterPresenceDriver presence;
        private Transform targetTransform;
        private Vector3 targetPoint;
        private bool usePoint;
        private bool active;
        private int activeArm = -1;
        private float reachWeight;
        private float blendSeconds = 0.18f;

        public bool IsReaching => active || reachWeight > 0.01f;
        public int ActiveArmIndex => activeArm;

        public void Initialize(Transform[] lowerArmRoots, AurexCharacterPresenceDriver presenceDriver)
        {
            presence = presenceDriver;
            Transform[] roots = lowerArmRoots ?? new Transform[0];
            chains = new ArmChain[roots.Length];
            for (int i = 0; i < roots.Length; i++)
            {
                Transform forearm = roots[i];
                Transform hand = forearm != null ? forearm.Find("Rig_Hand_" + i) : null;
                Transform upper = forearm != null ? forearm.parent : null;
                chains[i] = new ArmChain
                {
                    upperArm = upper,
                    forearm = forearm,
                    hand = hand,
                    valid = upper != null && forearm != null && hand != null
                };
            }
        }

        public bool BeginReach(Transform target, int armIndex = 1, float blendDuration = 0.18f)
        {
            if (target == null) return false;
            targetTransform = target;
            usePoint = false;
            return BeginInternal(armIndex, blendDuration);
        }

        public bool BeginReachPoint(Vector3 worldPoint, int armIndex = 1, float blendDuration = 0.18f)
        {
            targetTransform = null;
            targetPoint = worldPoint;
            usePoint = true;
            return BeginInternal(armIndex, blendDuration);
        }

        public void EndReach()
        {
            active = false;
            targetTransform = null;
            usePoint = false;
        }

        public void CancelReachImmediately()
        {
            active = false;
            if (activeArm >= 0 && activeArm < chains.Length)
                RestorePose(chains[activeArm]);
            reachWeight = 0f;
            activeArm = -1;
            targetTransform = null;
            usePoint = false;
            if (presence != null) presence.SetReachBusy(false);
        }

        private bool BeginInternal(int armIndex, float blendDuration)
        {
            if (armIndex < 0 || armIndex >= chains.Length || chains[armIndex] == null || !chains[armIndex].valid)
                return false;
            if (activeArm >= 0 && activeArm < chains.Length && activeArm != armIndex)
                RestorePose(chains[activeArm]);
            activeArm = armIndex;
            ArmChain chain = chains[activeArm];
            chain.baseUpperLocal = chain.upperArm.localRotation;
            chain.baseForearmLocal = chain.forearm.localRotation;
            chain.bendHint = chain.forearm.position;
            blendSeconds = Mathf.Clamp(blendDuration, 0.05f, 1f);
            active = true;
            reachWeight = 0f;
            if (presence != null) presence.SetReachBusy(true);
            return true;
        }

        private void LateUpdate()
        {
            if (active && activeArm >= 0 && activeArm < chains.Length)
            {
                if (!usePoint && targetTransform == null)
                {
                    EndReach();
                    return;
                }
                reachWeight = Mathf.MoveTowards(reachWeight, 1f,
                    Time.deltaTime / Mathf.Max(0.05f, blendSeconds));
                Vector3 point = targetTransform != null ? targetTransform.position : targetPoint;
                ApplyReach(chains[activeArm], point, reachWeight);
                return;
            }

            if (activeArm >= 0 && activeArm < chains.Length && reachWeight > 0f)
            {
                ArmChain chain = chains[activeArm];
                float blend = 1f - Mathf.Exp(-10f * Mathf.Clamp(Time.deltaTime, 0f, 0.05f));
                if (chain != null && chain.valid)
                {
                    chain.upperArm.localRotation = Quaternion.Slerp(chain.upperArm.localRotation,
                        chain.baseUpperLocal, blend);
                    chain.forearm.localRotation = Quaternion.Slerp(chain.forearm.localRotation,
                        chain.baseForearmLocal, blend);
                }
                reachWeight = Mathf.MoveTowards(reachWeight, 0f, Time.deltaTime / Mathf.Max(0.05f, blendSeconds));
                if (reachWeight <= 0.001f)
                {
                    reachWeight = 0f;
                    activeArm = -1;
                    if (presence != null) presence.SetReachBusy(false);
                }
            }
        }

        private static void ApplyReach(ArmChain chain, Vector3 requestedTarget, float weight)
        {
            if (chain == null || !chain.valid || weight <= 0f) return;
            Vector3 shoulder = chain.upperArm.position;
            Vector3 elbow = chain.forearm.position;
            Vector3 hand = chain.hand.position;
            Vector3 desiredElbow;
            Vector3 clampedTarget;
            if (!AurexCharacterReachMath.TrySolveElbow(shoulder, elbow, hand,
                requestedTarget, chain.bendHint, out desiredElbow, out clampedTarget)) return;

            Vector3 currentUpper = elbow - shoulder;
            Vector3 desiredUpper = desiredElbow - shoulder;
            if (currentUpper.sqrMagnitude > 0.000001f && desiredUpper.sqrMagnitude > 0.000001f)
            {
                Quaternion upperDelta = Quaternion.FromToRotation(currentUpper, desiredUpper);
                Quaternion desiredUpperRotation = upperDelta * chain.upperArm.rotation;
                float apply = Mathf.Clamp01(weight * 0.85f);
                chain.upperArm.rotation = Quaternion.Slerp(chain.upperArm.rotation, desiredUpperRotation, apply);
            }

            Vector3 newElbow = chain.forearm.position;
            Vector3 currentHandDirection = chain.hand.position - newElbow;
            Vector3 targetHandDirection = clampedTarget - newElbow;
            if (currentHandDirection.sqrMagnitude > 0.000001f && targetHandDirection.sqrMagnitude > 0.000001f)
            {
                Quaternion forearmDelta = Quaternion.FromToRotation(currentHandDirection, targetHandDirection);
                Quaternion desiredForearmRotation = forearmDelta * chain.forearm.rotation;
                float apply = Mathf.Clamp01(weight * 0.92f);
                chain.forearm.rotation = Quaternion.Slerp(chain.forearm.rotation, desiredForearmRotation, apply);
            }
        }

        private static void RestorePose(ArmChain chain)
        {
            if (chain == null || !chain.valid) return;
            chain.upperArm.localRotation = chain.baseUpperLocal;
            chain.forearm.localRotation = chain.baseForearmLocal;
        }

        private void OnDisable()
        {
            if (activeArm >= 0 && activeArm < chains.Length) RestorePose(chains[activeArm]);
            active = false;
            reachWeight = 0f;
            activeArm = -1;
            if (presence != null) presence.SetReachBusy(false);
        }
    }
}
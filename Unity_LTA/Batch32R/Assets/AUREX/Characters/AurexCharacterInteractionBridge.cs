using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>Small shared entry point for doors, shops, barber chairs, phones and interior props.</summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterInteractionBridge : MonoBehaviour
    {
        private AurexCharacterPresenceDriver presence;
        private AurexCharacterReachDriver reach;

        public void Initialize(AurexCharacterPresenceDriver presenceDriver, AurexCharacterReachDriver reachDriver)
        {
            presence = presenceDriver;
            reach = reachDriver;
        }

        public bool BeginInteraction(Transform target, int preferredArm = 1)
        {
            if (target == null) return false;
            if (presence != null) presence.SetLookTarget(target);
            return reach != null && reach.BeginReach(target, preferredArm);
        }

        public bool BeginInteractionAt(Vector3 worldPoint, int preferredArm = 1)
        {
            if (presence != null) presence.SetLookPoint(worldPoint);
            return reach != null && reach.BeginReachPoint(worldPoint, preferredArm);
        }

        public void CompleteInteraction(bool accepted = true)
        {
            if (reach != null) reach.EndReach();
            if (presence != null)
            {
                presence.PlayGesture(accepted ? AurexCharacterGesture.Nod : AurexCharacterGesture.Shrug);
            }
        }

        public void CancelInteraction()
        {
            if (reach != null) reach.EndReach();
            if (presence != null) presence.ClearLookTarget();
        }
    }
}
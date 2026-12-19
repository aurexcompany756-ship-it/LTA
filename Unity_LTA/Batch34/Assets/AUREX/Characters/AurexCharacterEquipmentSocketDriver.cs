using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterEquipmentSocket
    {
        RightHand, LeftHand, Back, LeftHip, RightHip, Head, Custom
    }

    [Serializable]
    public sealed class AurexCharacterSocketPose
    {
        public AurexCharacterEquipmentSocket socket;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale = Vector3.one;
    }

    /// <summary>
    /// Safe runtime attachment points for phones, tools, bags and other carried props.
    /// Original parent and local/world transform are restored when an item is detached.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterEquipmentSocketDriver : MonoBehaviour
    {
        private sealed class AttachmentSnapshot
        {
            public Transform parent;
            public Vector3 localPosition;
            public Quaternion localRotation;
            public Vector3 localScale;
            public Vector3 worldPosition;
            public Quaternion worldRotation;
            public bool wasActive;
        }

        [Header("Automatically discovered sockets can be overridden here")]
        [SerializeField] private Transform rightHandSocket;
        [SerializeField] private Transform leftHandSocket;
        [SerializeField] private Transform backSocket;
        [SerializeField] private Transform leftHipSocket;
        [SerializeField] private Transform rightHipSocket;
        [SerializeField] private Transform headSocket;
        [SerializeField] private Transform customSocket;
        [SerializeField] private AurexCharacterSocketPose[] socketPoses = new AurexCharacterSocketPose[0];

        private readonly Dictionary<GameObject, AttachmentSnapshot> attachedItems =
            new Dictionary<GameObject, AttachmentSnapshot>();
        private Transform rigRoot;

        public int AttachedItemCount => attachedItems.Count;

        public void Initialize(Transform characterRoot)
        {
            rigRoot = characterRoot != null ? characterRoot : transform;
            Transform[] all = rigRoot.GetComponentsInChildren<Transform>(true);
            if (rightHandSocket == null) rightHandSocket = FindByNames(all, "Rig_Hand_1", "RightHand", "Hand_R", "hand_r");
            if (leftHandSocket == null) leftHandSocket = FindByNames(all, "Rig_Hand_0", "LeftHand", "Hand_L", "hand_l");
            if (backSocket == null) backSocket = FindByNames(all, "Rig_Socket_Back", "Socket_Back", "BackSocket", "Rig_Back_Socket");
            if (leftHipSocket == null) leftHipSocket = FindByNames(all, "Rig_Socket_Hip_L", "Socket_Hip_L", "LeftHipSocket");
            if (rightHipSocket == null) rightHipSocket = FindByNames(all, "Rig_Socket_Hip_R", "Socket_Hip_R", "RightHipSocket");
            if (headSocket == null) headSocket = FindByNames(all, "Rig_Socket_Head", "Socket_Head", "Head", "Rig_Head");
        }

        public Transform GetSocket(AurexCharacterEquipmentSocket socket)
        {
            switch (socket)
            {
                case AurexCharacterEquipmentSocket.RightHand: return rightHandSocket;
                case AurexCharacterEquipmentSocket.LeftHand: return leftHandSocket;
                case AurexCharacterEquipmentSocket.Back: return backSocket;
                case AurexCharacterEquipmentSocket.LeftHip: return leftHipSocket;
                case AurexCharacterEquipmentSocket.RightHip: return rightHipSocket;
                case AurexCharacterEquipmentSocket.Head: return headSocket;
                case AurexCharacterEquipmentSocket.Custom: return customSocket;
                default: return null;
            }
        }

        public bool AttachToSocket(GameObject item, AurexCharacterEquipmentSocket socket)
        {
            AurexCharacterSocketPose pose = FindPose(socket);
            Vector3 position = pose != null ? pose.localPosition : Vector3.zero;
            Vector3 rotation = pose != null ? pose.localEulerAngles : Vector3.zero;
            Vector3 scale = pose != null ? pose.localScale : Vector3.one;
            return AttachToSocket(item, socket, position, rotation, scale);
        }

        public bool AttachToSocket(GameObject item, AurexCharacterEquipmentSocket socket,
            Vector3 localPosition, Vector3 localEulerAngles, Vector3 localScale)
        {
            if (item == null) return false;
            Transform target = GetSocket(socket);
            if (target == null) return false;

            if (!attachedItems.ContainsKey(item))
            {
                attachedItems.Add(item, new AttachmentSnapshot
                {
                    parent = item.transform.parent,
                    localPosition = item.transform.localPosition,
                    localRotation = item.transform.localRotation,
                    localScale = item.transform.localScale,
                    worldPosition = item.transform.position,
                    worldRotation = item.transform.rotation,
                    wasActive = item.activeSelf
                });
            }

            item.transform.SetParent(target, false);
            item.transform.localPosition = localPosition;
            item.transform.localRotation = Quaternion.Euler(localEulerAngles);
            item.transform.localScale = localScale;
            if (!item.activeSelf) item.SetActive(true);
            return true;
        }

        public bool Detach(GameObject item, bool restoreOriginalParent = true)
        {
            if (item == null) return false;
            AttachmentSnapshot snapshot;
            if (!attachedItems.TryGetValue(item, out snapshot)) return false;

            if (restoreOriginalParent)
            {
                Transform parent = snapshot.parent;
                item.transform.SetParent(parent, false);
                if (parent != null)
                {
                    item.transform.localPosition = snapshot.localPosition;
                    item.transform.localRotation = snapshot.localRotation;
                    item.transform.localScale = snapshot.localScale;
                }
                else
                {
                    item.transform.position = snapshot.worldPosition;
                    item.transform.rotation = snapshot.worldRotation;
                    item.transform.localScale = snapshot.localScale;
                }
                item.SetActive(snapshot.wasActive);
            }
            else
            {
                item.transform.SetParent(null, true);
            }

            attachedItems.Remove(item);
            return true;
        }

        public void DetachAll(bool restoreOriginalParent = true)
        {
            List<GameObject> items = new List<GameObject>(attachedItems.Keys);
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null) Detach(items[i], restoreOriginalParent);
            attachedItems.Clear();
        }

        public void SetSocket(AurexCharacterEquipmentSocket socket, Transform anchor)
        {
            switch (socket)
            {
                case AurexCharacterEquipmentSocket.RightHand: rightHandSocket = anchor; break;
                case AurexCharacterEquipmentSocket.LeftHand: leftHandSocket = anchor; break;
                case AurexCharacterEquipmentSocket.Back: backSocket = anchor; break;
                case AurexCharacterEquipmentSocket.LeftHip: leftHipSocket = anchor; break;
                case AurexCharacterEquipmentSocket.RightHip: rightHipSocket = anchor; break;
                case AurexCharacterEquipmentSocket.Head: headSocket = anchor; break;
                case AurexCharacterEquipmentSocket.Custom: customSocket = anchor; break;
            }
        }

        private AurexCharacterSocketPose FindPose(AurexCharacterEquipmentSocket socket)
        {
            if (socketPoses == null) return null;
            for (int i = 0; i < socketPoses.Length; i++)
                if (socketPoses[i] != null && socketPoses[i].socket == socket) return socketPoses[i];
            return null;
        }

        private static Transform FindByNames(Transform[] all, params string[] names)
        {
            if (all == null) return null;
            for (int n = 0; n < names.Length; n++)
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && string.Equals(all[i].name, names[n], StringComparison.OrdinalIgnoreCase))
                        return all[i];
            return null;
        }

        private void OnDisable()
        {
            DetachAll(true);
        }
    }
}
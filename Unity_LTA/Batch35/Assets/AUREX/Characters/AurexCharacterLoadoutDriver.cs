using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterLoadoutSlot
    {
        Primary, Secondary, Back, LeftHip, RightHip, Utility
    }

    [Serializable]
    public sealed class AurexCharacterLoadoutItemDefinition
    {
        public string itemId;
        public GameObject prefab;
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale = Vector3.one;
        public bool useTwoHands;
        [Range(0f, 1f)] public float carriedLoad01 = 0.12f;
        public AurexCharacterHandPose handPose = AurexCharacterHandPose.Grip;
        [Range(0, 1)] public int secondaryArmIndex;
        public string secondaryGripPath = "Grip_LeftHand";
        public Vector3 fallbackGripPosition = new Vector3(-0.12f, 0f, 0.02f);
        public Vector3 fallbackGripEulerAngles;
    }

    [Serializable]
    public sealed class AurexCharacterLoadoutState
    {
        public int schemaVersion = 1;
        public string primaryItemId;
        public string secondaryItemId;
        public string backItemId;
        public string leftHipItemId;
        public string rightHipItemId;
        public string utilityItemId;

        public string Get(AurexCharacterLoadoutSlot slot)
        {
            switch (slot)
            {
                case AurexCharacterLoadoutSlot.Primary: return primaryItemId;
                case AurexCharacterLoadoutSlot.Secondary: return secondaryItemId;
                case AurexCharacterLoadoutSlot.Back: return backItemId;
                case AurexCharacterLoadoutSlot.LeftHip: return leftHipItemId;
                case AurexCharacterLoadoutSlot.RightHip: return rightHipItemId;
                case AurexCharacterLoadoutSlot.Utility: return utilityItemId;
                default: return null;
            }
        }

        public void Set(AurexCharacterLoadoutSlot slot, string itemId)
        {
            switch (slot)
            {
                case AurexCharacterLoadoutSlot.Primary: primaryItemId = itemId; break;
                case AurexCharacterLoadoutSlot.Secondary: secondaryItemId = itemId; break;
                case AurexCharacterLoadoutSlot.Back: backItemId = itemId; break;
                case AurexCharacterLoadoutSlot.LeftHip: leftHipItemId = itemId; break;
                case AurexCharacterLoadoutSlot.RightHip: rightHipItemId = itemId; break;
                case AurexCharacterLoadoutSlot.Utility: utilityItemId = itemId; break;
            }
        }
    }

    /// <summary>
    /// Data-driven equipment loadout. Item prefabs are assigned in the Inspector or registered
    /// at runtime; saved loadouts store stable item IDs rather than scene object references.
    /// Two-handed items can use the reach driver to position the support hand at a grip anchor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterLoadoutDriver : MonoBehaviour
    {
        private const string SaveKey = "AUREX.LTA.CharacterLoadout.v1";

        [SerializeField] private AurexCharacterLoadoutItemDefinition[] catalog = new AurexCharacterLoadoutItemDefinition[0];
        [SerializeField] private bool loadSavedLoadoutOnInitialize = true;
        [SerializeField] private bool saveAfterEquipmentChanges = true;

        private readonly Dictionary<AurexCharacterLoadoutSlot, GameObject> instances =
            new Dictionary<AurexCharacterLoadoutSlot, GameObject>();
        private readonly Dictionary<AurexCharacterLoadoutSlot, string> equippedIds =
            new Dictionary<AurexCharacterLoadoutSlot, string>();
        private AurexCharacterEquipmentSocketDriver sockets;
        private AurexCharacterReachDriver reach;
        private AurexCharacterHandPoseDriver handPose;
        private AurexCharacterBalanceDriver balance;
        private AurexCharacterWeaponHandlingDriver weaponHandling;
        private AurexCharacterLoadoutSlot twoHandSlot;
        private bool hasTwoHandSlot;
        private bool suppressSave;

        public bool HasTwoHandGrip => hasTwoHandSlot && reach != null && reach.IsReaching;
        public int EquippedCount => instances.Count;

        public void Initialize(AurexCharacterEquipmentSocketDriver socketDriver, AurexCharacterReachDriver reachDriver)
        {
            sockets = socketDriver != null ? socketDriver : GetComponent<AurexCharacterEquipmentSocketDriver>();
            reach = reachDriver != null ? reachDriver : GetComponent<AurexCharacterReachDriver>();
            handPose = GetComponent<AurexCharacterHandPoseDriver>();
            if (loadSavedLoadoutOnInitialize) LoadSavedLoadout();
        }

        public void SetBalanceDriver(AurexCharacterBalanceDriver driver)
        {
            balance = driver;
            UpdateCarriedLoad();
        }

        public void SetWeaponHandlingDriver(AurexCharacterWeaponHandlingDriver driver)
        {
            weaponHandling = driver;
        }

        public void SetHandPoseDriver(AurexCharacterHandPoseDriver driver)
        {
            handPose = driver;
            if (handPose == null) return;

            // Re-apply poses after a saved loadout may already have been restored during Initialize.
            foreach (KeyValuePair<AurexCharacterLoadoutSlot, string> pair in equippedIds)
            {
                AurexCharacterLoadoutItemDefinition definition = FindDefinition(pair.Value);
                if (definition == null) continue;
                if (pair.Key == AurexCharacterLoadoutSlot.Primary)
                    handPose.SetHandPose(1, definition.handPose);
                else if (pair.Key == AurexCharacterLoadoutSlot.Secondary)
                    handPose.SetHandPose(0, definition.handPose);

                if (pair.Key == AurexCharacterLoadoutSlot.Primary && definition.useTwoHands)
                    handPose.SetHandPose(definition.secondaryArmIndex, AurexCharacterHandPose.Support);
            }
        }

        public void RegisterDefinition(AurexCharacterLoadoutItemDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.itemId)) return;
            List<AurexCharacterLoadoutItemDefinition> entries = new List<AurexCharacterLoadoutItemDefinition>(catalog ?? new AurexCharacterLoadoutItemDefinition[0]);
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].itemId == definition.itemId)
                {
                    entries[i] = definition;
                    catalog = entries.ToArray();
                    return;
                }
            }
            entries.Add(definition);
            catalog = entries.ToArray();
        }

        public bool Equip(AurexCharacterLoadoutSlot slot, string itemId)
        {
            AurexCharacterLoadoutItemDefinition definition = FindDefinition(itemId);
            if (definition == null || definition.prefab == null || sockets == null) return false;
            AurexCharacterEquipmentSocket socket = ToSocket(slot);
            if (sockets.GetSocket(socket) == null) return false;

            Unequip(slot, false);
            GameObject instance = Instantiate(definition.prefab);
            instance.name = definition.prefab.name + "_Equipped_" + slot;
            if (!sockets.AttachToSocket(instance, socket, definition.localPosition,
                definition.localEulerAngles, definition.localScale))
            {
                Destroy(instance);
                return false;
            }

            instances[slot] = instance;
            equippedIds[slot] = itemId;
            if (handPose != null)
            {
                if (slot == AurexCharacterLoadoutSlot.Primary) handPose.SetHandPose(1, definition.handPose);
                else if (slot == AurexCharacterLoadoutSlot.Secondary) handPose.SetHandPose(0, definition.handPose);
            }
            if (definition.useTwoHands && slot == AurexCharacterLoadoutSlot.Primary && reach != null)
            {
                Transform grip = FindOrCreateSecondaryGrip(instance.transform, definition);
                if (grip != null && reach.BeginReach(grip, definition.secondaryArmIndex))
                {
                    if (handPose != null) handPose.SetHandPose(definition.secondaryArmIndex, AurexCharacterHandPose.Support);
                    twoHandSlot = slot;
                    hasTwoHandSlot = true;
                }
            }

            UpdateCarriedLoad();
            if (slot == AurexCharacterLoadoutSlot.Primary && weaponHandling != null)
                weaponHandling.SetWeaponFromPrimaryLoadout();
            SaveWhenAllowed();
            return true;
        }

        public bool Unequip(AurexCharacterLoadoutSlot slot, bool save = true)
        {
            GameObject instance;
            bool wasTwoHand = hasTwoHandSlot && twoHandSlot == slot;
            if (wasTwoHand)
            {
                if (reach != null) reach.EndReach();
                hasTwoHandSlot = false;
            }

            bool existed = instances.TryGetValue(slot, out instance);
            if (existed && instance != null)
            {
                if (sockets != null) sockets.Detach(instance, true);
                Destroy(instance);
            }
            instances.Remove(slot);
            equippedIds.Remove(slot);
            UpdateCarriedLoad();
            if (slot == AurexCharacterLoadoutSlot.Primary && weaponHandling != null)
                weaponHandling.SetWeaponFromPrimaryLoadout();
            if (handPose != null)
            {
                if (slot == AurexCharacterLoadoutSlot.Primary) handPose.SetHandPose(1, AurexCharacterHandPose.Relaxed);
                else if (slot == AurexCharacterLoadoutSlot.Secondary) handPose.SetHandPose(0, AurexCharacterHandPose.Relaxed);
                if (wasTwoHand) handPose.SetHandPose(0, AurexCharacterHandPose.Relaxed);
            }
            if (save) SaveWhenAllowed();
            return existed;
        }

        public bool SwapSlots(AurexCharacterLoadoutSlot first, AurexCharacterLoadoutSlot second)
        {
            if (first == second) return false;
            string firstId = GetEquippedItemId(first);
            string secondId = GetEquippedItemId(second);
            Unequip(first, false);
            Unequip(second, false);
            bool firstResult = string.IsNullOrEmpty(secondId) || Equip(first, secondId);
            bool secondResult = string.IsNullOrEmpty(firstId) || Equip(second, firstId);
            SaveWhenAllowed();
            return firstResult && secondResult;
        }

        public string GetEquippedItemId(AurexCharacterLoadoutSlot slot)
        {
            string id;
            return equippedIds.TryGetValue(slot, out id) ? id : null;
        }

        public GameObject GetEquippedInstance(AurexCharacterLoadoutSlot slot)
        {
            GameObject item;
            return instances.TryGetValue(slot, out item) ? item : null;
        }

        public AurexCharacterLoadoutState CaptureState()
        {
            AurexCharacterLoadoutState state = new AurexCharacterLoadoutState();
            foreach (KeyValuePair<AurexCharacterLoadoutSlot, string> pair in equippedIds)
                state.Set(pair.Key, pair.Value);
            return state;
        }

        public void SaveLoadout()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(CaptureState()));
            PlayerPrefs.Save();
        }

        public bool LoadSavedLoadout()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return false;
            return ImportLoadoutJson(PlayerPrefs.GetString(SaveKey));
        }

        public string ExportLoadoutJson()
        {
            return JsonUtility.ToJson(CaptureState(), true);
        }

        public bool ImportLoadoutJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            AurexCharacterLoadoutState state;
            try { state = JsonUtility.FromJson<AurexCharacterLoadoutState>(json); }
            catch (Exception) { return false; }
            if (state == null || state.schemaVersion != 1) return false;

            suppressSave = true;
            UnequipAll(false);
            bool success = true;
            foreach (AurexCharacterLoadoutSlot slot in Enum.GetValues(typeof(AurexCharacterLoadoutSlot)))
            {
                string itemId = state.Get(slot);
                if (!string.IsNullOrEmpty(itemId) && !Equip(slot, itemId)) success = false;
            }
            suppressSave = false;
            SaveWhenAllowed();
            return success;
        }

        public void UnequipAll(bool save = true)
        {
            Array slots = Enum.GetValues(typeof(AurexCharacterLoadoutSlot));
            for (int i = 0; i < slots.Length; i++) Unequip((AurexCharacterLoadoutSlot)slots.GetValue(i), false);
            if (save) SaveWhenAllowed();
        }

        private AurexCharacterLoadoutItemDefinition FindDefinition(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || catalog == null) return null;
            for (int i = 0; i < catalog.Length; i++)
                if (catalog[i] != null && catalog[i].itemId == itemId) return catalog[i];
            return null;
        }

        private static AurexCharacterEquipmentSocket ToSocket(AurexCharacterLoadoutSlot slot)
        {
            switch (slot)
            {
                case AurexCharacterLoadoutSlot.Primary: return AurexCharacterEquipmentSocket.RightHand;
                case AurexCharacterLoadoutSlot.Secondary: return AurexCharacterEquipmentSocket.LeftHand;
                case AurexCharacterLoadoutSlot.Back: return AurexCharacterEquipmentSocket.Back;
                case AurexCharacterLoadoutSlot.LeftHip: return AurexCharacterEquipmentSocket.LeftHip;
                case AurexCharacterLoadoutSlot.RightHip: return AurexCharacterEquipmentSocket.RightHip;
                case AurexCharacterLoadoutSlot.Utility: return AurexCharacterEquipmentSocket.Custom;
                default: return AurexCharacterEquipmentSocket.Custom;
            }
        }

        private static Transform FindOrCreateSecondaryGrip(Transform itemRoot, AurexCharacterLoadoutItemDefinition definition)
        {
            Transform grip = string.IsNullOrEmpty(definition.secondaryGripPath)
                ? null : itemRoot.Find(definition.secondaryGripPath);
            if (grip != null) return grip;
            GameObject anchor = new GameObject("LTA_Runtime_Secondary_Grip");
            grip = anchor.transform;
            grip.SetParent(itemRoot, false);
            grip.localPosition = definition.fallbackGripPosition;
            grip.localEulerAngles = definition.fallbackGripEulerAngles;
            return grip;
        }

        private void UpdateCarriedLoad()
        {
            if (balance == null) return;
            float totalLoad = 0f;
            foreach (KeyValuePair<AurexCharacterLoadoutSlot, string> pair in equippedIds)
            {
                AurexCharacterLoadoutItemDefinition definition = FindDefinition(pair.Value);
                if (definition != null) totalLoad += Mathf.Clamp01(definition.carriedLoad01);
            }
            balance.SetCarryingLoad01(Mathf.Clamp01(totalLoad));
        }

        private void SaveWhenAllowed()
        {
            if (saveAfterEquipmentChanges && !suppressSave) SaveLoadout();
        }

        private void OnDisable()
        {
            if (reach != null && hasTwoHandSlot) reach.EndReach();
        }
    }
}
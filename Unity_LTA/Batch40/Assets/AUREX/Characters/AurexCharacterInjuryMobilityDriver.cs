using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterInjuryZone
    {
        Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg
    }

    [Serializable]
    public sealed class AurexCharacterInjurySnapshot
    {
        public int schemaVersion = 1;
        [Range(0f, 1f)] public float head;
        [Range(0f, 1f)] public float torso;
        [Range(0f, 1f)] public float leftArm;
        [Range(0f, 1f)] public float rightArm;
        [Range(0f, 1f)] public float leftLeg;
        [Range(0f, 1f)] public float rightLeg;

        public float Get(AurexCharacterInjuryZone zone)
        {
            switch (zone)
            {
                case AurexCharacterInjuryZone.Head: return head;
                case AurexCharacterInjuryZone.Torso: return torso;
                case AurexCharacterInjuryZone.LeftArm: return leftArm;
                case AurexCharacterInjuryZone.RightArm: return rightArm;
                case AurexCharacterInjuryZone.LeftLeg: return leftLeg;
                case AurexCharacterInjuryZone.RightLeg: return rightLeg;
                default: return 0f;
            }
        }

        public void Set(AurexCharacterInjuryZone zone, float value)
        {
            value = Mathf.Clamp01(value);
            switch (zone)
            {
                case AurexCharacterInjuryZone.Head: head = value; break;
                case AurexCharacterInjuryZone.Torso: torso = value; break;
                case AurexCharacterInjuryZone.LeftArm: leftArm = value; break;
                case AurexCharacterInjuryZone.RightArm: rightArm = value; break;
                case AurexCharacterInjuryZone.LeftLeg: leftLeg = value; break;
                case AurexCharacterInjuryZone.RightLeg: rightLeg = value; break;
            }
        }
    }

    /// <summary>
    /// Persistent per-limb injury state. It does not change health or player motor values itself;
    /// it exposes movement/grip/aim factors and optional Animator parameters for gameplay to use.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(880)]
    public sealed class AurexCharacterInjuryMobilityDriver : MonoBehaviour
    {
        [SerializeField] private string persistenceId = "Player";
        [SerializeField] private bool loadOnInitialize = true;
        [SerializeField] private bool autoSaveChanges = true;
        [SerializeField] private bool recoveryEnabled = true;
        [SerializeField, Range(0f, 0.05f)] private float recoveryPerSecond = 0.0025f;
        [SerializeField] private string headParameter = "HeadInjury";
        [SerializeField] private string torsoParameter = "TorsoInjury";
        [SerializeField] private string leftArmParameter = "LeftArmInjury";
        [SerializeField] private string rightArmParameter = "RightArmInjury";
        [SerializeField] private string leftLegParameter = "LeftLegInjury";
        [SerializeField] private string rightLegParameter = "RightLegInjury";
        [SerializeField] private string movementFactorParameter = "InjuryMovementFactor";
        [SerializeField] private string gripFactorParameter = "InjuryGripFactor";
        [SerializeField] private string aimFactorParameter = "InjuryAimFactor";

        private const string SavePrefix = "AUREX.LTA.InjuryState.";
        private Animator animator;
        private AurexCharacterBalanceDriver balance;
        private readonly HashSet<int> floatParameters = new HashSet<int>();
        private AurexCharacterInjurySnapshot state = new AurexCharacterInjurySnapshot();
        private bool resting;
        private float nextSaveAt;
        private bool dirty;

        public AurexCharacterInjurySnapshot CurrentState => state;
        public float HeadSeverity => state.head;
        public float TorsoSeverity => state.torso;
        public float LeftLegSeverity => state.leftLeg;
        public float RightLegSeverity => state.rightLeg;
        public float LegSeverity => Mathf.Max(state.leftLeg, state.rightLeg);
        public float ArmSeverity => Mathf.Max(state.leftArm, state.rightArm);
        public float Pain01 => Mathf.Clamp01(state.head * 0.15f + state.torso * 0.24f
            + state.leftArm * 0.13f + state.rightArm * 0.13f
            + state.leftLeg * 0.175f + state.rightLeg * 0.175f);
        public float MovementFactor => Mathf.Clamp(1f - (state.leftLeg + state.rightLeg) * 0.22f
            - state.torso * 0.12f, 0.52f, 1f);
        public float SprintFactor => Mathf.Clamp(1f - LegSeverity * 0.78f - state.torso * 0.18f, 0.18f, 1f);
        public float GripFactor => Mathf.Clamp(1f - ArmSeverity * 0.62f, 0.30f, 1f);
        public float AimFactor => Mathf.Clamp(1f - ArmSeverity * 0.28f - state.head * 0.25f, 0.35f, 1f);

        private string SaveKey => SavePrefix + (string.IsNullOrEmpty(persistenceId) ? "Player" : persistenceId);

        public void Initialize(Animator targetAnimator, AurexCharacterBalanceDriver balanceDriver)
        {
            animator = targetAnimator;
            balance = balanceDriver;
            CacheAnimatorParameters();
            if (loadOnInitialize) LoadFromDevice();
            ApplyOutputs();
        }

        public float GetSeverity(AurexCharacterInjuryZone zone) => state.Get(zone);

        public void SetInjury(AurexCharacterInjuryZone zone, float severity)
        {
            state.Set(zone, severity);
            MarkDirty();
            ApplyOutputs();
        }

        public void AddInjury(AurexCharacterInjuryZone zone, float amount01)
        {
            SetInjury(zone, state.Get(zone) + Mathf.Abs(amount01));
        }

        public void Heal(AurexCharacterInjuryZone zone, float amount01)
        {
            SetInjury(zone, state.Get(zone) - Mathf.Abs(amount01));
        }

        public void HealAll(float amount01)
        {
            float amount = Mathf.Abs(amount01);
            foreach (AurexCharacterInjuryZone zone in Enum.GetValues(typeof(AurexCharacterInjuryZone)))
                state.Set(zone, state.Get(zone) - amount);
            MarkDirty();
            ApplyOutputs();
        }

        public void SetResting(bool value)
        {
            resting = value;
        }

        public void SetRecoveryEnabled(bool value)
        {
            recoveryEnabled = value;
        }

        public string ExportJson()
        {
            return JsonUtility.ToJson(state, true);
        }

        public bool ImportJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                AurexCharacterInjurySnapshot loaded = JsonUtility.FromJson<AurexCharacterInjurySnapshot>(json);
                if (loaded == null || loaded.schemaVersion != 1) return false;
                state = loaded;
                ClampState();
                ApplyOutputs();
                MarkDirty();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void SaveToDevice()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
            dirty = false;
        }

        public bool LoadFromDevice()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return false;
            return ImportJson(PlayerPrefs.GetString(SaveKey));
        }

        private void Update()
        {
            if (recoveryEnabled && resting && recoveryPerSecond > 0f)
            {
                float amount = recoveryPerSecond * Time.deltaTime;
                if (amount > 0f && Pain01 > 0f)
                {
                    state.head = Mathf.Max(0f, state.head - amount);
                    state.torso = Mathf.Max(0f, state.torso - amount);
                    state.leftArm = Mathf.Max(0f, state.leftArm - amount);
                    state.rightArm = Mathf.Max(0f, state.rightArm - amount);
                    state.leftLeg = Mathf.Max(0f, state.leftLeg - amount);
                    state.rightLeg = Mathf.Max(0f, state.rightLeg - amount);
                    dirty = true;
                    ApplyOutputs();
                }
            }

            if (autoSaveChanges && dirty && Time.unscaledTime >= nextSaveAt)
            {
                nextSaveAt = Time.unscaledTime + 1f;
                SaveToDevice();
            }
        }

        private void CacheAnimatorParameters()
        {
            floatParameters.Clear();
            if (animator == null) return;
            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
                if (parameters[i].type == AnimatorControllerParameterType.Float)
                    floatParameters.Add(parameters[i].nameHash);
        }

        private void ApplyOutputs()
        {
            ClampState();
            if (balance != null) balance.SetLegInjury01(state.leftLeg, state.rightLeg);
            SetAnimatorFloat(headParameter, state.head);
            SetAnimatorFloat(torsoParameter, state.torso);
            SetAnimatorFloat(leftArmParameter, state.leftArm);
            SetAnimatorFloat(rightArmParameter, state.rightArm);
            SetAnimatorFloat(leftLegParameter, state.leftLeg);
            SetAnimatorFloat(rightLegParameter, state.rightLeg);
            SetAnimatorFloat(movementFactorParameter, MovementFactor);
            SetAnimatorFloat(gripFactorParameter, GripFactor);
            SetAnimatorFloat(aimFactorParameter, AimFactor);
        }

        private void SetAnimatorFloat(string parameterName, float value)
        {
            if (animator == null || string.IsNullOrEmpty(parameterName)) return;
            int hash = Animator.StringToHash(parameterName);
            if (floatParameters.Contains(hash)) animator.SetFloat(hash, value);
        }

        private void MarkDirty()
        {
            dirty = true;
            nextSaveAt = Time.unscaledTime + 0.5f;
        }

        private void ClampState()
        {
            state.schemaVersion = 1;
            state.head = Mathf.Clamp01(state.head);
            state.torso = Mathf.Clamp01(state.torso);
            state.leftArm = Mathf.Clamp01(state.leftArm);
            state.rightArm = Mathf.Clamp01(state.rightArm);
            state.leftLeg = Mathf.Clamp01(state.leftLeg);
            state.rightLeg = Mathf.Clamp01(state.rightLeg);
        }

        private void OnDisable()
        {
            if (autoSaveChanges && dirty) SaveToDevice();
        }
    }
}
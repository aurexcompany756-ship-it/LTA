using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterViseme
    {
        Neutral, A, E, I, O, U, M, F, L
    }

    /// <summary>
    /// Lightweight speech mouth driver. It accepts phoneme/viseme events from dialogue, voice-over
    /// or a future audio-analysis layer, and smooths matching blendshapes. A generated lower-lip
    /// fallback keeps basic rigs responsive when no facial blendshapes are imported.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(855)]
    public sealed class AurexCharacterSpeechVisemeDriver : MonoBehaviour
    {
        private sealed class VisemeBinding
        {
            public SkinnedMeshRenderer renderer;
            public int shapeIndex;
            public AurexCharacterViseme viseme;
            public float current;
            public float target;
        }

        [SerializeField] private SkinnedMeshRenderer[] faceMeshes = new SkinnedMeshRenderer[0];
        [SerializeField, Min(1f)] private float blendSpeed = 220f;
        [SerializeField, Range(0.02f, 0.3f)] private float silenceReleaseSeconds = 0.09f;
        [SerializeField, Range(0f, 1f)] private float fallbackJawStrength = 0.75f;
        [SerializeField] private bool allowSimpleRigFallback = true;

        private readonly List<VisemeBinding> bindings = new List<VisemeBinding>();
        private Transform lowerLip;
        private Vector3 appliedPositionOffset;
        private Vector3 appliedScaleMultiplier = Vector3.one;
        private Quaternion appliedRotationOffset = Quaternion.identity;
        private bool talking;
        private float speechAmplitude;
        private float currentFallbackAmplitude;
        private AurexCharacterViseme currentViseme;

        public AurexCharacterViseme CurrentViseme => currentViseme;
        public bool HasVisemeShapes => bindings.Count > 0;
        public bool IsTalking => talking || speechAmplitude > 0.02f;

        public void Initialize(Transform head, SkinnedMeshRenderer[] renderers)
        {
            bindings.Clear();
            if (faceMeshes == null || faceMeshes.Length == 0)
                faceMeshes = renderers ?? new SkinnedMeshRenderer[0];

            for (int i = 0; i < faceMeshes.Length; i++)
                if (faceMeshes[i] != null && faceMeshes[i].sharedMesh != null)
                    DiscoverVisemes(faceMeshes[i]);

            lowerLip = FindNamed(head, "Rig_Lower_Lip");
            appliedPositionOffset = Vector3.zero;
            appliedScaleMultiplier = Vector3.one;
            appliedRotationOffset = Quaternion.identity;
            currentFallbackAmplitude = 0f;
            currentViseme = AurexCharacterViseme.Neutral;
            talking = false;
            speechAmplitude = 0f;
        }

        public void SetTalking(bool value)
        {
            talking = value;
            if (!value) SetViseme(AurexCharacterViseme.Neutral, 0f);
        }

        public void SetViseme(AurexCharacterViseme viseme, float intensity01 = 1f)
        {
            currentViseme = viseme;
            float intensity = viseme == AurexCharacterViseme.Neutral ? 0f : Mathf.Clamp01(intensity01);
            for (int i = 0; i < bindings.Count; i++)
                bindings[i].target = bindings[i].viseme == viseme ? intensity * 100f : 0f;
            speechAmplitude = intensity;
            talking = intensity > 0.01f;
        }

        public bool SetViseme(string phonemeName, float intensity01 = 1f)
        {
            if (string.IsNullOrEmpty(phonemeName)) return false;
            AurexCharacterViseme parsed;
            if (!Enum.TryParse(phonemeName, true, out parsed))
            {
                string normalized = phonemeName.Trim().ToLowerInvariant();
                if (normalized == "aa" || normalized == "ah") parsed = AurexCharacterViseme.A;
                else if (normalized == "oh") parsed = AurexCharacterViseme.O;
                else if (normalized == "ou") parsed = AurexCharacterViseme.U;
                else if (normalized == "mbp" || normalized == "p" || normalized == "b") parsed = AurexCharacterViseme.M;
                else if (normalized == "fv" || normalized == "v") parsed = AurexCharacterViseme.F;
                else return false;
            }
            SetViseme(parsed, intensity01);
            return true;
        }

        public void SetVisemeWeights(float a, float e, float i, float o, float u)
        {
            float[] weights = { Mathf.Clamp01(a), Mathf.Clamp01(e), Mathf.Clamp01(i),
                Mathf.Clamp01(o), Mathf.Clamp01(u) };
            float total = weights[0] + weights[1] + weights[2] + weights[3] + weights[4];
            float scale = total > 1f ? 1f / total : 1f;
            for (int n = 0; n < weights.Length; n++) weights[n] *= scale;
            for (int b = 0; b < bindings.Count; b++) bindings[b].target = 0f;

            SetChannel(AurexCharacterViseme.A, weights[0]);
            SetChannel(AurexCharacterViseme.E, weights[1]);
            SetChannel(AurexCharacterViseme.I, weights[2]);
            SetChannel(AurexCharacterViseme.O, weights[3]);
            SetChannel(AurexCharacterViseme.U, weights[4]);
            speechAmplitude = Mathf.Clamp01(total);
            talking = speechAmplitude > 0.01f;
            currentViseme = AurexCharacterViseme.Neutral;
        }

        /// <summary>Amplitude-only fallback for a voice analyzer without phoneme classification.</summary>
        public void SetSpeechAmplitude(float amplitude01)
        {
            speechAmplitude = Mathf.Clamp01(amplitude01);
            currentViseme = AurexCharacterViseme.Neutral;
            talking = speechAmplitude > 0.02f;
            if (bindings.Count > 0)
            {
                for (int b = 0; b < bindings.Count; b++) bindings[b].target = 0f;
                SetChannel(AurexCharacterViseme.A, speechAmplitude * 0.72f);
                SetChannel(AurexCharacterViseme.O, speechAmplitude * 0.28f);
            }
        }

        public void SetSilence()
        {
            talking = false;
            speechAmplitude = 0f;
            currentViseme = AurexCharacterViseme.Neutral;
            for (int i = 0; i < bindings.Count; i++) bindings[i].target = 0f;
        }

        private void LateUpdate()
        {
            float dt = Mathf.Clamp(Time.deltaTime, 0.0001f, 0.05f);
            float step = Mathf.Max(1f, blendSpeed) * dt;
            float maxStep = talking ? step : step * Mathf.Clamp01(0.12f / Mathf.Max(0.02f, silenceReleaseSeconds));
            for (int i = 0; i < bindings.Count; i++)
            {
                VisemeBinding binding = bindings[i];
                if (binding.renderer == null) continue;
                binding.current = Mathf.MoveTowards(binding.current, binding.target, maxStep);
                binding.renderer.SetBlendShapeWeight(binding.shapeIndex, binding.current);
            }

            if (allowSimpleRigFallback && (bindings.Count == 0 || !HasOpenMouthViseme()))
                ApplyLowerLipFallback(dt);
        }

        private void DiscoverVisemes(SkinnedMeshRenderer renderer)
        {
            AddChannel(renderer, AurexCharacterViseme.A, "viseme_aa", "viseme_a", "mouth_a", "phoneme_a", "mouthopen");
            AddChannel(renderer, AurexCharacterViseme.E, "viseme_e", "mouth_e", "phoneme_e");
            AddChannel(renderer, AurexCharacterViseme.I, "viseme_i", "mouth_i", "phoneme_i");
            AddChannel(renderer, AurexCharacterViseme.O, "viseme_oh", "viseme_o", "mouth_o", "phoneme_o");
            AddChannel(renderer, AurexCharacterViseme.U, "viseme_ou", "viseme_u", "mouth_u", "phoneme_u");
            AddChannel(renderer, AurexCharacterViseme.M, "viseme_mbp", "viseme_m", "mouth_m", "phoneme_m");
            AddChannel(renderer, AurexCharacterViseme.F, "viseme_fv", "viseme_f", "mouth_f", "phoneme_f");
            AddChannel(renderer, AurexCharacterViseme.L, "viseme_l", "mouth_l", "phoneme_l");
        }

        private void AddChannel(SkinnedMeshRenderer renderer, AurexCharacterViseme viseme, params string[] aliases)
        {
            for (int shapeIndex = 0; shapeIndex < renderer.sharedMesh.blendShapeCount; shapeIndex++)
            {
                string shapeName = Normalize(renderer.sharedMesh.GetBlendShapeName(shapeIndex));
                for (int a = 0; a < aliases.Length; a++)
                {
                    if (!shapeName.Contains(Normalize(aliases[a]))) continue;
                    bindings.Add(new VisemeBinding { renderer = renderer, shapeIndex = shapeIndex, viseme = viseme });
                    break;
                }
            }
        }

        private void SetChannel(AurexCharacterViseme viseme, float weight01)
        {
            float target = Mathf.Clamp01(weight01) * 100f;
            for (int i = 0; i < bindings.Count; i++)
                if (bindings[i].viseme == viseme) bindings[i].target = target;
        }

        private bool HasOpenMouthViseme()
        {
            for (int i = 0; i < bindings.Count; i++)
                if (bindings[i].viseme == AurexCharacterViseme.A || bindings[i].viseme == AurexCharacterViseme.O)
                    return true;
            return false;
        }

        private void ApplyLowerLipFallback(float dt)
        {
            if (lowerLip == null) return;
            lowerLip.localPosition -= appliedPositionOffset;
            lowerLip.localScale = DivideScale(lowerLip.localScale, appliedScaleMultiplier);
            lowerLip.localRotation = lowerLip.localRotation * Quaternion.Inverse(appliedRotationOffset);

            float target = talking ? speechAmplitude * GetFallbackOpeningFactor(currentViseme) : 0f;
            float blend = 1f - Mathf.Exp(-Mathf.Max(1f, blendSpeed * 0.075f) * dt);
            currentFallbackAmplitude = Mathf.Lerp(currentFallbackAmplitude, target, blend);
            float amount = currentFallbackAmplitude * fallbackJawStrength;
            appliedPositionOffset = Vector3.down * (amount * 0.012f);
            appliedScaleMultiplier = new Vector3(1f, 1f + amount * 0.55f, 1f);
            appliedRotationOffset = Quaternion.Euler(-amount * 16f, 0f, 0f);

            lowerLip.localPosition += appliedPositionOffset;
            lowerLip.localScale = Vector3.Scale(lowerLip.localScale, appliedScaleMultiplier);
            lowerLip.localRotation = lowerLip.localRotation * appliedRotationOffset;
        }

        private float GetFallbackOpeningFactor(AurexCharacterViseme viseme)
        {
            switch (viseme)
            {
                case AurexCharacterViseme.A: return 1f;
                case AurexCharacterViseme.E: return 0.72f;
                case AurexCharacterViseme.I: return 0.28f;
                case AurexCharacterViseme.O: return 0.90f;
                case AurexCharacterViseme.U: return 0.50f;
                case AurexCharacterViseme.M: return 0f;
                case AurexCharacterViseme.F: return 0.12f;
                case AurexCharacterViseme.L: return 0.40f;
                default: return 1f;
            }
        }

        private static Vector3 DivideScale(Vector3 value, Vector3 divisor)
        {
            return new Vector3(
                Mathf.Abs(divisor.x) > 0.0001f ? value.x / divisor.x : value.x,
                Mathf.Abs(divisor.y) > 0.0001f ? value.y / divisor.y : value.y,
                Mathf.Abs(divisor.z) > 0.0001f ? value.z / divisor.z : value.z);
        }

        private static string Normalize(string value)
        {
            return value.ToLowerInvariant().Replace("_", string.Empty).Replace(" ", string.Empty)
                .Replace("-", string.Empty).Replace(".", string.Empty);
        }

        private static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == name) return all[i];
            return null;
        }

        private void OnDisable()
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].renderer != null)
                    bindings[i].renderer.SetBlendShapeWeight(bindings[i].shapeIndex, 0f);
                bindings[i].current = 0f;
                bindings[i].target = 0f;
            }
            if (lowerLip != null)
            {
                lowerLip.localPosition -= appliedPositionOffset;
                lowerLip.localScale = DivideScale(lowerLip.localScale, appliedScaleMultiplier);
                lowerLip.localRotation = lowerLip.localRotation * Quaternion.Inverse(appliedRotationOffset);
            }
            appliedPositionOffset = Vector3.zero;
            appliedScaleMultiplier = Vector3.one;
            appliedRotationOffset = Quaternion.identity;
            currentFallbackAmplitude = 0f;
        }
    }
}
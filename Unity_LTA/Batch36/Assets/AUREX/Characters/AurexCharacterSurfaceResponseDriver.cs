using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    /// <summary>
    /// Drives optional wetness, dirt and snow shader properties through MaterialPropertyBlock.
    /// Shared materials are never cloned or mutated, keeping renderer batching and asset ownership intact.
    /// Shader properties are optional; unsupported materials are simply skipped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterSurfaceResponseDriver : MonoBehaviour
    {
        private sealed class SurfaceBinding
        {
            public Renderer renderer;
            public bool wet;
            public bool dirt;
            public bool snow;
            public MaterialPropertyBlock block;
            public MaterialPropertyBlock originalBlock;
        }

        private static readonly int WetnessId = Shader.PropertyToID("_Wetness");
        private static readonly int DirtId = Shader.PropertyToID("_Dirt");
        private static readonly int SnowId = Shader.PropertyToID("_Snow");
        private static readonly int WetnessAltId = Shader.PropertyToID("_WetnessAmount");
        private static readonly int DirtAltId = Shader.PropertyToID("_DirtAmount");
        private static readonly int SnowAltId = Shader.PropertyToID("_SnowAmount");

        [SerializeField] private Renderer[] skinRenderers = new Renderer[0];
        [SerializeField] private Renderer[] clothingRenderers = new Renderer[0];
        [SerializeField] private Renderer[] hairRenderers = new Renderer[0];
        [SerializeField, Min(0.1f)] private float responseSpeed = 2.5f;
        [SerializeField, Range(0f, 1f)] private float snowColdThreshold = 0.2f;

        private readonly List<SurfaceBinding> bindings = new List<SurfaceBinding>();
        private readonly HashSet<Renderer> added = new HashSet<Renderer>();
        private float targetWetness;
        private float targetDirt;
        private float targetSnow;
        private float wetness;
        private float dirt;
        private float snow;
        private bool initialized;

        public float Wetness01 => wetness;
        public float Dirt01 => dirt;
        public float Snow01 => snow;

        public void Initialize(Renderer[] allRenderers)
        {
            bindings.Clear();
            added.Clear();
            AddBindings(skinRenderers);
            AddBindings(clothingRenderers);
            AddBindings(hairRenderers);
            if (bindings.Count == 0 && allRenderers != null) AddBindings(allRenderers);
            initialized = true;
            ApplyValues();
        }

        public void SetSurfaceState(float wetness01, float dirt01, float snow01)
        {
            targetWetness = Mathf.Clamp01(wetness01);
            targetDirt = Mathf.Clamp01(dirt01);
            targetSnow = Mathf.Clamp01(snow01);
        }

        public void SetRainExposure(float rain01, float windDrivenRain01)
        {
            float rain = Mathf.Clamp01(rain01);
            targetWetness = Mathf.Clamp01(rain * 0.72f + Mathf.Clamp01(windDrivenRain01) * 0.28f);
        }

        public void SetSnowExposure(float snow01, float temperatureComfort01)
        {
            targetSnow = Mathf.Clamp01(snow01) * (temperatureComfort01 <= snowColdThreshold ? 1f : 0.15f);
        }

        public void AddDirt(float amount01)
        {
            targetDirt = Mathf.Clamp01(targetDirt + amount01);
        }

        public void ClearDirt()
        {
            targetDirt = 0f;
        }

        public void Dry(float amount01)
        {
            targetWetness = Mathf.Clamp01(targetWetness - Mathf.Abs(amount01));
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            float blend = 1f - Mathf.Exp(-Mathf.Max(0.1f, responseSpeed) * Mathf.Clamp(Time.deltaTime, 0f, 0.05f));
            wetness = Mathf.Lerp(wetness, targetWetness, blend);
            dirt = Mathf.Lerp(dirt, targetDirt, blend);
            snow = Mathf.Lerp(snow, targetSnow, blend);
            ApplyValues();
        }

        private void AddBindings(Renderer[] renderers)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !added.Add(renderer)) continue;
                Material[] materials = renderer.sharedMaterials;
                bool hasWet = false, hasDirt = false, hasSnow = false;
                for (int m = 0; m < materials.Length; m++)
                {
                    Material material = materials[m];
                    if (material == null) continue;
                    hasWet |= material.HasProperty(WetnessId) || material.HasProperty(WetnessAltId);
                    hasDirt |= material.HasProperty(DirtId) || material.HasProperty(DirtAltId);
                    hasSnow |= material.HasProperty(SnowId) || material.HasProperty(SnowAltId);
                }
                if (!hasWet && !hasDirt && !hasSnow) continue;
                bindings.Add(new SurfaceBinding
                {
                    renderer = renderer,
                    wet = hasWet,
                    dirt = hasDirt,
                    snow = hasSnow,
                    block = new MaterialPropertyBlock(),
                    originalBlock = new MaterialPropertyBlock()
                });
                renderer.GetPropertyBlock(bindings[bindings.Count - 1].originalBlock);
            }
        }

        private void ApplyValues()
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                SurfaceBinding binding = bindings[i];
                if (binding.renderer == null) continue;
                binding.renderer.GetPropertyBlock(binding.block);
                if (binding.wet)
                {
                    binding.block.SetFloat(WetnessId, wetness);
                    binding.block.SetFloat(WetnessAltId, wetness);
                }
                if (binding.dirt)
                {
                    binding.block.SetFloat(DirtId, dirt);
                    binding.block.SetFloat(DirtAltId, dirt);
                }
                if (binding.snow)
                {
                    binding.block.SetFloat(SnowId, snow);
                    binding.block.SetFloat(SnowAltId, snow);
                }
                binding.renderer.SetPropertyBlock(binding.block);
            }
        }

        private void OnDisable()
        {
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].renderer == null) continue;
                bindings[i].renderer.SetPropertyBlock(bindings[i].originalBlock);
            }
        }
    }
}
using System;
using UnityEngine;

namespace AUREX.Engine
{
    [Serializable]
    public sealed class AurexCharacterCustomizationState
    {
        public int schemaVersion = 1;
        public string presetName = "Harbour Explorer";
        [Range(0.85f, 1.18f)] public float headScale = 1f;
        [Range(0.88f, 1.16f)] public float shoulderWidth = 1f;
        [Range(0.88f, 1.16f)] public float torsoHeight = 1f;
        [Range(0.88f, 1.16f)] public float armThickness = 1f;
        [Range(0.90f, 1.12f)] public float legLength = 1f;
        [Range(0.8f, 1.2f)] public float hairScale = 1f;
        public Color skinColor = new Color(0.61f, 0.43f, 0.32f, 1f);
        public Color hairColor = new Color(0.08f, 0.05f, 0.035f, 1f);
        public Color eyeColor = new Color(0.20f, 0.12f, 0.075f, 1f);
        public Color outfitColor = new Color(0.25f, 0.34f, 0.38f, 1f);
        public int hairstyleIndex;
        public int facialHairIndex;
        public int outfitIndex;
        public int accessoryIndex;
    }

    [Serializable]
    public sealed class AurexCharacterRendererOption
    {
        public string optionName;
        public Renderer[] renderers = new Renderer[0];
    }

    /// <summary>
    /// Runtime character appearance state with safe optional rig bindings, renderer tinting,
    /// selectable visual groups and versioned JSON persistence through PlayerPrefs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterCustomizationDriver : MonoBehaviour
    {
        private const string SaveKey = "AUREX.LTA.CharacterAppearance.v1";
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Rig bindings (optional)")]
        [SerializeField] private Transform headRoot;
        [SerializeField] private Transform upperBodyRoot;
        [SerializeField] private Transform[] armRoots = new Transform[0];
        [SerializeField] private Transform[] legRoots = new Transform[0];
        [SerializeField] private Transform hairRoot;

        [Header("Tint groups (assign matching renderers)")]
        [SerializeField] private Renderer[] skinRenderers = new Renderer[0];
        [SerializeField] private Renderer[] hairRenderers = new Renderer[0];
        [SerializeField] private Renderer[] eyeRenderers = new Renderer[0];
        [SerializeField] private Renderer[] outfitRenderers = new Renderer[0];

        [Header("Visual options (each entry can contain several renderers)")]
        [SerializeField] private AurexCharacterRendererOption[] hairstyles = new AurexCharacterRendererOption[0];
        [SerializeField] private AurexCharacterRendererOption[] facialHair = new AurexCharacterRendererOption[0];
        [SerializeField] private AurexCharacterRendererOption[] outfits = new AurexCharacterRendererOption[0];
        [SerializeField] private AurexCharacterRendererOption[] accessories = new AurexCharacterRendererOption[0];

        private Vector3 headBaseScale = Vector3.one;
        private Vector3 bodyBaseScale = Vector3.one;
        private Vector3 hairBaseScale = Vector3.one;
        private Vector3[] armBaseScales = new Vector3[0];
        private Vector3[] legBaseScales = new Vector3[0];
        private MaterialPropertyBlock propertyBlock;
        private AurexCharacterCustomizationState currentState = new AurexCharacterCustomizationState();

        public AurexCharacterCustomizationState CurrentState => currentState;

        public void Initialize(Transform head, Transform upperBody, Transform[] lowerArms, Renderer[] allRenderers)
        {
            if (headRoot == null) headRoot = head;
            if (upperBodyRoot == null) upperBodyRoot = upperBody;
            if ((armRoots == null || armRoots.Length == 0) && lowerArms != null)
                armRoots = lowerArms;
            AutoClassifyRenderers(allRenderers);
            if (hairRoot == null)
            {
                Transform[] hierarchy = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < hierarchy.Length; i++)
                    if (hierarchy[i] != null && hierarchy[i].name.StartsWith("Rig_Hair", StringComparison.OrdinalIgnoreCase))
                    {
                        hairRoot = hierarchy[i];
                        break;
                    }
            }
            if (headRoot != null) headBaseScale = headRoot.localScale;
            if (upperBodyRoot != null) bodyBaseScale = upperBodyRoot.localScale;
            if (hairRoot != null) hairBaseScale = hairRoot.localScale;
            CaptureScales(armRoots, ref armBaseScales);
            CaptureScales(legRoots, ref legBaseScales);
            propertyBlock = new MaterialPropertyBlock();
            if (currentState == null) currentState = new AurexCharacterCustomizationState();
            if (!LoadFromDevice()) ApplyState(currentState);
        }

        public void ApplyState(AurexCharacterCustomizationState state)
        {
            if (state == null) return;
            currentState = state;
            currentState.schemaVersion = 1;
            currentState.headScale = Mathf.Clamp(currentState.headScale, 0.85f, 1.18f);
            currentState.shoulderWidth = Mathf.Clamp(currentState.shoulderWidth, 0.88f, 1.16f);
            currentState.torsoHeight = Mathf.Clamp(currentState.torsoHeight, 0.88f, 1.16f);
            currentState.armThickness = Mathf.Clamp(currentState.armThickness, 0.88f, 1.16f);
            currentState.legLength = Mathf.Clamp(currentState.legLength, 0.90f, 1.12f);
            currentState.hairScale = Mathf.Clamp(currentState.hairScale, 0.8f, 1.2f);
            currentState.hairstyleIndex = ClampOptionIndex(currentState.hairstyleIndex, hairstyles);
            currentState.facialHairIndex = ClampOptionIndex(currentState.facialHairIndex, facialHair);
            currentState.outfitIndex = ClampOptionIndex(currentState.outfitIndex, outfits);
            currentState.accessoryIndex = ClampOptionIndex(currentState.accessoryIndex, accessories);

            if (headRoot != null) headRoot.localScale = headBaseScale * currentState.headScale;
            if (upperBodyRoot != null)
            {
                Vector3 scale = bodyBaseScale;
                scale.x *= currentState.shoulderWidth;
                scale.y *= currentState.torsoHeight;
                upperBodyRoot.localScale = scale;
            }
            ApplyScaleGroup(armRoots, armBaseScales, currentState.armThickness, 1f, currentState.armThickness);
            ApplyScaleGroup(legRoots, legBaseScales, 1f, currentState.legLength, 1f);
            if (hairRoot != null) hairRoot.localScale = hairBaseScale * currentState.hairScale;

            ApplyTint(skinRenderers, currentState.skinColor);
            ApplyTint(hairRenderers, currentState.hairColor);
            ApplyTint(eyeRenderers, currentState.eyeColor);
            ApplyTint(outfitRenderers, currentState.outfitColor);
            ApplyOption(hairstyles, currentState.hairstyleIndex);
            ApplyOption(facialHair, currentState.facialHairIndex);
            ApplyOption(outfits, currentState.outfitIndex);
            ApplyOption(accessories, currentState.accessoryIndex);
        }

        public void ApplyAndSaveState(AurexCharacterCustomizationState state)
        {
            ApplyState(state);
            SaveToDevice();
        }

        public void SaveToDevice()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(currentState));
            PlayerPrefs.Save();
        }

        public bool LoadFromDevice()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return false;
            return ImportJson(PlayerPrefs.GetString(SaveKey));
        }

        public string ExportJson()
        {
            return JsonUtility.ToJson(currentState, true);
        }

        public bool ImportJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                AurexCharacterCustomizationState parsed = JsonUtility.FromJson<AurexCharacterCustomizationState>(json);
                if (parsed == null || parsed.schemaVersion < 1 || parsed.schemaVersion > 1) return false;
                ApplyState(parsed);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void SetHairstyle(int index)
        {
            currentState.hairstyleIndex = index;
            ApplyOption(hairstyles, index);
        }

        public void SetOutfit(int index)
        {
            currentState.outfitIndex = index;
            ApplyOption(outfits, index);
        }

        public void SetAccessory(int index)
        {
            currentState.accessoryIndex = index;
            ApplyOption(accessories, index);
        }

        private void AutoClassifyRenderers(Renderer[] allRenderers)
        {
            if (allRenderers == null || allRenderers.Length == 0) return;
            System.Collections.Generic.List<Renderer> skin = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Renderer> hair = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Renderer> eyes = new System.Collections.Generic.List<Renderer>();
            System.Collections.Generic.List<Renderer> clothes = new System.Collections.Generic.List<Renderer>();
            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer renderer = allRenderers[i];
                if (renderer == null) continue;
                string name = renderer.name.ToLowerInvariant();
                if (name.Contains("hair") || name.Contains("ponytail")) hair.Add(renderer);
                else if (name.Contains("eye") || name.Contains("iris") || name.Contains("pupil")) eyes.Add(renderer);
                else if (name.Contains("skin") || name.Contains("face") || name.Contains("hand") || name.Contains("body")) skin.Add(renderer);
                else if (name.Contains("shirt") || name.Contains("jacket") || name.Contains("pant") || name.Contains("boot")
                    || name.Contains("cloth") || name.Contains("outfit") || name.Contains("sleeve")) clothes.Add(renderer);
            }
            if (skinRenderers == null || skinRenderers.Length == 0) skinRenderers = skin.ToArray();
            if (hairRenderers == null || hairRenderers.Length == 0) hairRenderers = hair.ToArray();
            if (eyeRenderers == null || eyeRenderers.Length == 0) eyeRenderers = eyes.ToArray();
            if (outfitRenderers == null || outfitRenderers.Length == 0) outfitRenderers = clothes.ToArray();
        }

        private void ApplyTint(Renderer[] renderers, Color color)
        {
            if (renderers == null) return;
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, color);
                propertyBlock.SetColor(ColorId, color);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private static int ClampOptionIndex(int index, AurexCharacterRendererOption[] options)
        {
            return options == null || options.Length == 0 ? 0 : Mathf.Clamp(index, 0, options.Length - 1);
        }

        private static void ApplyOption(AurexCharacterRendererOption[] options, int selectedIndex)
        {
            if (options == null) return;
            int safeIndex = options.Length == 0 ? -1 : Mathf.Clamp(selectedIndex, 0, options.Length - 1);
            for (int i = 0; i < options.Length; i++)
            {
                AurexCharacterRendererOption option = options[i];
                if (option == null || option.renderers == null) continue;
                bool active = i == safeIndex;
                for (int r = 0; r < option.renderers.Length; r++)
                    if (option.renderers[r] != null) option.renderers[r].gameObject.SetActive(active);
            }
        }

        private static void CaptureScales(Transform[] transforms, ref Vector3[] scales)
        {
            int count = transforms != null ? transforms.Length : 0;
            scales = new Vector3[count];
            for (int i = 0; i < count; i++) scales[i] = transforms[i] != null ? transforms[i].localScale : Vector3.one;
        }

        private static void ApplyScaleGroup(Transform[] transforms, Vector3[] baseScales,
            float xMultiplier, float yMultiplier, float zMultiplier)
        {
            if (transforms == null || baseScales == null) return;
            int count = Mathf.Min(transforms.Length, baseScales.Length);
            for (int i = 0; i < count; i++)
            {
                if (transforms[i] == null) continue;
                Vector3 scale = baseScales[i];
                scale.x *= xMultiplier;
                scale.y *= yMultiplier;
                scale.z *= zMultiplier;
                transforms[i].localScale = scale;
            }
        }
    }
}
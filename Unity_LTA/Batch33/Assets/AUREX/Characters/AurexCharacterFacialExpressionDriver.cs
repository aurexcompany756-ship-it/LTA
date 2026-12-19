using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterExpression
    {
        Neutral,
        Smile,
        Sad,
        Angry,
        Surprised,
        Focused,
        Tired
    }

    /// <summary>
    /// Drives optional facial blendshapes and the Batch 31 eyelid-detail fallback.
    /// Unknown blendshape names are ignored; the component is safe on rigs without face shapes.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(790)]
    public sealed class AurexCharacterFacialExpressionDriver : MonoBehaviour
    {
        private enum Channel { Smile, Frown, BrowDown, BrowUp, JawOpen, Squint, BlinkLeft, BlinkRight }

        private sealed class ShapeBinding
        {
            public SkinnedMeshRenderer renderer;
            public int index;
            public Channel channel;
            public float current;
            public float target;
        }

        [SerializeField, Min(1f)] private float blendSpeed = 180f;
        [SerializeField, Min(0.5f)] private float blinkIntervalMin = 2.2f;
        [SerializeField, Min(0.5f)] private float blinkIntervalMax = 5.1f;
        [SerializeField, Min(0.04f)] private float blinkDuration = 0.15f;
        [SerializeField] private bool automaticBlinking = true;
        [SerializeField] private SkinnedMeshRenderer[] faceMeshes = new SkinnedMeshRenderer[0];

        private readonly List<ShapeBinding> shapes = new List<ShapeBinding>();
        private Transform leftEyelid;
        private Transform rightEyelid;
        private Vector3 leftEyelidOpenScale;
        private Vector3 rightEyelidOpenScale;
        private float nextBlinkAt;
        private float blinkStartedAt = -1f;
        private AurexCharacterExpression expression;
        private float expressionIntensity = 1f;
        private Transform[] browBones = new Transform[0];
        private Quaternion[] browBaseRotations = new Quaternion[0];
        private Vector3[] browBasePositions = new Vector3[0];
        private Transform upperLip;
        private Transform lowerLip;
        private Vector3 upperLipBaseScale;
        private Vector3 lowerLipBaseScale;
        private Vector3 lowerLipBasePosition;
        private Quaternion upperLipBaseRotation;
        private Quaternion lowerLipBaseRotation;

        public AurexCharacterExpression CurrentExpression => expression;
        public bool IsBlinking => blinkStartedAt >= 0f && Time.time - blinkStartedAt < blinkDuration;

        public void Initialize(Transform head, SkinnedMeshRenderer[] renderers)
        {
            shapes.Clear();
            if (faceMeshes == null || faceMeshes.Length == 0)
                faceMeshes = renderers ?? new SkinnedMeshRenderer[0];

            for (int i = 0; i < faceMeshes.Length; i++)
            {
                SkinnedMeshRenderer face = faceMeshes[i];
                if (face == null || face.sharedMesh == null) continue;
                AddBindings(face);
            }

            leftEyelid = FindChild(head, "Rig_Eyelid_L");
            rightEyelid = FindChild(head, "Rig_Eyelid_R");
            if (leftEyelid != null) leftEyelidOpenScale = leftEyelid.localScale;
            if (rightEyelid != null) rightEyelidOpenScale = rightEyelid.localScale;
            if (head != null)
            {
                Transform[] all = head.GetComponentsInChildren<Transform>(true);
                List<Transform> brows = new List<Transform>();
                for (int i = 0; i < all.Length; i++)
                    if (all[i] != null && all[i].name.StartsWith("Rig_BrowFiber", StringComparison.Ordinal)) brows.Add(all[i]);
                browBones = brows.ToArray();
                browBaseRotations = new Quaternion[browBones.Length];
                browBasePositions = new Vector3[browBones.Length];
                for (int i = 0; i < browBones.Length; i++)
                {
                    browBaseRotations[i] = browBones[i].localRotation;
                    browBasePositions[i] = browBones[i].localPosition;
                }
                upperLip = FindChild(head, "Rig_Upper_Lip");
                lowerLip = FindChild(head, "Rig_Lower_Lip");
                if (upperLip != null) { upperLipBaseScale = upperLip.localScale; upperLipBaseRotation = upperLip.localRotation; }
                if (lowerLip != null) { lowerLipBaseScale = lowerLip.localScale; lowerLipBasePosition = lowerLip.localPosition; lowerLipBaseRotation = lowerLip.localRotation; }
            }
            expression = AurexCharacterExpression.Neutral;
            ApplyExpressionTargets(expression, 1f);
            ScheduleNextBlink();
            ApplyFallbackBlink(0f);
        }

        public void SetExpression(AurexCharacterExpression value, float expressionIntensity = 1f)
        {
            expression = value;
            this.expressionIntensity = Mathf.Clamp01(expressionIntensity);
            ApplyExpressionTargets(expression, this.expressionIntensity);
        }

        public void TriggerBlink()
        {
            blinkStartedAt = Time.time;
            ScheduleNextBlink();
        }

        public void SetAutomaticBlinking(bool enabled)
        {
            automaticBlinking = enabled;
            if (enabled) ScheduleNextBlink();
            else blinkStartedAt = -1f;
        }

        private void LateUpdate()
        {
            if (automaticBlinking && blinkStartedAt < 0f && Time.time >= nextBlinkAt)
                TriggerBlink();

            float blink = 0f;
            if (blinkStartedAt >= 0f)
            {
                float t = Mathf.Clamp01((Time.time - blinkStartedAt) / Mathf.Max(0.04f, blinkDuration));
                blink = Mathf.Sin(t * Mathf.PI);
                if (t >= 1f) blinkStartedAt = -1f;
            }

            float step = Mathf.Max(1f, blendSpeed) * Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            for (int i = 0; i < shapes.Count; i++)
            {
                ShapeBinding binding = shapes[i];
                if (binding.renderer == null) continue;
                float target = binding.target;
                if (binding.channel == Channel.BlinkLeft || binding.channel == Channel.BlinkRight)
                    target = Mathf.Max(target, blink * 100f);
                binding.current = Mathf.MoveTowards(binding.current, target, step);
                binding.renderer.SetBlendShapeWeight(binding.index, binding.current);
            }

            if (!HasBlinkShape(Channel.BlinkLeft) || !HasBlinkShape(Channel.BlinkRight))
                ApplyFallbackBlink(blink);
            ApplyFallbackExpression();
        }

        private void AddBindings(SkinnedMeshRenderer renderer)
        {
            AddChannel(renderer, Channel.Smile, "smile", "mouthsmile", "smileleft", "smileright");
            AddChannel(renderer, Channel.Frown, "frown", "sadmouth", "mouthsad");
            AddChannel(renderer, Channel.BrowDown, "browdown", "browlower", "angrybrow");
            AddChannel(renderer, Channel.BrowUp, "browup", "browraise", "surprisebrow");
            AddChannel(renderer, Channel.JawOpen, "jawopen", "mouthopen", "openmouth");
            AddChannel(renderer, Channel.Squint, "squint", "eyesquint");
            AddChannel(renderer, Channel.BlinkLeft, "blinkleft", "eyeblinkleft", "lefteyeclose");
            AddChannel(renderer, Channel.BlinkRight, "blinkright", "eyeblinkright", "righteyeclose");
        }

        private void AddChannel(SkinnedMeshRenderer renderer, Channel channel, params string[] aliases)
        {
            int count = renderer.sharedMesh.blendShapeCount;
            for (int shapeIndex = 0; shapeIndex < count; shapeIndex++)
            {
                string shapeName = renderer.sharedMesh.GetBlendShapeName(shapeIndex).ToLowerInvariant()
                    .Replace("_", string.Empty).Replace(" ", string.Empty).Replace("-", string.Empty);
                for (int a = 0; a < aliases.Length; a++)
                {
                    if (!shapeName.Contains(aliases[a])) continue;
                    shapes.Add(new ShapeBinding { renderer = renderer, index = shapeIndex, channel = channel });
                    break;
                }
            }
        }

        private void ApplyExpressionTargets(AurexCharacterExpression value, float scale)
        {
            for (int i = 0; i < shapes.Count; i++) shapes[i].target = 0f;
            switch (value)
            {
                case AurexCharacterExpression.Smile:
                    SetTarget(Channel.Smile, 76f * scale);
                    SetTarget(Channel.BrowUp, 8f * scale);
                    break;
                case AurexCharacterExpression.Sad:
                    SetTarget(Channel.Frown, 62f * scale);
                    SetTarget(Channel.BrowUp, 20f * scale);
                    break;
                case AurexCharacterExpression.Angry:
                    SetTarget(Channel.BrowDown, 72f * scale);
                    SetTarget(Channel.Squint, 26f * scale);
                    break;
                case AurexCharacterExpression.Surprised:
                    SetTarget(Channel.BrowUp, 78f * scale);
                    SetTarget(Channel.JawOpen, 42f * scale);
                    break;
                case AurexCharacterExpression.Focused:
                    SetTarget(Channel.BrowDown, 26f * scale);
                    SetTarget(Channel.Squint, 20f * scale);
                    break;
                case AurexCharacterExpression.Tired:
                    SetTarget(Channel.Squint, 58f * scale);
                    SetTarget(Channel.BlinkLeft, 16f * scale);
                    SetTarget(Channel.BlinkRight, 16f * scale);
                    break;
            }
        }

        private void SetTarget(Channel channel, float weight)
        {
            for (int i = 0; i < shapes.Count; i++)
                if (shapes[i].channel == channel) shapes[i].target = Mathf.Clamp(weight, 0f, 100f);
        }

        private bool HasBlinkShape(Channel channel)
        {
            for (int i = 0; i < shapes.Count; i++)
                if (shapes[i].channel == channel) return true;
            return false;
        }

        private void ApplyFallbackExpression()
        {
            float strength = expressionIntensity;
            if (!HasChannel(Channel.BrowDown) && !HasChannel(Channel.BrowUp))
            {
                float browAngle = expression == AurexCharacterExpression.Angry ? 10f
                    : expression == AurexCharacterExpression.Sad ? -6f : 0f;
                float browLift = expression == AurexCharacterExpression.Surprised ? 0.010f
                    : expression == AurexCharacterExpression.Sad ? 0.004f
                    : expression == AurexCharacterExpression.Angry ? -0.003f : 0f;
                for (int i = 0; i < browBones.Length; i++)
                {
                    if (browBones[i] == null) continue;
                    float side = i < browBones.Length / 2 ? -1f : 1f;
                    browBones[i].localRotation = browBaseRotations[i]
                        * Quaternion.Euler(0f, 0f, side * browAngle * strength);
                    browBones[i].localPosition = browBasePositions[i] + Vector3.up * (browLift * strength);
                }
            }

            if (!HasChannel(Channel.Smile) && !HasChannel(Channel.Frown) && !HasChannel(Channel.JawOpen))
            {
                float smile = expression == AurexCharacterExpression.Smile ? 0.10f : 0f;
                float open = expression == AurexCharacterExpression.Surprised ? 0.014f
                    : expression == AurexCharacterExpression.Angry ? 0.004f : 0f;
                float down = expression == AurexCharacterExpression.Sad ? 0.007f : open;
                if (upperLip != null)
                {
                    Vector3 scale = upperLipBaseScale;
                    scale.x *= 1f + smile * strength;
                    upperLip.localScale = scale;
                    upperLip.localRotation = upperLipBaseRotation
                        * Quaternion.Euler(0f, 0f, expression == AurexCharacterExpression.Angry ? 3f * strength : 0f);
                }
                if (lowerLip != null)
                {
                    Vector3 scale = lowerLipBaseScale;
                    scale.x *= 1f + smile * strength;
                    scale.y *= 1f + (open > 0f ? 0.65f : 0f) * strength;
                    lowerLip.localScale = scale;
                    lowerLip.localPosition = lowerLipBasePosition + Vector3.down * (down * strength);
                    lowerLip.localRotation = lowerLipBaseRotation;
                }
            }
        }

        private bool HasChannel(Channel channel)
        {
            for (int i = 0; i < shapes.Count; i++)
                if (shapes[i].channel == channel) return true;
            return false;
        }

        private void ApplyFallbackBlink(float amount)
        {
            if (leftEyelid != null)
            {
                Vector3 scale = leftEyelidOpenScale;
                scale.y = Mathf.Lerp(leftEyelidOpenScale.y, Mathf.Max(leftEyelidOpenScale.y, 0.055f), amount);
                leftEyelid.localScale = scale;
            }
            if (rightEyelid != null)
            {
                Vector3 scale = rightEyelidOpenScale;
                scale.y = Mathf.Lerp(rightEyelidOpenScale.y, Mathf.Max(rightEyelidOpenScale.y, 0.055f), amount);
                rightEyelid.localScale = scale;
            }
        }

        private void ScheduleNextBlink()
        {
            float minimum = Mathf.Max(0.5f, blinkIntervalMin);
            float maximum = Mathf.Max(minimum + 0.1f, blinkIntervalMax);
            nextBlinkAt = Time.time + UnityEngine.Random.Range(minimum, maximum);
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == childName) return all[i];
            return null;
        }
    }
}
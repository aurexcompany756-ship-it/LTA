using System;
using System.Collections.Generic;
using UnityEngine;

namespace AUREX.Engine
{
    public enum AurexCharacterHandPose
    {
        Relaxed, Open, Fist, Grip, Point, Pinch, Phone, Support
    }

    /// <summary>
    /// Procedural hand posing for the finger rig created by AurexCharacterDetailBuilder.
    /// It can coexist with an Animator because every pose is applied as a reversible local offset.
    /// Hand index 0 is the first generated hand; index 1 is the second.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(830)]
    public sealed class AurexCharacterHandPoseDriver : MonoBehaviour
    {
        private sealed class Finger
        {
            public Transform root;
            public Transform middle;
            public Quaternion rootRest;
            public Quaternion middleRest;
            public int index;
            public float currentCurl;
            public float targetCurl;
        }

        private sealed class Hand
        {
            public Finger[] fingers = new Finger[0];
            public Transform thumb;
            public Quaternion thumbRest;
            public float currentThumbCurl;
            public float targetThumbCurl;
            public float currentThumbSpread;
            public float targetThumbSpread;
            public AurexCharacterHandPose pose;
        }

        [SerializeField, Min(0.01f)] private float poseBlendSpeed = 13f;
        [SerializeField] private bool discoverRigOnInitialize = true;

        private readonly List<Hand> hands = new List<Hand>();

        public int HandCount => hands.Count;

        public void Initialize(Transform hierarchyRoot)
        {
            hands.Clear();
            if (hierarchyRoot == null) hierarchyRoot = transform;
            Transform[] all = hierarchyRoot.GetComponentsInChildren<Transform>(true);
            int maximumHand = -1;
            for (int i = 0; i < all.Length; i++)
            {
                Transform candidate = all[i];
                if (candidate == null) continue;
                if (TryGetHandIndex(candidate.name, "Rig_FingerRoot_", out int handIndex, out int fingerIndex))
                    maximumHand = Mathf.Max(maximumHand, handIndex);
                else if (TryGetHandIndex(candidate.name, "Rig_ThumbRoot_", out handIndex, out fingerIndex))
                    maximumHand = Mathf.Max(maximumHand, handIndex);
            }
            if (!discoverRigOnInitialize || maximumHand < 0) return;

            for (int handIndex = 0; handIndex <= maximumHand; handIndex++)
            {
                Hand hand = new Hand();
                List<Finger> fingers = new List<Finger>();
                for (int fingerIndex = 0; fingerIndex < 4; fingerIndex++)
                {
                    Transform root = FindNamed(all, "Rig_FingerRoot_" + handIndex + "_" + fingerIndex);
                    if (root == null) continue;
                    Transform middle = FindNamed(all, "Rig_FingerMiddle_" + handIndex + "_" + fingerIndex);
                    fingers.Add(new Finger
                    {
                        root = root,
                        middle = middle,
                        rootRest = root.localRotation,
                        middleRest = middle != null ? middle.localRotation : Quaternion.identity,
                        index = fingerIndex
                    });
                }
                hand.fingers = fingers.ToArray();
                hand.thumb = FindNamed(all, "Rig_ThumbRoot_" + handIndex);
                if (hand.thumb != null) hand.thumbRest = hand.thumb.localRotation;
                hand.pose = AurexCharacterHandPose.Relaxed;
                hands.Add(hand);
                ApplyPoseTargets(hand, AurexCharacterHandPose.Relaxed);
            }
        }

        public bool SetHandPose(int handIndex, AurexCharacterHandPose pose, float blendSpeedOverride = -1f)
        {
            if (handIndex < 0 || handIndex >= hands.Count) return false;
            Hand hand = hands[handIndex];
            hand.pose = pose;
            ApplyPoseTargets(hand, pose);
            if (blendSpeedOverride > 0f) poseBlendSpeed = blendSpeedOverride;
            return true;
        }

        public bool SetFingerCurl(int handIndex, int fingerIndex, float curl01)
        {
            if (handIndex < 0 || handIndex >= hands.Count) return false;
            Hand hand = hands[handIndex];
            bool found = false;
            for (int i = 0; i < hand.fingers.Length; i++)
                if (hand.fingers[i].index == fingerIndex)
                {
                    hand.fingers[i].targetCurl = Mathf.Clamp01(curl01);
                    found = true;
                }
            return found;
        }

        public AurexCharacterHandPose GetHandPose(int handIndex)
        {
            return handIndex >= 0 && handIndex < hands.Count
                ? hands[handIndex].pose : AurexCharacterHandPose.Relaxed;
        }

        public void ResetAllHands()
        {
            for (int i = 0; i < hands.Count; i++)
                SetHandPose(i, AurexCharacterHandPose.Relaxed);
        }

        private void LateUpdate()
        {
            float blend = 1f - Mathf.Exp(-Mathf.Max(0.01f, poseBlendSpeed) * Mathf.Clamp(Time.deltaTime, 0f, 0.05f));
            for (int h = 0; h < hands.Count; h++)
            {
                Hand hand = hands[h];
                for (int i = 0; i < hand.fingers.Length; i++)
                {
                    Finger finger = hand.fingers[i];
                    finger.currentCurl = Mathf.Lerp(finger.currentCurl, finger.targetCurl, blend);
                    if (finger.root != null)
                        finger.root.localRotation = finger.rootRest * Quaternion.Euler(-48f * finger.currentCurl, 0f, 0f);
                    if (finger.middle != null)
                        finger.middle.localRotation = finger.middleRest * Quaternion.Euler(-42f * finger.currentCurl, 0f, 0f);
                }

                hand.currentThumbCurl = Mathf.Lerp(hand.currentThumbCurl, hand.targetThumbCurl, blend);
                hand.currentThumbSpread = Mathf.Lerp(hand.currentThumbSpread, hand.targetThumbSpread, blend);
                if (hand.thumb != null)
                {
                    hand.thumb.localRotation = hand.thumbRest
                        * Quaternion.Euler(-20f * hand.currentThumbCurl, 0f, hand.currentThumbSpread);
                }
            }
        }

        private static void ApplyPoseTargets(Hand hand, AurexCharacterHandPose pose)
        {
            float[] curl = { 0.15f, 0.17f, 0.15f, 0.12f };
            float thumbCurl = 0.18f;
            float thumbSpread = 8f;

            switch (pose)
            {
                case AurexCharacterHandPose.Open:
                    curl = new[] { 0f, 0f, 0f, 0f }; thumbCurl = 0f; thumbSpread = 22f; break;
                case AurexCharacterHandPose.Fist:
                    curl = new[] { 0.96f, 0.94f, 0.92f, 0.90f }; thumbCurl = 0.86f; thumbSpread = -8f; break;
                case AurexCharacterHandPose.Grip:
                    curl = new[] { 0.80f, 0.84f, 0.82f, 0.76f }; thumbCurl = 0.82f; thumbSpread = -14f; break;
                case AurexCharacterHandPose.Point:
                    curl = new[] { 0.86f, 0.82f, 0.75f, 0.08f }; thumbCurl = 0.70f; thumbSpread = -5f; break;
                case AurexCharacterHandPose.Pinch:
                    curl = new[] { 0.06f, 0.08f, 0.12f, 0.05f }; thumbCurl = 0.90f; thumbSpread = -26f; break;
                case AurexCharacterHandPose.Phone:
                    curl = new[] { 0.54f, 0.58f, 0.62f, 0.48f }; thumbCurl = 0.30f; thumbSpread = -18f; break;
                case AurexCharacterHandPose.Support:
                    curl = new[] { 0.62f, 0.66f, 0.60f, 0.55f }; thumbCurl = 0.66f; thumbSpread = -10f; break;
            }

            for (int i = 0; i < hand.fingers.Length; i++)
            {
                int index = Mathf.Clamp(hand.fingers[i].index, 0, 3);
                hand.fingers[i].targetCurl = curl[index];
            }
            hand.targetThumbCurl = thumbCurl;
            hand.targetThumbSpread = thumbSpread;
        }

        private static Transform FindNamed(Transform[] all, string targetName)
        {
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].name == targetName) return all[i];
            return null;
        }

        private static bool TryGetHandIndex(string objectName, string prefix, out int handIndex, out int fingerIndex)
        {
            handIndex = -1;
            fingerIndex = -1;
            if (!objectName.StartsWith(prefix, StringComparison.Ordinal)) return false;
            string suffix = objectName.Substring(prefix.Length);
            string[] parts = suffix.Split('_');
            if (parts.Length < 1 || !int.TryParse(parts[0], out handIndex)) return false;
            if (parts.Length > 1) int.TryParse(parts[1], out fingerIndex);
            return true;
        }

        private void OnDisable()
        {
            for (int h = 0; h < hands.Count; h++)
            {
                Hand hand = hands[h];
                for (int i = 0; i < hand.fingers.Length; i++)
                {
                    if (hand.fingers[i].root != null) hand.fingers[i].root.localRotation = hand.fingers[i].rootRest;
                    if (hand.fingers[i].middle != null) hand.fingers[i].middle.localRotation = hand.fingers[i].middleRest;
                }
                if (hand.thumb != null) hand.thumb.localRotation = hand.thumbRest;
            }
        }
    }
}
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace AUREX.Engine
{
    /// <summary>
    /// Adds a coherent, mobile-budget character detail layer to the replaceable prototype rig:
    /// eyes, eyelids, brows, nose/lips, hand anatomy, garment construction and boot detailing.
    /// All geometry is generated once, combined only by shared materials, and follows the existing rig.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AurexCharacterDetailBuilder : MonoBehaviour
    {
        private readonly List<GameObject> generated = new List<GameObject>();
        private readonly List<Mesh> combinedMeshes = new List<Mesh>();
        private readonly List<Transform> fingerRoots = new List<Transform>();
        private readonly List<Transform> fingerMiddles = new List<Transform>();
        private readonly List<Transform> thumbRoots = new List<Transform>();
        private readonly List<Quaternion> fingerRootOpen = new List<Quaternion>();
        private readonly List<Quaternion> fingerMiddleOpen = new List<Quaternion>();
        private readonly List<Quaternion> thumbOpen = new List<Quaternion>();
        private float targetGrip;
        private float targetAim;
        private Material skinMaterial;
        private Material eyeMaterial;
        private Material irisMaterial;
        private Material pupilMaterial;
        private Material glintMaterial;
        private Material lipMaterial;
        private Material hairMaterial;
        private Material fabricMaterial;
        private Material seamMaterial;
        private Material metalMaterial;
        private Material darkMaterial;
        private Transform head;
        private Transform upperBody;
        private Transform[] lowerArms;
        private Transform leftEyelid;
        private Transform rightEyelid;
        private Transform leftPupil;
        private Transform rightPupil;
        private Transform leftIris;
        private Transform rightIris;
        private AurexCharacterAppearanceProfile appliedProfile;
        private AurexPlayerMotor motor;
        private AurexWeatherSystem weather;
        private float surfaceResponseTimer;
        private Color baseSkinColour;
        private Color baseFabricColour;

        public Transform LeftEyelid => leftEyelid;
        public Transform RightEyelid => rightEyelid;
        public Transform LeftPupil => leftPupil;
        public Transform RightPupil => rightPupil;
        public Transform LeftIris => leftIris;
        public Transform RightIris => rightIris;

        public void Initialize(Transform headPivot, Transform upperBodyRoot, Transform[] forearms,
            AurexPlayerMotor player = null, AurexWeatherSystem weatherSystem = null)
        {
            head = headPivot;
            motor = player;
            weather = weatherSystem;
            upperBody = upperBodyRoot;
            lowerArms = forearms ?? new Transform[0];
            CreateMaterials();
            BuildFace();
            BuildGarmentDetails();
            BuildHands();
            BuildBootDetails();
            CombineStaticDetails();

            // Batch 32R / 33: install the optional interaction, identity and animation layers.
            AurexCharacterPresenceDriver presence = GetComponent<AurexCharacterPresenceDriver>();
            if (presence == null) presence = gameObject.AddComponent<AurexCharacterPresenceDriver>();
            presence.Initialize(head, upperBody, lowerArms);

            AurexCharacterReachDriver reach = GetComponent<AurexCharacterReachDriver>();
            if (reach == null) reach = gameObject.AddComponent<AurexCharacterReachDriver>();
            reach.Initialize(lowerArms, presence);

            AurexCharacterInteractionBridge interactionBridge = GetComponent<AurexCharacterInteractionBridge>();
            if (interactionBridge == null) interactionBridge = gameObject.AddComponent<AurexCharacterInteractionBridge>();
            interactionBridge.Initialize(presence, reach);

            AurexCharacterFacialExpressionDriver facial = GetComponent<AurexCharacterFacialExpressionDriver>();
            if (facial == null) facial = gameObject.AddComponent<AurexCharacterFacialExpressionDriver>();
            facial.Initialize(head, GetComponentsInChildren<SkinnedMeshRenderer>(true));

            AurexCharacterHairMotionDriver hair = GetComponent<AurexCharacterHairMotionDriver>();
            if (hair == null) hair = gameObject.AddComponent<AurexCharacterHairMotionDriver>();
            hair.Initialize(GetComponentsInChildren<Transform>(true), motor, weather);

            AurexCharacterAnimationSignalBridge animationSignals = GetComponent<AurexCharacterAnimationSignalBridge>();
            if (animationSignals == null) animationSignals = gameObject.AddComponent<AurexCharacterAnimationSignalBridge>();
            Animator characterAnimator = GetComponentInChildren<Animator>(true);
            animationSignals.Initialize(characterAnimator);

            AurexCharacterCustomizationDriver customization = GetComponent<AurexCharacterCustomizationDriver>();
            if (customization == null) customization = gameObject.AddComponent<AurexCharacterCustomizationDriver>();
            customization.Initialize(head, upperBody, lowerArms, GetComponentsInChildren<Renderer>(true));

            // Batch 34: optional carried equipment sockets and Humanoid foot contact.
            AurexCharacterEquipmentSocketDriver equipment = GetComponent<AurexCharacterEquipmentSocketDriver>();
            if (equipment == null) equipment = gameObject.AddComponent<AurexCharacterEquipmentSocketDriver>();
            equipment.Initialize(transform);

            if (characterAnimator != null)
            {
                AurexCharacterFootContactDriver footContact = characterAnimator.GetComponent<AurexCharacterFootContactDriver>();
                if (footContact == null) footContact = characterAnimator.gameObject.AddComponent<AurexCharacterFootContactDriver>();
                footContact.Initialize(characterAnimator);
            }

            // Batch 35: persistent item loadout and optional two-hand support grip.
            AurexCharacterLoadoutDriver loadout = GetComponent<AurexCharacterLoadoutDriver>();
            if (loadout == null) loadout = gameObject.AddComponent<AurexCharacterLoadoutDriver>();
            loadout.Initialize(equipment, reach);

            // Batch 36: natural finger posing, loose clothing response and condition-driven face.
            AurexCharacterHandPoseDriver handPose = GetComponent<AurexCharacterHandPoseDriver>();
            if (handPose == null) handPose = gameObject.AddComponent<AurexCharacterHandPoseDriver>();
            handPose.Initialize(transform);
            loadout.SetHandPoseDriver(handPose);

            AurexCharacterClothMotionDriver clothMotion = GetComponent<AurexCharacterClothMotionDriver>();
            if (clothMotion == null) clothMotion = gameObject.AddComponent<AurexCharacterClothMotionDriver>();
            clothMotion.Initialize(GetComponentsInChildren<Transform>(true));

            AurexCharacterSurfaceResponseDriver surfaceResponse = GetComponent<AurexCharacterSurfaceResponseDriver>();
            if (surfaceResponse == null) surfaceResponse = gameObject.AddComponent<AurexCharacterSurfaceResponseDriver>();
            surfaceResponse.Initialize(GetComponentsInChildren<Renderer>(true));

            AurexCharacterConditionResponseDriver conditionResponse = GetComponent<AurexCharacterConditionResponseDriver>();
            if (conditionResponse == null) conditionResponse = gameObject.AddComponent<AurexCharacterConditionResponseDriver>();
            conditionResponse.Initialize(presence, facial, surfaceResponse, hair, clothMotion, handPose);

            // Batch 37: material-aware steps and landing feedback.
            AurexCharacterFootstepDriver footsteps = GetComponent<AurexCharacterFootstepDriver>();
            if (footsteps == null) footsteps = gameObject.AddComponent<AurexCharacterFootstepDriver>();
            footsteps.Initialize(characterAnimator, surfaceResponse, motor);

            AurexCharacterImpactResponseDriver impactResponse = GetComponent<AurexCharacterImpactResponseDriver>();
            if (impactResponse == null) impactResponse = gameObject.AddComponent<AurexCharacterImpactResponseDriver>();
            impactResponse.Initialize(conditionResponse);

            // Batch 38: coordinated eye focus and speech visemes.
            AurexCharacterEyeFocusDriver eyeFocus = GetComponent<AurexCharacterEyeFocusDriver>();
            if (eyeFocus == null) eyeFocus = gameObject.AddComponent<AurexCharacterEyeFocusDriver>();
            eyeFocus.Initialize(head, presence);

            AurexCharacterSpeechVisemeDriver speechVisemes = GetComponent<AurexCharacterSpeechVisemeDriver>();
            if (speechVisemes == null) speechVisemes = gameObject.AddComponent<AurexCharacterSpeechVisemeDriver>();
            speechVisemes.Initialize(head, GetComponentsInChildren<SkinnedMeshRenderer>(true));

            // Batch 39: physical balance and unified gameplay-to-presentation routing.
            AurexCharacterBalanceDriver balance = GetComponent<AurexCharacterBalanceDriver>();
            if (balance == null) balance = gameObject.AddComponent<AurexCharacterBalanceDriver>();
            balance.Initialize(upperBody, transform);
            impactResponse.SetBalanceDriver(balance);
            loadout.SetBalanceDriver(balance);

            AurexCharacterMotionStateRouter motionRouter = GetComponent<AurexCharacterMotionStateRouter>();
            if (motionRouter == null) motionRouter = gameObject.AddComponent<AurexCharacterMotionStateRouter>();

            AurexCharacterInjuryMobilityDriver injuryMobility = GetComponent<AurexCharacterInjuryMobilityDriver>();
            if (injuryMobility == null) injuryMobility = gameObject.AddComponent<AurexCharacterInjuryMobilityDriver>();
            injuryMobility.Initialize(characterAnimator, balance);

            AurexCharacterDamageResponseDriver damageResponse = GetComponent<AurexCharacterDamageResponseDriver>();
            if (damageResponse == null) damageResponse = gameObject.AddComponent<AurexCharacterDamageResponseDriver>();
            damageResponse.Initialize(characterAnimator, injuryMobility, balance, conditionResponse);

            AurexCharacterInjuryLocomotionDriver injuryLocomotion = GetComponent<AurexCharacterInjuryLocomotionDriver>();
            if (injuryLocomotion == null) injuryLocomotion = gameObject.AddComponent<AurexCharacterInjuryLocomotionDriver>();
            injuryLocomotion.Initialize(injuryMobility, transform, upperBody, lowerArms);

            AurexCharacterLocomotionPolishDriver locomotionPolish = GetComponent<AurexCharacterLocomotionPolishDriver>();
            if (locomotionPolish == null) locomotionPolish = gameObject.AddComponent<AurexCharacterLocomotionPolishDriver>();
            locomotionPolish.Initialize(characterAnimator, transform, upperBody);

            AurexCharacterAimPostureDriver aimPosture = GetComponent<AurexCharacterAimPostureDriver>();
            if (aimPosture == null) aimPosture = gameObject.AddComponent<AurexCharacterAimPostureDriver>();
            aimPosture.Initialize(characterAnimator, transform, upperBody);

            motionRouter.Initialize(characterAnimator, GetComponent<CharacterController>(), motor,
                animationSignals, footsteps, balance, presence, handPose, conditionResponse,
                impactResponse, eyeFocus, speechVisemes, injuryMobility, damageResponse,
                injuryLocomotion, locomotionPolish, aimPosture);

            // Batch 43: loadout-aware weapon handling, support grip, ready/reload states and recoil.
            AurexCharacterWeaponHandlingDriver weaponHandling = GetComponent<AurexCharacterWeaponHandlingDriver>();
            if (weaponHandling == null) weaponHandling = gameObject.AddComponent<AurexCharacterWeaponHandlingDriver>();
            weaponHandling.Initialize(motionRouter, handPose, loadout, aimPosture);

            // Batch 44: contextual world interactions with reach, hands, gaze and progress events.
            AurexCharacterContextInteractionDriver contextInteractions = GetComponent<AurexCharacterContextInteractionDriver>();
            if (contextInteractions == null) contextInteractions = gameObject.AddComponent<AurexCharacterContextInteractionDriver>();
            contextInteractions.Initialize(motionRouter, interactionBridge, handPose);

            // Batch 45: scan nearby world interactables and route prompts into contextual profiles.
            AurexCharacterInteractionSensorDriver interactionSensor = GetComponent<AurexCharacterInteractionSensorDriver>();
            if (interactionSensor == null) interactionSensor = gameObject.AddComponent<AurexCharacterInteractionSensorDriver>();
            AurexCharacterInteractionActionBridge actionBridge = GetComponent<AurexCharacterInteractionActionBridge>();
            if (actionBridge == null) actionBridge = gameObject.AddComponent<AurexCharacterInteractionActionBridge>();
            actionBridge.Initialize(contextInteractions, motionRouter);

            // Batch 48: profile-specific reaction to successful, blocked or cancelled interactions.
            AurexCharacterInteractionOutcomeDriver outcomeDriver = GetComponent<AurexCharacterInteractionOutcomeDriver>();
            if (outcomeDriver == null) outcomeDriver = gameObject.AddComponent<AurexCharacterInteractionOutcomeDriver>();
            outcomeDriver.Initialize(actionBridge, motionRouter, conditionResponse);

            // Batch 49: nearby social awareness, greetings and conversation focus.
            AurexCharacterSocialAwarenessDriver socialAwareness = GetComponent<AurexCharacterSocialAwarenessDriver>();
            if (socialAwareness == null) socialAwareness = gameObject.AddComponent<AurexCharacterSocialAwarenessDriver>();
            socialAwareness.Initialize(motionRouter, conditionResponse, transform, Camera.main);
            interactionSensor.Initialize(contextInteractions, motionRouter, transform, Camera.main, actionBridge);
        }

        public void SetWeaponGrip(bool equipped, bool aiming)
        {
            targetGrip = equipped ? 1f : 0f;
            targetAim = equipped && aiming ? 1f : 0f;
        }

        private void Update()
        {
            surfaceResponseTimer -= Time.deltaTime;
            if (surfaceResponseTimer > 0f || appliedProfile == null) return;
            surfaceResponseTimer = 0.18f;
            float wetness = weather != null ? weather.Wetness01 : 0f;
            if (motor != null && motor.IsSwimming) wetness = Mathf.Max(wetness, 0.92f);
            float wetBlend = Mathf.Clamp01(wetness * 0.48f);
            skinMaterial.color = Color.Lerp(baseSkinColour, baseSkinColour * 0.82f, wetBlend);
            fabricMaterial.color = Color.Lerp(baseFabricColour, baseFabricColour * 0.72f, wetBlend);
            SetSmoothness(skinMaterial, Mathf.Lerp(0.18f, 0.56f, wetness));
            SetSmoothness(fabricMaterial, Mathf.Lerp(0.20f, 0.68f, wetness));
        }

        private void LateUpdate()
        {
            float blend = 1f - Mathf.Exp(-16f * Mathf.Clamp(Time.deltaTime, 0f, 0.05f));
            for (int i = 0; i < fingerRoots.Count; i++)
            {
                float curl = targetGrip * (0.68f + targetAim * 0.18f);
                if (fingerRoots[i] != null)
                    fingerRoots[i].localRotation = Quaternion.Slerp(fingerRoots[i].localRotation,
                        fingerRootOpen[i] * Quaternion.Euler(-curl * 48f, 0f, 0f), blend);
                if (fingerMiddles[i] != null)
                    fingerMiddles[i].localRotation = Quaternion.Slerp(fingerMiddles[i].localRotation,
                        fingerMiddleOpen[i] * Quaternion.Euler(-curl * 42f, 0f, 0f), blend);
            }
            for (int i = 0; i < thumbRoots.Count; i++)
                if (thumbRoots[i] != null)
                    thumbRoots[i].localRotation = Quaternion.Slerp(thumbRoots[i].localRotation,
                        thumbOpen[i] * Quaternion.Euler(-targetGrip * 18f, 0f, (i % 2 == 0 ? 1f : -1f) * targetGrip * 24f), blend);
        }

        public void ApplyProfile(AurexCharacterAppearanceProfile profile)
        {
            if (profile == null) return;
            appliedProfile = profile;
            baseSkinColour = profile.skinColor;
            baseFabricColour = profile.outfitColor;
            skinMaterial.color = profile.skinColor;
            irisMaterial.color = profile.eyeColor;
            hairMaterial.color = profile.hairColor;
            fabricMaterial.color = profile.outfitColor;
            seamMaterial.color = Color.Lerp(profile.outfitColor, Color.white, 0.32f);
            if (leftPupil != null) leftPupil.localScale = Vector3.one * profile.eyeSize * 0.012f;
            if (rightPupil != null) rightPupil.localScale = Vector3.one * profile.eyeSize * 0.012f;
            Transform nose = head != null ? head.Find("Rig_Nose_Bridge_Detail") : null;
            if (nose != null) nose.localScale = new Vector3(0.021f, 0.033f, 0.020f) * profile.noseSize;
            Transform irisLeft = head != null ? head.Find("Rig_Iris_L") : null;
            Transform irisRight = head != null ? head.Find("Rig_Iris_R") : null;
            if (irisLeft != null) irisLeft.localScale = new Vector3(0.019f, 0.021f, 0.007f) * profile.eyeSize;
            if (irisRight != null) irisRight.localScale = new Vector3(0.019f, 0.021f, 0.007f) * profile.eyeSize;
            Transform cheekLeft = head != null ? head.Find("Rig_Cheek_L") : null;
            Transform cheekRight = head != null ? head.Find("Rig_Cheek_R") : null;
            if (cheekLeft != null) cheekLeft.localScale = new Vector3(0.025f * profile.jawWidth, 0.045f, 0.025f);
            if (cheekRight != null) cheekRight.localScale = new Vector3(0.025f * profile.jawWidth, 0.045f, 0.025f);
        }

        private void BuildFace()
        {
            if (head == null) return;
            // A three-layer iris gives the simple base eye a readable focal point without texture dependencies.
            leftPupil = Create(PrimitiveType.Sphere, "Rig_Pupil_L", head, new Vector3(-0.072f, 0.01f, 0.266f), new Vector3(0.010f, 0.012f, 0.006f), pupilMaterial).transform;
            rightPupil = Create(PrimitiveType.Sphere, "Rig_Pupil_R", head, new Vector3(0.072f, 0.01f, 0.266f), new Vector3(0.010f, 0.012f, 0.006f), pupilMaterial).transform;
            leftIris = Create(PrimitiveType.Sphere, "Rig_Iris_L", head, new Vector3(-0.072f, 0.01f, 0.262f), new Vector3(0.019f, 0.021f, 0.007f), irisMaterial).transform;
            rightIris = Create(PrimitiveType.Sphere, "Rig_Iris_R", head, new Vector3(0.072f, 0.01f, 0.262f), new Vector3(0.019f, 0.021f, 0.007f), irisMaterial).transform;
            Create(PrimitiveType.Sphere, "Rig_EyeCatchlight_L", head, new Vector3(-0.078f, 0.018f, 0.272f), new Vector3(0.005f, 0.006f, 0.003f), glintMaterial);
            Create(PrimitiveType.Sphere, "Rig_EyeCatchlight_R", head, new Vector3(0.066f, 0.018f, 0.272f), new Vector3(0.005f, 0.006f, 0.003f), glintMaterial);
            leftEyelid = Create(PrimitiveType.Sphere, "Rig_Eyelid_L", head, new Vector3(-0.072f, 0.01f, 0.267f), new Vector3(0.057f, 0.001f, 0.010f), skinMaterial).transform;
            rightEyelid = Create(PrimitiveType.Sphere, "Rig_Eyelid_R", head, new Vector3(0.072f, 0.01f, 0.267f), new Vector3(0.057f, 0.001f, 0.010f), skinMaterial).transform;

            // Nose bridge, alae and nostrils layer over the original nose volume.
            Create(PrimitiveType.Capsule, "Rig_Nose_Bridge_Detail", head, new Vector3(0f, -0.008f, 0.267f), new Vector3(0.021f, 0.033f, 0.020f), skinMaterial, new Vector3(0f, 0f, 0f));
            Create(PrimitiveType.Sphere, "Rig_Nose_Ala_L", head, new Vector3(-0.021f, -0.046f, 0.281f), new Vector3(0.016f, 0.012f, 0.013f), skinMaterial);
            Create(PrimitiveType.Sphere, "Rig_Nose_Ala_R", head, new Vector3(0.021f, -0.046f, 0.281f), new Vector3(0.016f, 0.012f, 0.013f), skinMaterial);
            Create(PrimitiveType.Sphere, "Rig_Nostril_L", head, new Vector3(-0.020f, -0.052f, 0.292f), new Vector3(0.006f, 0.004f, 0.003f), darkMaterial);
            Create(PrimitiveType.Sphere, "Rig_Nostril_R", head, new Vector3(0.020f, -0.052f, 0.292f), new Vector3(0.006f, 0.004f, 0.003f), darkMaterial);
            Create(PrimitiveType.Capsule, "Rig_Upper_Lip", head, new Vector3(0f, -0.091f, 0.264f), new Vector3(0.037f, 0.006f, 0.008f), lipMaterial, new Vector3(0f, 0f, 90f));
            Create(PrimitiveType.Capsule, "Rig_Lower_Lip", head, new Vector3(0f, -0.105f, 0.262f), new Vector3(0.033f, 0.005f, 0.007f), lipMaterial, new Vector3(0f, 0f, 90f));
            Create(PrimitiveType.Capsule, "Rig_Cheek_L", head, new Vector3(-0.135f, -0.045f, 0.13f), new Vector3(0.025f, 0.045f, 0.025f), skinMaterial, new Vector3(0f, 0f, -18f));
            Create(PrimitiveType.Capsule, "Rig_Cheek_R", head, new Vector3(0.135f, -0.045f, 0.13f), new Vector3(0.025f, 0.045f, 0.025f), skinMaterial, new Vector3(0f, 0f, 18f));
            Create(PrimitiveType.Sphere, "Rig_Chin_Form", head, new Vector3(0f, -0.151f, 0.125f), new Vector3(0.070f, 0.039f, 0.047f), skinMaterial);
            Create(PrimitiveType.Capsule, "Rig_Jaw_Contour_L", head, new Vector3(-0.092f, -0.125f, 0.104f), new Vector3(0.018f, 0.052f, 0.019f), skinMaterial, new Vector3(0f, 0f, -24f));
            Create(PrimitiveType.Capsule, "Rig_Jaw_Contour_R", head, new Vector3(0.092f, -0.125f, 0.104f), new Vector3(0.018f, 0.052f, 0.019f), skinMaterial, new Vector3(0f, 0f, 24f));
            Create(PrimitiveType.Capsule, "Rig_Ear_Fold_L", head, new Vector3(-0.252f, -0.012f, 0.052f), new Vector3(0.010f, 0.035f, 0.012f), lipMaterial, new Vector3(0f, 0f, -12f));
            Create(PrimitiveType.Capsule, "Rig_Ear_Fold_R", head, new Vector3(0.252f, -0.012f, 0.052f), new Vector3(0.010f, 0.035f, 0.012f), lipMaterial, new Vector3(0f, 0f, 12f));
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                for (int strand = 0; strand < 5; strand++)
                {
                    float x = sign * (0.044f + strand * 0.012f);
                    Create(PrimitiveType.Cube, "Rig_BrowFiber_" + side + "_" + strand, head,
                        new Vector3(x, 0.066f + Mathf.Sin(strand * 0.55f) * 0.004f, 0.249f),
                        new Vector3(0.018f, 0.0035f, 0.004f), hairMaterial,
                        new Vector3(0f, 0f, sign * (8f + strand * 2f)));
                }
            }
        }

        private void BuildGarmentDetails()
        {
            if (upperBody == null) return;
            // Layered collar and placket add silhouette breaks to the harbour field jacket.
            Create(PrimitiveType.Cube, "Rig_Collar_L", upperBody, new Vector3(-0.075f, 1.365f, 0.158f), new Vector3(0.12f, 0.045f, 0.035f), seamMaterial, new Vector3(0f, 0f, -24f));
            Create(PrimitiveType.Cube, "Rig_Collar_R", upperBody, new Vector3(0.075f, 1.365f, 0.158f), new Vector3(0.12f, 0.045f, 0.035f), seamMaterial, new Vector3(0f, 0f, 24f));
            Create(PrimitiveType.Cube, "Rig_Shirt_Placket", upperBody, new Vector3(0f, 1.17f, 0.205f), new Vector3(0.028f, 0.30f, 0.012f), seamMaterial);
            for (int i = 0; i < 4; i++)
                Create(PrimitiveType.Sphere, "Rig_Shirt_Button_" + i, upperBody, new Vector3(0f, 1.285f - i * 0.075f, 0.216f), new Vector3(0.009f, 0.009f, 0.004f), metalMaterial);
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                Create(PrimitiveType.Cube, "Rig_Chest_Pocket_" + side, upperBody, new Vector3(sign * 0.16f, 1.20f, 0.183f), new Vector3(0.105f, 0.105f, 0.018f), fabricMaterial);
                Create(PrimitiveType.Cube, "Rig_Chest_Pocket_Flap_" + side, upperBody, new Vector3(sign * 0.16f, 1.255f, 0.196f), new Vector3(0.112f, 0.025f, 0.012f), seamMaterial);
                Create(PrimitiveType.Cube, "Rig_Shoulder_Stitch_" + side, upperBody, new Vector3(sign * 0.25f, 1.385f, 0.018f), new Vector3(0.10f, 0.008f, 0.01f), seamMaterial, new Vector3(0f, 0f, sign * 12f));
                Create(PrimitiveType.Cube, "Rig_Belt_Loop_" + side, upperBody, new Vector3(sign * 0.17f, 0.80f, 0.148f), new Vector3(0.025f, 0.075f, 0.025f), darkMaterial);
                Create(PrimitiveType.Cube, "Rig_Pants_Seam_" + side, upperBody, new Vector3(sign * 0.14f, 0.57f, 0.17f), new Vector3(0.006f, 0.30f, 0.008f), seamMaterial);
            }
            Create(PrimitiveType.Cube, "Rig_Belt_Buckle", upperBody, new Vector3(0f, 0.79f, 0.161f), new Vector3(0.075f, 0.050f, 0.018f), metalMaterial);
            Create(PrimitiveType.Cube, "Rig_Belt_Buckle_Inlay", upperBody, new Vector3(0f, 0.79f, 0.173f), new Vector3(0.032f, 0.025f, 0.005f), darkMaterial);
            Create(PrimitiveType.Cube, "Rig_Jacket_Hem_Stitch", upperBody, new Vector3(0f, 0.91f, 0.183f), new Vector3(0.34f, 0.006f, 0.009f), seamMaterial);
            Create(PrimitiveType.Cube, "Rig_Neckline_Inner", upperBody, new Vector3(0f, 1.385f, 0.035f), new Vector3(0.19f, 0.022f, 0.025f), darkMaterial);

            for (int i = 0; i < lowerArms.Length; i++)
            {
                Transform forearm = lowerArms[i];
                if (forearm == null) continue;
                Create(PrimitiveType.Cylinder, "Rig_Sleeve_Cuff_" + i, forearm, new Vector3(0f, -0.265f, 0f), new Vector3(0.126f, 0.022f, 0.126f), seamMaterial);
                if (i == 0)
                {
                    Create(PrimitiveType.Cube, "Rig_Wristwatch_Band", forearm, new Vector3(0f, -0.27f, 0.014f), new Vector3(0.12f, 0.035f, 0.13f), darkMaterial);
                    Create(PrimitiveType.Cube, "Rig_Wristwatch_Face", forearm, new Vector3(0f, -0.27f, 0.083f), new Vector3(0.065f, 0.052f, 0.012f), metalMaterial);
                    Create(PrimitiveType.Cube, "Rig_Wristwatch_Display", forearm, new Vector3(0f, -0.27f, 0.092f), new Vector3(0.046f, 0.034f, 0.004f), darkMaterial);
                }
            }
        }

        private void BuildHands()
        {
            for (int handIndex = 0; handIndex < lowerArms.Length; handIndex++)
            {
                Transform forearm = lowerArms[handIndex];
                if (forearm == null) continue;
                Transform hand = forearm.Find("Rig_Hand_" + handIndex);
                if (hand == null) continue;
                float[] offsets = { -0.067f, -0.023f, 0.021f, 0.061f };
                float[] lengths = { 0.066f, 0.079f, 0.073f, 0.060f };
                for (int finger = 0; finger < offsets.Length; finger++)
                {
                    float x = offsets[finger];
                    float len = lengths[finger];
                    Transform root = new GameObject("Rig_FingerRoot_" + handIndex + "_" + finger).transform;
                    root.SetParent(hand, false);
                    root.localPosition = new Vector3(x, -0.045f, 0.025f);
                    root.localRotation = Quaternion.Euler(0f, 0f, (finger - 1.5f) * 4f);
                    fingerRoots.Add(root);
                    fingerRootOpen.Add(root.localRotation);
                    Create(PrimitiveType.Capsule, "Rig_Finger_Proximal_" + handIndex + "_" + finger, root,
                        new Vector3(0f, -len * 0.22f, 0.008f), new Vector3(0.012f, len * 0.19f, 0.012f), skinMaterial);
                    Transform middle = new GameObject("Rig_FingerMiddle_" + handIndex + "_" + finger).transform;
                    middle.SetParent(root, false);
                    middle.localPosition = new Vector3(0f, -len * 0.47f, 0.012f);
                    fingerMiddles.Add(middle);
                    fingerMiddleOpen.Add(middle.localRotation);
                    Create(PrimitiveType.Capsule, "Rig_Finger_Distal_" + handIndex + "_" + finger, middle,
                        new Vector3(0f, -len * 0.16f, 0.002f), new Vector3(0.010f, len * 0.15f, 0.010f), skinMaterial);
                    Create(PrimitiveType.Cube, "Rig_Fingernail_" + handIndex + "_" + finger, middle,
                        new Vector3(0f, -len * 0.26f, 0.012f), new Vector3(0.009f, 0.010f, 0.0025f), lipMaterial);
                }
                Transform thumb = new GameObject("Rig_ThumbRoot_" + handIndex).transform;
                thumb.SetParent(hand, false);
                thumb.localPosition = new Vector3(handIndex == 0 ? -0.075f : 0.075f, -0.015f, 0.005f);
                thumb.localRotation = Quaternion.Euler(0f, 0f, handIndex == 0 ? -35f : 35f);
                thumbRoots.Add(thumb);
                thumbOpen.Add(thumb.localRotation);
                Create(PrimitiveType.Capsule, "Rig_Thumb_Proximal_" + handIndex, thumb,
                    new Vector3(0f, -0.035f, 0.02f), new Vector3(0.018f, 0.035f, 0.018f), skinMaterial, new Vector3(0f, 0f, 28f));
                Create(PrimitiveType.Capsule, "Rig_Thumb_Distal_" + handIndex, thumb,
                    new Vector3(0f, -0.075f, 0.035f), new Vector3(0.015f, 0.026f, 0.015f), skinMaterial, new Vector3(0f, 0f, 20f));
            }
        }

        private void BuildBootDetails()
        {
            Transform[] feet = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < feet.Length; i++)
            {
                Transform foot = feet[i];
                if (foot == null || !foot.name.StartsWith("Rig_Foot_")) continue;
                Create(PrimitiveType.Cube, "Rig_Boot_Tongue_" + i, foot, new Vector3(0f, 0.006f, 0.092f), new Vector3(0.105f, 0.018f, 0.12f), fabricMaterial);
                for (int lace = 0; lace < 3; lace++)
                {
                    float z = 0.045f + lace * 0.032f;
                    Create(PrimitiveType.Cube, "Rig_Boot_Lace_" + i + "_" + lace, foot, new Vector3(0f, 0.018f, z), new Vector3(0.095f, 0.006f, 0.009f), seamMaterial);
                    Create(PrimitiveType.Sphere, "Rig_Boot_Eyelet_L_" + i + "_" + lace, foot, new Vector3(-0.053f, 0.017f, z), new Vector3(0.008f, 0.008f, 0.008f), metalMaterial);
                    Create(PrimitiveType.Sphere, "Rig_Boot_Eyelet_R_" + i + "_" + lace, foot, new Vector3(0.053f, 0.017f, z), new Vector3(0.008f, 0.008f, 0.008f), metalMaterial);
                }
            }
        }

        private void CombineStaticDetails()
        {
            // Preserve independently animated pupils and eyelids; merge the remaining detail meshes by rig parent/material.
            Dictionary<Transform, Dictionary<Material, List<MeshFilter>>> groups = new Dictionary<Transform, Dictionary<Material, List<MeshFilter>>>();
            List<GameObject> mergedSources = new List<GameObject>();
            for (int i = 0; i < generated.Count; i++)
            {
                GameObject item = generated[i];
                if (item == null || item.transform == leftPupil || item.transform == rightPupil
                    || item.transform == leftIris || item.transform == rightIris
                    || item.transform == leftEyelid || item.transform == rightEyelid
                    || item.name.Contains("EyeCatchlight")) continue;
                MeshFilter filter = item.GetComponent<MeshFilter>();
                MeshRenderer renderer = item.GetComponent<MeshRenderer>();
                Transform parent = item.transform.parent;
                if (filter == null || filter.sharedMesh == null || renderer == null || renderer.sharedMaterial == null || parent == null) continue;
                Dictionary<Material, List<MeshFilter>> byMaterial;
                if (!groups.TryGetValue(parent, out byMaterial))
                {
                    byMaterial = new Dictionary<Material, List<MeshFilter>>();
                    groups.Add(parent, byMaterial);
                }
                List<MeshFilter> filters;
                if (!byMaterial.TryGetValue(renderer.sharedMaterial, out filters))
                {
                    filters = new List<MeshFilter>();
                    byMaterial.Add(renderer.sharedMaterial, filters);
                }
                filters.Add(filter);
                mergedSources.Add(item);
            }

            foreach (KeyValuePair<Transform, Dictionary<Material, List<MeshFilter>>> parentGroup in groups)
            foreach (KeyValuePair<Material, List<MeshFilter>> materialGroup in parentGroup.Value)
            {
                Transform parent = parentGroup.Key;
                List<MeshFilter> filters = materialGroup.Value;
                CombineInstance[] instances = new CombineInstance[filters.Count];
                for (int i = 0; i < filters.Count; i++)
                {
                    instances[i] = new CombineInstance
                    {
                        mesh = filters[i].sharedMesh,
                        transform = parent.worldToLocalMatrix * filters[i].transform.localToWorldMatrix
                    };
                }
                Mesh mesh = new Mesh { name = "LTA_Combined_Character_Detail_" + materialGroup.Key.name };
                if (instances.Length > 900) mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(instances, true, true, false);
                mesh.RecalculateBounds();
                combinedMeshes.Add(mesh);
                GameObject combined = new GameObject("LTA_Combined_Detail_" + materialGroup.Key.name);
                combined.transform.SetParent(parent, false);
                combined.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer combinedRenderer = combined.AddComponent<MeshRenderer>();
                combinedRenderer.sharedMaterial = materialGroup.Key;
                combinedRenderer.shadowCastingMode = ShadowCastingMode.On;
                combinedRenderer.receiveShadows = true;
            }
            for (int i = 0; i < mergedSources.Count; i++)
            {
                generated.Remove(mergedSources[i]);
                Destroy(mergedSources[i]);
            }
        }

        private static void SetSmoothness(Material material, float value)
        {
            if (material == null) return;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", value);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", value);
        }

        private GameObject Create(PrimitiveType type, string objectName, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material, Vector3? localEuler = null)
        {
            GameObject item = GameObject.CreatePrimitive(type);
            item.name = objectName;
            Collider collider = item.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = localPosition;
            item.transform.localScale = localScale;
            if (localEuler.HasValue) item.transform.localEulerAngles = localEuler.Value;
            Renderer renderer = item.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            generated.Add(item);
            return item;
        }

        private void CreateMaterials()
        {
            skinMaterial = MakeMaterial("LTA_Detail_Skin", new Color(0.61f, 0.43f, 0.32f), 0f, 0.22f);
            eyeMaterial = MakeMaterial("LTA_Detail_EyeWhite", new Color(0.90f, 0.88f, 0.82f), 0f, 0.32f);
            irisMaterial = MakeMaterial("LTA_Detail_Iris", new Color(0.20f, 0.12f, 0.075f), 0f, 0.5f);
            pupilMaterial = MakeMaterial("LTA_Detail_Pupil", new Color(0.012f, 0.010f, 0.009f), 0f, 0.72f);
            glintMaterial = MakeMaterial("LTA_Detail_EyeGlint", Color.white, 0f, 0.8f);
            lipMaterial = MakeMaterial("LTA_Detail_LipAndCrease", new Color(0.31f, 0.16f, 0.13f), 0f, 0.2f);
            hairMaterial = MakeMaterial("LTA_Detail_BrowHair", new Color(0.08f, 0.05f, 0.035f), 0f, 0.44f);
            fabricMaterial = MakeMaterial("LTA_Detail_Fabric", new Color(0.25f, 0.34f, 0.38f), 0f, 0.28f);
            seamMaterial = MakeMaterial("LTA_Detail_Stitching", new Color(0.52f, 0.50f, 0.40f), 0f, 0.3f);
            metalMaterial = MakeMaterial("LTA_Detail_Metal", new Color(0.39f, 0.42f, 0.42f), 0.62f, 0.7f);
            darkMaterial = MakeMaterial("LTA_Detail_Dark", new Color(0.045f, 0.055f, 0.06f), 0f, 0.25f);
        }

        private static Material MakeMaterial(string materialName, Color colour, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            Material material = new Material(shader) { name = materialName, color = colour, enableInstancing = true };
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            return material;
        }

        private void OnDestroy()
        {
            Material[] materials = { skinMaterial, eyeMaterial, irisMaterial, pupilMaterial, glintMaterial,
                lipMaterial, hairMaterial, fabricMaterial, seamMaterial, metalMaterial, darkMaterial };
            for (int i = 0; i < combinedMeshes.Count; i++) if (combinedMeshes[i] != null) Destroy(combinedMeshes[i]);
            for (int i = 0; i < materials.Length; i++) if (materials[i] != null) Destroy(materials[i]);
        }
    }
}

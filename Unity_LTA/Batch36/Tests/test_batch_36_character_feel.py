from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_hand_pose_driver_supports_all_named_poses():
    source = read("AurexCharacterHandPoseDriver.cs")
    for token in ["Relaxed", "Open", "Fist", "Grip", "Point", "Pinch", "Phone", "Support",
                  "SetHandPose", "SetFingerCurl", "ResetAllHands"]:
        assert token in source


def test_hand_pose_driver_discovers_generated_fingers_and_thumb():
    source = read("AurexCharacterHandPoseDriver.cs")
    for token in ["Rig_FingerRoot_", "Rig_FingerMiddle_", "Rig_ThumbRoot_", "rootRest", "middleRest"]:
        assert token in source


def test_cloth_motion_uses_bounded_springs_and_environment():
    source = read("AurexCharacterClothMotionDriver.cs")
    for token in ["SetEnvironment", "springStrength", "springDamping", "maximumAngle",
                  "movementSwing", "windSwing", "wetDamping", "isSwimming", "OnDisable"]:
        assert token in source


def test_surface_response_uses_property_blocks_and_restores_previous_values():
    source = read("AurexCharacterSurfaceResponseDriver.cs")
    for token in ["MaterialPropertyBlock", "originalBlock", "GetPropertyBlock", "SetPropertyBlock",
                  "_Wetness", "_Dirt", "_Snow", "SetSurfaceState"]:
        assert token in source
    assert "renderer.material" not in source


def test_surface_response_has_environmental_controls():
    source = read("AurexCharacterSurfaceResponseDriver.cs")
    for token in ["SetRainExposure", "SetSnowExposure", "AddDirt", "ClearDirt", "Dry"]:
        assert token in source


def test_condition_director_maps_survival_to_expression_and_posture():
    source = read("AurexCharacterConditionResponseDriver.cs")
    for token in ["SetCondition", "tiredStaminaThreshold", "criticalHealthThreshold",
                  "angryStressThreshold", "focusedStressThreshold", "SetTension01",
                  "AurexCharacterExpression.Tired", "AurexCharacterExpression.Angry",
                  "AurexCharacterExpression.Sad", "AurexCharacterExpression.Focused"]:
        assert token in source


def test_condition_director_connects_environment_and_hair_grooming():
    source = read("AurexCharacterConditionResponseDriver.cs")
    for token in ["SetEnvironmentalState", "hair.SetEnvironment", "cloth.SetEnvironment",
                  "surface.SetSurfaceState", "TriggerHairGrooming", "hair.TriggerGroomingMotion",
                  "hands.SetHandPose"]:
        assert token in source


def test_hair_driver_exposes_grooming_motion():
    source = read("AurexCharacterHairMotionDriver.cs")
    for token in ["TriggerGroomingMotion", "groomStartedAt", "groomStrength", "groomSide"]:
        assert token in source


def test_loadout_changes_hand_pose_and_restores_saved_pose():
    source = read("AurexCharacterLoadoutDriver.cs")
    for token in ["AurexCharacterHandPose handPose", "SetHandPoseDriver",
                  "handPose.SetHandPose(1", "AurexCharacterHandPose.Support",
                  "Re-apply poses after a saved loadout", "wasTwoHand"]:
        assert token in source


def test_builder_patch_connects_all_batch36_components():
    patch = (ROOT / "Patches" / "Batch31_Builder_CharacterFeel_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterHandPoseDriver", "AurexCharacterClothMotionDriver",
                  "AurexCharacterSurfaceResponseDriver", "AurexCharacterConditionResponseDriver",
                  "conditionResponse.Initialize(presence, facial, surfaceResponse, hair, clothMotion, handPose)"]:
        assert token in patch


def test_all_character_meta_guids_are_unique_for_batch36():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 15
    assert len(set(guids)) == 15

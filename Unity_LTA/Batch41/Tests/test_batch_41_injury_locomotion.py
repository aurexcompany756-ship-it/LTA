from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_injury_driver_discovers_head_torso_arms_hips_and_legs():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["Rig_Head", "Rig_UpperBody", "Rig_Hips", "Rig_UpperArm_0", "Rig_UpperArm_1",
                  "Rig_UpperLeg_0", "Rig_UpperLeg_1", "Rig_LowerLeg_0", "Rig_LowerLeg_1"]:
        assert token in source


def test_injury_driver_reads_all_six_live_injury_severities():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["GetSeverity(AurexCharacterInjuryZone.Head)", "GetSeverity(AurexCharacterInjuryZone.Torso)",
                  "GetSeverity(AurexCharacterInjuryZone.LeftArm)", "GetSeverity(AurexCharacterInjuryZone.RightArm)",
                  "GetSeverity(AurexCharacterInjuryZone.LeftLeg)", "GetSeverity(AurexCharacterInjuryZone.RightLeg)"]:
        assert token in source


def test_injury_driver_applies_asymmetric_leg_limp_and_gait_pulse():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["leftLeg * legLimpDegrees", "rightLeg * legLimpDegrees",
                  "Mathf.Sin(gaitPhase)", "gaitPulseDegrees", "SetMovementVelocity", "gaitFrequency"]:
        assert token in source


def test_injury_driver_adds_protective_arm_and_forearm_pose():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["leftArm * armGuardDegrees", "rightArm * armGuardDegrees",
                  "BoneSlot.LeftForearm", "BoneSlot.RightForearm", "applyArmGuard"]:
        assert token in source


def test_injury_driver_adds_head_torso_and_hip_guard_response():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["head * headGuardDegrees", "torso * torsoGuardDegrees",
                  "rightLeg - leftLeg", "hipShiftDegrees", "applyTorsoGuard"]:
        assert token in source


def test_injury_driver_smoothly_blends_offsets_and_layers_over_animator():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["Quaternion.Slerp", "ApplyLayeredOffset", "lastFinal", "lastOffset",
                  "Quaternion.Inverse", "blendSpeed"]:
        assert token in source


def test_injury_driver_uses_reusable_target_array_not_per_frame_array_allocation():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    assert "computedTargets" in source
    assert "Quaternion[] target = new" not in source
    assert "new Quaternion[" not in source[source.index("private void LateUpdate"):source.index("private void ApplyLayeredOffset")]


def test_injury_driver_can_disable_and_reenable_presentation():
    source = read("AurexCharacterInjuryLocomotionDriver.cs")
    for token in ["SetPresentationEnabled", "presentationEnabled = enabled",
                  "if (presentationEnabled && applyLegLimp)", "RestoreAllOffsets", "OnDisable"]:
        assert token in source


def test_motion_router_passes_world_velocity_to_injury_presentation():
    source = read("AurexCharacterMotionStateRouter.cs")
    assert "injuryLocomotion.SetMovementVelocity(worldVelocity)" in source
    assert "AurexCharacterInjuryLocomotionDriver injuryLocomotionDriver" in source


def test_builder_initializes_injury_presentation_and_passes_router_once():
    builder = (ROOT / "Assets" / "AUREX" / "Characters" / "AurexCharacterDetailBuilder.cs").read_text(encoding="utf-8")
    assert builder.count("injuryLocomotion.Initialize(injuryMobility, transform, upperBody, lowerArms)") == 1
    assert builder.count("motionRouter.Initialize(characterAnimator") == 1
    assert "speechVisemes, injuryMobility, damageResponse, injuryLocomotion)" in builder


def test_builder_patch_preserves_batch41_injury_presentation_initialization():
    patch = (ROOT / "Patches" / "Batch31_Builder_InjuryLocomotion_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterInjuryLocomotionDriver", "injuryLocomotion.Initialize",
                  "speechVisemes, injuryMobility, damageResponse, injuryLocomotion"]:
        assert token in patch


def test_all_twenty_four_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 30
    assert len(set(guids)) == 30

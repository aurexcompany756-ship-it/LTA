from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_locomotion_polish_auto_binds_humanoid_spine_neck_and_shoulders():
    source = read("AurexCharacterLocomotionPolishDriver.cs")
    for token in ["HumanBodyBones.Spine", "HumanBodyBones.Neck", "HumanBodyBones.LeftShoulder",
                  "HumanBodyBones.RightShoulder", "Rig_Spine", "Rig_Shoulder_L"]:
        assert token in source


def test_locomotion_polish_receives_all_movement_modes():
    source = read("AurexCharacterLocomotionPolishDriver.cs")
    for token in ["SetMovementState", "isGrounded", "isSprinting", "isCrouching", "isSwimming",
                  "UseRootMotionSampling", "SetAiming", "SetInteracting"]:
        assert token in source


def test_locomotion_polish_maps_acceleration_braking_and_turning_to_posture():
    source = read("AurexCharacterLocomotionPolishDriver.cs")
    for token in ["accelerationLean", "brakingLean", "turnLean", "Vector3.SignedAngle",
                  "CurrentTurnRate", "externalTurnInput", "localAcceleration"]:
        assert token in source


def test_locomotion_polish_has_start_stop_settle_and_stride_rhythm():
    source = read("AurexCharacterLocomotionPolishDriver.cs")
    for token in ["ReportStopImpulse", "stopPulse", "stopSettle", "gaitPhase", "gaitFrequency",
                  "shoulderPhase", "sprinting", "crouching"]:
        assert token in source


def test_locomotion_polish_suppresses_secondary_motion_when_aiming_or_interacting():
    source = read("AurexCharacterLocomotionPolishDriver.cs")
    for token in ["if (aiming) movementScale *= 0.62f", "if (interacting) movementScale *= 0.35f",
                  "swimmingMotionScale"]:
        assert token in source


def test_locomotion_polish_layers_reversibly_without_per_frame_allocations():
    source = read("AurexCharacterLocomotionPolishDriver.cs")
    for token in ["ApplyOffset", "lastFinal", "lastOffset", "Quaternion.Inverse", "OnDisable"]:
        assert token in source
    assert "new Quaternion[" not in source[source.index("private void LateUpdate"):source.index("private void ApplyOffset")]


def test_aim_posture_exposes_stability_and_injury_modifiers():
    source = read("AurexCharacterAimPostureDriver.cs")
    for token in ["AimStability01", "SetInjuryFactors", "injuryAimFactor", "injuryGripFactor",
                  "ApplyShotRecoil"]:
        assert token in source


def test_aim_posture_maps_breath_stress_stamina_and_movement_to_stability():
    source = read("AurexCharacterAimPostureDriver.cs")
    for token in ["SetCondition", "breathingPhase", "stressSway", "movementSway",
                  "movingAimPenalty", "staminaPenalty", "breathPenalty"]:
        assert token in source


def test_aim_posture_receives_input_and_weapon_pivot_recoil_events():
    source = read("AurexCharacterAimPostureDriver.cs")
    for token in ["SetAimInput", "SetWeaponPivot", "ApplyShotRecoil", "weaponPivot",
                  "maximumWeaponRecoil", "recoilRecovery"]:
        assert token in source


def test_aim_posture_uses_smoothed_recoil_and_restores_layered_transforms():
    source = read("AurexCharacterAimPostureDriver.cs")
    for token in ["recoilVelocity", "recoilAngle", "Quaternion.Slerp", "ApplyWeaponRecoil",
                  "lastOffset", "Quaternion.Inverse", "OnDisable"]:
        assert token in source


def test_router_routes_locomotion_aim_condition_and_recoil_signals():
    source = read("AurexCharacterMotionStateRouter.cs")
    for token in ["locomotionPolish.SetMovementState", "aimPosture.SetMovementState",
                  "aimPosture.SetAiming", "aimPosture.SetCondition", "SetAimInput",
                  "SetWeaponAimPivot", "ReportShotRecoil", "SetTurnInput",
                  "CurrentAimStabilityFactor", "RefreshAimInjuryFactors"]:
        assert token in source


def test_batch42_integration_patch_contains_both_drivers():
    patch = (ROOT / "Patches" / "Batch31_Builder_NaturalLocomotion_Aim_Integration.patch").read_text(encoding="utf-8")
    assert "AurexCharacterLocomotionPolishDriver" in patch
    assert "AurexCharacterAimPostureDriver" in patch


def test_all_twenty_six_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 27
    assert len(set(guids)) == 27

def test_batch42_layers_use_separate_optional_rig_targets_to_avoid_pose_conflicts():
    locomotion = read("AurexCharacterLocomotionPolishDriver.cs")
    aim = read("AurexCharacterAimPostureDriver.cs")
    assert 'if (spineRoot == null) spineRoot = upperBodyFallback' not in locomotion
    assert 'HumanBodyBones.LeftShoulder' not in aim
    assert 'Rig_AimSupportShoulder_L' in aim
    assert 'layeredBones[0] = chestRoot;' in aim

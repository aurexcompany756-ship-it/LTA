from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_balance_driver_maps_acceleration_braking_and_turn_inertia():
    source = read("AurexCharacterBalanceDriver.cs")
    for token in ["accelerationLean", "turningLean", "previousForward", "Vector3.SignedAngle",
                  "localAcceleration.z", "localAcceleration.x", "Mathf.Clamp"]:
        assert token in source


def test_balance_driver_uses_slope_and_carried_load():
    source = read("AurexCharacterBalanceDriver.cs")
    for token in ["SetGroundNormal", "SetCarryingLoad01", "groundNormal", "carryingLoadLean",
                  "inclinePitch", "inclineRoll"]:
        assert token in source


def test_balance_driver_has_landing_recovery_and_reversible_layered_offsets():
    source = read("AurexCharacterBalanceDriver.cs")
    for token in ["TriggerLandingImpact", "impactRecoverySpeed", "impactPulse", "ApplyLayeredOffset",
                  "Quaternion.Inverse", "OnDisable"]:
        assert token in source


def test_motion_router_fans_locomotion_to_animator_footsteps_and_balance():
    source = read("AurexCharacterMotionStateRouter.cs")
    for token in ["SetLocomotionState", "animationSignals.SetLocomotion", "footsteps.SetMovementState",
                  "balance.SetMovementState", "UseAutomaticMovementSampling"]:
        assert token in source


def test_motion_router_exposes_interaction_gesture_hand_and_eye_controls():
    source = read("AurexCharacterMotionStateRouter.cs")
    for token in ["SetAiming", "SetInteracting", "PlayGesture", "SetHandPose", "SetLookTarget",
                  "SetLookPoint", "ClearLookTarget"]:
        assert token in source


def test_motion_router_unifies_dialogue_conditions_environment_and_landing():
    source = read("AurexCharacterMotionStateRouter.cs")
    for token in ["SetSpeechViseme", "SetSpeechAmplitude", "SetSpeechSilence", "SetCondition",
                  "SetEnvironment", "SetGroundNormal", "SetCarryingLoad", "ReportLanding"]:
        assert token in source


def test_loadout_weight_updates_body_balance_automatically():
    source = read("AurexCharacterLoadoutDriver.cs")
    for token in ["carriedLoad01", "SetBalanceDriver", "UpdateCarriedLoad", "balance.SetCarryingLoad01"]:
        assert token in source


def test_landing_response_triggers_body_balance_recovery():
    source = read("AurexCharacterImpactResponseDriver.cs")
    for token in ["SetBalanceDriver", "balance.TriggerLandingImpact(impact)"]:
        assert token in source


def test_builder_patch_initializes_balance_and_unified_state_router():
    patch = (ROOT / "Patches" / "Batch31_Builder_MotionBalance_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterBalanceDriver", "AurexCharacterMotionStateRouter",
                  "impactResponse.SetBalanceDriver(balance)", "loadout.SetBalanceDriver(balance)",
                  "motionRouter.Initialize(characterAnimator"]:
        assert token in patch


def test_all_twenty_one_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 26
    assert len(set(guids)) == 26

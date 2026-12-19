from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_footstep_driver_covers_surface_types_and_profile_audio():
    source = read("AurexCharacterFootstepDriver.cs")
    for token in ["Concrete", "Asphalt", "Grass", "Gravel", "Sand", "Wood", "Metal", "Water", "Snow", "Mud",
                  "PhysicMaterial", "AudioClip[] clips", "PlayOneShot"]:
        assert token in source


def test_footstep_driver_supports_manual_and_automatic_step_events():
    source = read("AurexCharacterFootstepDriver.cs")
    for token in ["automaticCadence", "AnimationEventLeftFoot", "AnimationEventRightFoot",
                  "TriggerFootstep", "onFootstepSurface.Invoke", "onFootstepSide.Invoke"]:
        assert token in source


def test_footsteps_use_grounding_speed_stride_and_swimming_suppression():
    source = read("AurexCharacterFootstepDriver.cs")
    for token in ["characterController.isGrounded", "minimumStepSpeed", "walkStepDistance",
                  "sprintStepDistance", "crouchStepDistance", "swimming", "distanceSinceStep"]:
        assert token in source


def test_footstep_surface_feedback_accumulates_dirt_and_wetness():
    source = read("AurexCharacterFootstepDriver.cs")
    for token in ["surfaceResponse.AddDirt", "surfaceResponse.SetSurfaceState",
                  "dirtPerStep", "wetnessPerStep", "ResolveProfile"]:
        assert token in source


def test_impact_driver_maps_landing_strength_to_expression_and_events():
    source = read("AurexCharacterImpactResponseDriver.cs")
    for token in ["ReportLanding", "minimumLandingSpeed", "hardLandingSpeed", "SetTemporaryExpression",
                  "onLanding.Invoke", "onHardLanding.Invoke", "PlayOneShot"]:
        assert token in source


def test_builder_initializes_footstep_and_impact_components():
    patch = (ROOT / "Patches" / "Batch31_Builder_GroundContact_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterFootstepDriver", "AurexCharacterImpactResponseDriver",
                  "footsteps.Initialize(characterAnimator, surfaceResponse, motor)",
                  "impactResponse.Initialize(conditionResponse)"]:
        assert token in patch


def test_all_seventeen_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 17
    assert len(set(guids)) == 17


def test_footstep_driver_supports_external_motor_state_and_safe_tag_matching():
    source = read("AurexCharacterFootstepDriver.cs")
    for token in ["SetMovementState", "UseAutomaticMovementSampling",
                  "StringComparison.Ordinal", "ground.tag", "groundMask"]:
        assert token in source

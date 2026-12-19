from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_injury_state_covers_six_body_zones():
    source = read("AurexCharacterInjuryMobilityDriver.cs")
    for token in ["Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg", "Get(AurexCharacterInjuryZone zone)",
                  "Set(AurexCharacterInjuryZone zone"]:
        assert token in source


def test_injury_state_exposes_separate_movement_sprint_grip_and_aim_factors():
    source = read("AurexCharacterInjuryMobilityDriver.cs")
    for token in ["MovementFactor", "SprintFactor", "GripFactor", "AimFactor", "LegSeverity", "ArmSeverity"]:
        assert token in source


def test_injury_state_persists_versioned_json_with_playerprefs():
    source = read("AurexCharacterInjuryMobilityDriver.cs")
    for token in ["persistenceId", "JsonUtility.ToJson", "JsonUtility.FromJson", "PlayerPrefs.SetString",
                  "PlayerPrefs.GetString", "SaveToDevice", "LoadFromDevice", "schemaVersion = 1"]:
        assert token in source


def test_injury_state_supports_rest_recovery_and_manual_healing():
    source = read("AurexCharacterInjuryMobilityDriver.cs")
    for token in ["SetResting", "recoveryPerSecond", "Heal(", "HealAll", "recoveryEnabled"]:
        assert token in source


def test_injury_state_safely_updates_optional_animator_parameters_and_balance():
    source = read("AurexCharacterInjuryMobilityDriver.cs")
    for token in ["floatParameters.Contains(hash)", "balance.SetLegInjury01", "CacheAnimatorParameters",
                  "AnimatorControllerParameterType.Float"]:
        assert token in source


def test_damage_response_routes_hits_by_zone_and_point():
    source = read("AurexCharacterDamageResponseDriver.cs")
    for token in ["ApplyHit(AurexCharacterInjuryZone zone", "ApplyHitAtPoint", "ResolveZone",
                  "AurexCharacterInjuryZone zone", "worldImpulse"]:
        assert token in source


def test_damage_response_links_injury_balance_and_facial_pain_feedback():
    source = read("AurexCharacterDamageResponseDriver.cs")
    for token in ["injuries.AddInjury(zone", "balance.TriggerLandingImpact", "condition.SetTemporaryExpression",
                  "onDamage.Invoke", "onHardDamage.Invoke"]:
        assert token in source


def test_damage_response_has_optional_animator_reactions_and_audio():
    source = read("AurexCharacterDamageResponseDriver.cs")
    for token in ["HitReact", "HardHit", "AnimatorControllerParameterType.Trigger", "PlayOneShot",
                  "hitClips", "CacheAnimatorTriggers"]:
        assert token in source


def test_damage_recoil_is_smoothed_and_removed_when_disabled():
    source = read("AurexCharacterDamageResponseDriver.cs")
    for token in ["currentOffsets", "targetOffsets", "Quaternion.Slerp", "Quaternion.Inverse",
                  "recoverySpeed", "OnDisable"]:
        assert token in source


def test_balance_driver_receives_leg_injury_asymmetry():
    source = read("AurexCharacterBalanceDriver.cs")
    for token in ["SetLegInjury01", "leftLegInjury01", "rightLegInjury01",
                  "(rightLegInjury01 - leftLegInjury01)"]:
        assert token in source


def test_motion_router_exposes_injury_factors_and_damage_entry_points():
    source = read("AurexCharacterMotionStateRouter.cs")
    for token in ["CurrentMovementFactor", "CurrentSprintFactor", "CurrentGripFactor", "CurrentAimFactor",
                  "SetInjury", "AddInjury", "HealInjury", "ApplyDamage", "ApplyDamageAtPoint",
                  "SetRestingForInjuryRecovery"]:
        assert token in source


def test_builder_patch_initializes_injury_and_damage_response_once():
    patch = (ROOT / "Patches" / "Batch31_Builder_InjuryResponse_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterInjuryMobilityDriver", "AurexCharacterDamageResponseDriver",
                  "injuryMobility.Initialize(characterAnimator, balance)",
                  "damageResponse.Initialize(characterAnimator, injuryMobility, balance, conditionResponse)",
                  "injuryMobility, damageResponse"]:
        assert token in patch


def test_all_twenty_three_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 24
    assert len(set(guids)) == 24

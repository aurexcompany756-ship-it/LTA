from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_weapon_handling_exposes_distinct_weapon_modes_and_ready_states():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["Unarmed, Sidearm, Compact, LongGun, Heavy, Tool",
                  "Stowed, LowReady, HighReady, Aiming, Reloading"]:
        assert token in source


def test_weapon_profiles_are_data_driven_and_support_per_item_tuning():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["profileId", "usesSupportHand", "primaryGrip", "supportGrip",
                  "recoilScale", "aimStabilityScale", "gripScale", "reloadHandlingScale",
                  "weaponPivotPath"]:
        assert token in source


def test_weapon_driver_initializes_existing_character_systems():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["AurexCharacterMotionStateRouter", "AurexCharacterHandPoseDriver",
                  "AurexCharacterLoadoutDriver", "AurexCharacterAimPostureDriver",
                  "public void Initialize("]:
        assert token in source


def test_weapon_driver_can_resolve_profiles_and_current_primary_loadout_item():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["SetWeaponProfile(string profileId", "SetWeaponFromPrimaryLoadout",
                  "GetEquippedItemId(AurexCharacterLoadoutSlot.Primary)", "ResolveWeaponPivot"]:
        assert token in source


def test_weapon_driver_maps_low_high_aim_and_reload_states_to_hand_poses():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["AurexCharacterWeaponReadyState.LowReady", "AurexCharacterWeaponReadyState.HighReady",
                  "AurexCharacterWeaponReadyState.Aiming", "AurexCharacterWeaponReadyState.Reloading",
                  "ApplyHandPoses", "AurexCharacterHandPose.Open", "AurexCharacterHandPose.Relaxed"]:
        assert token in source


def test_weapon_driver_automatically_requires_support_hand_for_long_and_heavy_profiles():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    assert "activeProfile.mode == AurexCharacterWeaponMode.LongGun" in source
    assert "activeProfile.mode == AurexCharacterWeaponMode.Heavy" in source
    assert "supportHandIndex" in source
    assert "int primaryIndex = 1 - supportIndex" in source


def test_weapon_driver_routes_aim_input_and_aim_state_to_router():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["router.SetAiming(aiming)", "router.SetAimInput(input)",
                  "router.SetWeaponAimPivot(activeWeaponPivot)", "ToggleAim()"]:
        assert token in source


def test_weapon_driver_routes_shot_recoil_but_keeps_combat_values_external():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["ReportShot(", "router.ReportShotRecoil(strength, localKickDirection)",
                  "RecoilScale", "SetReloading(", "SetReloadProgress("]:
        assert token in source


def test_weapon_driver_exposes_dynamic_grip_aim_and_reload_handling_factors():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["AimStability01", "GripCapability01", "ReloadHandlingFactor",
                  "router.CurrentAimStabilityFactor", "router.CurrentGripFactor"]:
        assert token in source


def test_weapon_driver_clear_resets_weapon_pivot_aim_and_hand_poses():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["ClearWeapon()", "router.SetWeaponAimPivot(null)", "router.SetAiming(false)",
                  "restoreHandsWhenCleared", "AurexCharacterHandPose.Relaxed"]:
        assert token in source


def test_weapon_driver_emits_state_changes_for_ui_and_gameplay_integration():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["AurexCharacterWeaponStateEvent", "onReadyStateChanged.Invoke",
                  "CurrentReadyState", "IsReloading", "ReloadProgress01"]:
        assert token in source


def test_builder_initializes_weapon_handling_exactly_once():
    builder = (ROOT / "Assets" / "AUREX" / "Characters" / "AurexCharacterDetailBuilder.cs").read_text(encoding="utf-8")
    assert builder.count("weaponHandling.Initialize(motionRouter, handPose, loadout, aimPosture)") == 1
    assert builder.count("GetComponent<AurexCharacterWeaponHandlingDriver>()") == 1


def test_batch43_patch_preserves_weapon_handling_builder_integration():
    patch = (ROOT / "Patches" / "Batch31_Builder_WeaponHandling_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterWeaponHandlingDriver", "weaponHandling.Initialize",
                  "motionRouter, handPose, loadout, aimPosture"]:
        assert token in patch


def test_aim_toggle_cannot_enter_aim_from_stowed_or_during_reload():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    assert "if (!hasWeapon || reloading || readyState == AurexCharacterWeaponReadyState.Stowed) return;" in source



def test_weapon_driver_supports_runtime_profile_registration_and_removal():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    for token in ["RegisterProfile(", "UnregisterProfile(", "entries.ToArray()",
                  "activeProfile.profileId", "ClearWeapon()"]:
        assert token in source


def test_weapon_driver_restores_saved_primary_loadout_profile_during_initialize():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    initialize = source[source.index("public void Initialize("):source.index("public bool RegisterProfile(")]
    assert "SetWeaponFromPrimaryLoadout()" in initialize


def test_weapon_driver_reapplies_weapon_state_after_component_reenable():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    assert "private void OnEnable()" in source
    assert "router.SetWeaponAimPivot(activeWeaponPivot)" in source
    assert "ApplyHandPoses();" in source


def test_loadout_driver_automatically_refreshes_weapon_profile_when_primary_changes():
    loadout = read("AurexCharacterLoadoutDriver.cs")
    assert "SetWeaponHandlingDriver(AurexCharacterWeaponHandlingDriver driver)" in loadout
    assert loadout.count("weaponHandling.SetWeaponFromPrimaryLoadout()") == 2


def test_weapon_driver_clears_stale_profile_when_primary_item_has_no_matching_profile():
    source = read("AurexCharacterWeaponHandlingDriver.cs")
    method = source[source.index("public bool SetWeaponFromPrimaryLoadout()"):source.index("public void ClearWeapon()")]
    assert "if (hasWeapon) ClearWeapon();" in method
    assert "if (SetWeaponProfile(itemId)) return true;" in method

def test_all_twenty_seven_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 31
    assert len(set(guids)) == 31

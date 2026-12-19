from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_loadout_has_six_slots_and_stable_item_ids():
    source = read("AurexCharacterLoadoutDriver.cs")
    for token in ["Primary", "Secondary", "Back", "LeftHip", "RightHip", "Utility",
                  "primaryItemId", "secondaryItemId", "backItemId", "leftHipItemId", "rightHipItemId", "utilityItemId"]:
        assert token in source


def test_loadout_supports_equip_unequip_and_slot_swapping():
    source = read("AurexCharacterLoadoutDriver.cs")
    for token in ["bool Equip(", "bool Unequip(", "SwapSlots(", "UnequipAll(", "GetEquippedInstance("]:
        assert token in source


def test_loadout_persists_json_by_item_id():
    source = read("AurexCharacterLoadoutDriver.cs")
    for token in ["PlayerPrefs.SetString", "PlayerPrefs.Save", "JsonUtility.ToJson", "JsonUtility.FromJson",
                  "ExportLoadoutJson", "ImportLoadoutJson", "schemaVersion = 1"]:
        assert token in source


def test_two_hand_items_use_reach_driver_and_secondary_grip_anchor():
    source = read("AurexCharacterLoadoutDriver.cs")
    for token in ["useTwoHands", "secondaryGripPath", "FindOrCreateSecondaryGrip", "reach.BeginReach(grip",
                  "reach.EndReach()", "fallbackGripPosition"]:
        assert token in source


def test_loadout_builder_receives_equipment_and_reach_dependencies():
    patch = (ROOT / "Patches" / "Batch31_Builder_CharacterLoadout_Integration.patch").read_text(encoding="utf-8")
    assert "AurexCharacterLoadoutDriver" in patch
    assert "loadout.Initialize(equipment, reach)" in patch


def test_all_eleven_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 23
    assert len(set(guids)) == 23

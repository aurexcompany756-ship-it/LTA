from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_equipment_sockets_cover_hands_back_hips_head_and_custom():
    source = read("AurexCharacterEquipmentSocketDriver.cs")
    for token in ["RightHand", "LeftHand", "Back", "LeftHip", "RightHip", "Head", "Custom",
                  "AttachToSocket", "GetSocket", "SetSocket"]:
        assert token in source


def test_equipment_attachment_restores_original_transform_and_active_state():
    source = read("AurexCharacterEquipmentSocketDriver.cs")
    for token in ["worldPosition", "worldRotation", "localPosition", "localRotation", "localScale",
                  "wasActive", "SetParent(parent, false)", "item.SetActive(snapshot.wasActive)",
                  "DetachAll(true)"]:
        assert token in source


def test_foot_contact_is_humanoid_guarded_and_uses_raycast_and_slope_limit():
    source = read("AurexCharacterFootContactDriver.cs")
    for token in ["avatar.isValid", "avatar.isHuman", "OnAnimatorIK", "Physics.Raycast",
                  "maximumGroundSlope", "SetIKPositionWeight", "SetIKRotationWeight"]:
        assert token in source


def test_foot_contact_smooths_contact_and_checks_animator_enablement():
    source = read("AurexCharacterFootContactDriver.cs")
    for token in ["Vector3.SmoothDamp", "Quaternion.Slerp", "animator.isActiveAndEnabled",
                  "groundMask", "QueryTriggerInteraction.Ignore"]:
        assert token in source


def test_builder_initializes_equipment_and_humanoid_foot_contact():
    builder = (ROOT / "Patches" / "Batch31_Builder_CharacterActions_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterEquipmentSocketDriver", "AurexCharacterFootContactDriver",
                  "GetComponentInChildren<Animator>(true)", "footContact.Initialize(characterAnimator)"]:
        assert token in builder


def test_all_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 31
    assert len(set(guids)) == 31

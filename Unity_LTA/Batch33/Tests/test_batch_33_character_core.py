from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_face_driver_has_expressions_blink_and_rig_fallbacks():
    source = read("AurexCharacterFacialExpressionDriver.cs")
    for token in ["SetExpression", "TriggerBlink", "SetBlendShapeWeight", "ApplyFallbackExpression",
                  "Rig_Eyelid_L", "Rig_Eyelid_R", "Rig_BrowFiber", "Rig_Upper_Lip", "Rig_Lower_Lip"]:
        assert token in source


def test_hair_driver_uses_player_weather_and_wind():
    source = read("AurexCharacterHairMotionDriver.cs")
    for token in ["SetEnvironment", "weatherSystem.Wetness01", "playerMotor.IsSwimming",
                  "windWorldDirection", "maximumSwayDegrees"]:
        assert token in source


def test_customization_is_versioned_and_saved():
    source = read("AurexCharacterCustomizationDriver.cs")
    for token in ["schemaVersion = 1", "JsonUtility.ToJson", "JsonUtility.FromJson",
                  "PlayerPrefs.SetString", "PlayerPrefs.Save", "ApplyAndSaveState", "MaterialPropertyBlock"]:
        assert token in source


def test_animator_adapter_ignores_missing_parameters():
    source = read("AurexCharacterAnimationSignalBridge.cs")
    for token in ["floatParameters.Contains(hash)", "boolParameters.Contains(hash)", "SetLocomotion",
                  "SetInteractionState", "SetAiming"]:
        assert token in source


def test_all_eight_character_scripts_have_unique_meta_guids():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 21
    assert len(set(guids)) == 21

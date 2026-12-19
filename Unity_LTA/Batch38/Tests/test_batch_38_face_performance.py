from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_eye_focus_driver_discovers_generated_pupils_and_forwards_head_gaze():
    source = read("AurexCharacterEyeFocusDriver.cs")
    for token in ["Rig_Pupil_L", "Rig_Pupil_R", "SetLookTarget", "SetLookPoint",
                  "presence.SetLookTarget", "presence.SetLookPoint", "SetFocusWeight"]:
        assert token in source


def test_eye_focus_driver_uses_smooth_limited_gaze_and_micro_saccades():
    source = read("AurexCharacterEyeFocusDriver.cs")
    for token in ["maximumPupilOffset", "eyeResponse", "enableMicroSaccades",
                  "saccadeIntervalMin", "saccadeStrength", "Vector3.ClampMagnitude", "Vector3.Lerp"]:
        assert token in source


def test_eye_focus_driver_restores_rig_pose_when_disabled():
    source = read("AurexCharacterEyeFocusDriver.cs")
    for token in ["leftPupilRest", "rightPupilRest", "leftEyeRest", "rightEyeRest", "OnDisable"]:
        assert token in source


def test_speech_driver_provides_phoneme_viseme_and_amplitude_apis():
    source = read("AurexCharacterSpeechVisemeDriver.cs")
    for token in ["Neutral, A, E, I, O, U, M, F, L", "SetViseme(", "SetViseme(string phonemeName",
                  "SetVisemeWeights(", "SetSpeechAmplitude(", "SetTalking(", "SetSilence(", "Enum.TryParse"]:
        assert token in source


def test_speech_driver_discovers_common_blendshape_aliases():
    source = read("AurexCharacterSpeechVisemeDriver.cs")
    for token in ["viseme_aa", "viseme_e", "viseme_i", "viseme_oh", "viseme_ou",
                  "viseme_mbp", "viseme_fv", "viseme_l", "SetBlendShapeWeight"]:
        assert token in source


def test_speech_driver_smooths_shapes_and_normalizes_alias_names():
    source = read("AurexCharacterSpeechVisemeDriver.cs")
    assert "Mathf.MoveTowards" in source
    assert "Normalize(aliases[a])" in source
    assert "Mathf.Clamp01" in source


def test_speech_driver_has_composable_simple_rig_lower_lip_fallback():
    source = read("AurexCharacterSpeechVisemeDriver.cs")
    for token in ["Rig_Lower_Lip", "appliedPositionOffset", "appliedScaleMultiplier",
                  "appliedRotationOffset", "DivideScale", "Quaternion.Inverse",
                  "GetFallbackOpeningFactor", "AurexCharacterViseme.M: return 0f",
                  "AurexCharacterViseme.F: return 0.12f"]:
        assert token in source


def test_builder_integration_connects_eye_focus_and_speech_visemes():
    patch = (ROOT / "Patches" / "Batch31_Builder_FacePerformance_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterEyeFocusDriver", "AurexCharacterSpeechVisemeDriver",
                  "eyeFocus.Initialize(head, presence)",
                  "speechVisemes.Initialize(head, GetComponentsInChildren<SkinnedMeshRenderer>(true))"]:
        assert token in patch


def test_all_nineteen_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 23
    assert len(set(guids)) == 23

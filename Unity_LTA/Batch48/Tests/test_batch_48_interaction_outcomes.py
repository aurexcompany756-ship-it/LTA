from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_outcome_driver_covers_success_failure_blocked_cancelled_and_interrupted_states():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "Succeeded, Failed, Blocked, Cancelled, Interrupted" in source


def test_outcome_profiles_define_per_type_gesture_and_expression_responses():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    for token in ["interactionType", "successGesture", "failureGesture", "blockedGesture",
                  "cancelledGesture", "successExpression", "failureExpression",
                  "blockedExpression", "cancelledExpression"]:
        assert token in source


def test_outcome_profiles_support_duration_intensity_audio_and_target_gaze():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    for token in ["successDuration", "failureDuration", "expressionIntensity", "successAudio",
                  "failureAudio", "audioVolume", "lookAtTarget", "preferredArm"]:
        assert token in source


def test_outcome_driver_initializes_action_bridge_router_condition_and_audio():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    for token in ["AurexCharacterInteractionActionBridge", "AurexCharacterMotionStateRouter",
                  "AurexCharacterConditionResponseDriver", "GetComponent<AudioSource>()",
                  "public void Initialize("]:
        assert token in source


def test_outcome_driver_subscribes_to_action_bridge_complete_and_cancel_events():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "actionBridge.OnSequenceCompleted.AddListener(HandleSequenceCompleted)" in source
    assert "actionBridge.OnSequenceCancelled.AddListener(HandleSequenceCancelled)" in source


def test_outcome_driver_automatically_maps_completed_and_cancelled_action_sequences():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "ReportOutcome(target, AurexCharacterInteractionOutcome.Succeeded)" in source
    assert "ReportOutcome(target, AurexCharacterInteractionOutcome.Cancelled)" in source


def test_outcome_driver_allows_gameplay_to_report_failed_or_blocked_interactions():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "public void ReportOutcome(AurexWorldInteractable target, AurexCharacterInteractionOutcome outcome)" in source
    assert "AurexCharacterInteractionOutcome.Failed" in source
    assert "AurexCharacterInteractionOutcome.Blocked" in source


def test_outcome_driver_routes_gestures_to_motion_router_and_expressions_to_condition_response():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "router.PlayGesture(gesture, arm, duration)" in source
    assert "conditionResponse.SetTemporaryExpression(expression, duration, intensity)" in source


def test_outcome_driver_can_look_at_world_target_and_play_optional_audio():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "router.SetLookTarget(target.FocusTarget)" in source
    assert "audioSource.PlayOneShot(clip, volume)" in source


def test_outcome_driver_has_runtime_profile_registration_and_removal():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "RegisterProfile(AurexCharacterInteractionOutcomeProfile profile)" in source
    assert "UnregisterProfile(AurexCharacterInteractionType type)" in source
    assert "profiles = expanded" in source
    assert "profiles = reduced" in source


def test_outcome_driver_maps_each_outcome_to_distinct_profile_and_fallback_responses():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    for token in ["case AurexCharacterInteractionOutcome.Succeeded", "case AurexCharacterInteractionOutcome.Failed",
                  "case AurexCharacterInteractionOutcome.Blocked", "case AurexCharacterInteractionOutcome.Cancelled",
                  "case AurexCharacterInteractionOutcome.Interrupted", "fallbackSuccessGesture",
                  "fallbackFailureGesture", "fallbackBlockedGesture"]:
        assert token in source


def test_outcome_driver_exposes_outcome_event_for_hud_or_gameplay_listeners():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "AurexCharacterInteractionOutcomeEvent : UnityEvent<AurexWorldInteractable, AurexCharacterInteractionOutcome>" in source
    assert "onOutcome.Invoke(target, outcome)" in source


def test_outcome_driver_unsubscribes_and_resubscribes_safely_when_disabled_or_enabled():
    source = read("AurexCharacterInteractionOutcomeDriver.cs")
    assert "private void Unsubscribe()" in source
    assert "actionBridge.OnSequenceCompleted.RemoveListener(HandleSequenceCompleted)" in source
    assert "actionBridge.OnSequenceCancelled.RemoveListener(HandleSequenceCancelled)" in source
    assert "private void OnEnable()" in source
    assert "if (initialized) Subscribe()" in source


def test_builder_patch_initializes_outcome_driver_once_after_action_bridge():
    patch = (ROOT / "Patches" / "Batch31_Builder_InteractionOutcome_Integration.patch").read_text(encoding="utf-8")
    assert patch.count("outcomeDriver.Initialize(actionBridge, motionRouter, conditionResponse)") == 1
    assert "AurexCharacterInteractionOutcomeDriver" in patch


def test_all_thirty_two_character_meta_guids_remain_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 34
    assert len(set(guids)) == 34

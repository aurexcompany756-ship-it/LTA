from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_action_bridge_exposes_reach_commit_progress_complete_and_cancel_animation_events():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["AnimationEvent_ReachContact", "AnimationEvent_ActionCommit",
                  "AnimationEvent_SetProgress", "AnimationEvent_Complete", "AnimationEvent_Cancel"]:
        assert token in source


def test_action_bridge_requires_active_context_and_available_interactable_to_begin():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["BeginSequence(AurexWorldInteractable target)", "target.IsAvailable",
                  "contextInteractions == null", "!contextInteractions.IsBusy", "sequenceActive = true"]:
        assert token in source


def test_reach_contact_moves_context_to_performing_phase():
    source = read("AurexCharacterInteractionActionBridge.cs")
    assert "contextInteractions.MarkPerforming()" in source
    assert "SetProgress(0.25f)" in source


def test_action_commit_is_one_shot_and_notifies_world_object():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["actionCommitted", "activeTarget.NotifyActionCommitted()", "onActionCommitted.Invoke(activeTarget)",
                  "contextInteractions.SetProgress(0.72f)"]:
        assert token in source


def test_sequence_completion_commits_before_completing_context_and_world_target():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["if (!actionCommitted && !CommitAction())", "contextInteractions.CompleteInteraction(true)",
                  "completed.NotifyCompleted()", "onSequenceCompleted.Invoke(completed)"]:
        assert token in source


def test_sequence_cancellation_releases_context_and_notifies_world_target():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["contextInteractions.CancelInteraction()", "cancelled.NotifyCancelled()",
                  "onSequenceCancelled.Invoke(cancelled)", "ResetSequence()"]:
        assert token in source


def test_action_bridge_forwards_animation_progress_to_context_and_ui_events():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["AnimationEvent_SetProgress", "contextInteractions.SetProgress(normalized)",
                  "onSequenceProgress.Invoke(normalized)"]:
        assert token in source


def test_action_bridge_has_optional_timed_fallback_when_animation_events_are_disabled():
    source = read("AurexCharacterInteractionActionBridge.cs")
    for token in ["useAnimationEvents", "autoAdvanceWhenEventsAreDisabled", "fallbackActionCommitDelay",
                  "fallbackCompleteDelay", "elapsed += Time.deltaTime", "CompleteSequence()"]:
        assert token in source


def test_action_bridge_cancels_active_sequences_when_disabled():
    source = read("AurexCharacterInteractionActionBridge.cs")
    assert "private void OnDisable()" in source
    assert "if (sequenceActive) CancelSequence()" in source


def test_world_interactable_exposes_action_commit_completion_and_cancel_events():
    source = read("AurexWorldInteractable.cs")
    for token in ["onActionCommitted", "onCompleted", "onCancelled", "NotifyActionCommitted()",
                  "NotifyCompleted()", "NotifyCancelled()"]:
        assert token in source


def test_interaction_sensor_accepts_optional_action_bridge_and_starts_sequence_after_profile():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["AurexCharacterInteractionActionBridge actionBridgeOverride = null",
                  "actionBridge = actionBridgeOverride", "actionBridge.BeginSequence(selected)",
                  "contextInteractions.BeginInteraction("]:
        assert token in source


def test_sensor_rolls_back_context_if_action_sequence_cannot_begin():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["!actionBridge.BeginSequence(selected)", "contextInteractions.CancelInteraction()"]:
        assert token in source


def test_builder_patch_initializes_action_bridge_and_connects_sensor():
    patch = (ROOT / "Patches" / "Batch31_Builder_InteractionActionBridge_Integration.patch").read_text(encoding="utf-8")
    for token in ["AurexCharacterInteractionActionBridge", "actionBridge.Initialize(contextInteractions, motionRouter)",
                  "interactionSensor.Initialize(contextInteractions, motionRouter, transform, Camera.main, actionBridge)"]:
        assert token in patch


def test_builder_patch_creates_and_initializes_action_bridge_once():
    patch = (ROOT / "Patches" / "Batch31_Builder_InteractionActionBridge_Integration.patch").read_text(encoding="utf-8")
    assert patch.count("actionBridge.Initialize(contextInteractions, motionRouter)") == 1
    assert patch.count("GetComponent<AurexCharacterInteractionActionBridge>()") == 1


def test_all_thirty_one_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 31
    assert len(set(guids)) == 31

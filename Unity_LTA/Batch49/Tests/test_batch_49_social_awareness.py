from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_social_agent_exposes_identity_friendliness_and_personal_space():
    source = read("AurexSocialCharacterAgent.cs")
    for token in ["agentId", "displayName", "role", "friendliness", "personalSpace",
                  "AgentId", "DisplayName", "Friendliness", "PersonalSpace"]:
        assert token in source


def test_social_agent_supports_independent_focus_and_conversation_anchors():
    source = read("AurexSocialCharacterAgent.cs")
    for token in ["focusAnchor", "conversationAnchor", "FocusTarget", "ConversationTarget"]:
        assert token in source


def test_social_agent_exposes_observed_greeting_and_conversation_events():
    source = read("AurexSocialCharacterAgent.cs")
    for token in ["onObserved", "onUnobserved", "onGreetingReceived",
                  "onConversationStarted", "onConversationEnded"]:
        assert token in source


def test_social_awareness_scans_with_non_alloc_overlap_and_reusable_candidate_collections():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["Physics.OverlapSphereNonAlloc", "overlapBuffer", "HashSet<AurexSocialCharacterAgent>",
                  "uniqueCandidates.Add(agent)", "candidates.Clear()"]:
        assert token in source


def test_social_awareness_filters_self_and_unavailable_agents():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["IsSelfCollider(hit)", "agent.IsSociallyAvailable", "IsSelfCollider(Collider candidate)"]:
        assert token in source


def test_social_awareness_scores_distance_view_alignment_and_friendliness():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["distanceWeight", "viewWeight", "friendlinessWeight", "candidate.Friendliness",
                  "Vector3.Dot", "maximumViewAngle", "bestScore"]:
        assert token in source


def test_social_awareness_uses_personal_space_and_awareness_range():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    assert "candidate.PersonalSpace * 0.45f" in source
    assert "distance > awarenessRadius" in source


def test_social_awareness_updates_focus_events_prompts_and_gaze():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["previous.NotifyObserved(false)", "next.NotifyObserved(true)",
                  "onSocialFocusChanged.Invoke(next)", "onSocialPromptChanged.Invoke",
                  "router.SetLookTarget(next.FocusTarget)", "router.ClearLookTarget()"]:
        assert token in source


def test_social_awareness_uses_dwell_hold_and_break_timing_to_reduce_staring():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["acknowledgementDwell", "gazeHoldSeconds", "gazeBreakSeconds",
                  "nextAcknowledgementAt", "dwellTimer", "Time.unscaledTime"]:
        assert token in source


def test_greeting_routes_gesture_expression_and_agent_event():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["GreetFocused()", "router.PlayGesture(greetingGesture", 
                  "conditionResponse.SetTemporaryExpression(greetingExpression",
                  "target.NotifyGreetingReceived()", "onGreetingSent.Invoke(target)"]:
        assert token in source


def test_social_conversation_has_start_end_and_external_busy_controls():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    for token in ["BeginConversation()", "EndConversation(bool accepted = true)",
                  "target.NotifyConversationStarted()", "target.NotifyConversationEnded()",
                  "SetExternallyBusy(bool busy)", "router.SetInteracting(true)", "router.SetInteracting(false)"]:
        assert token in source


def test_social_awareness_resolves_camera_from_rig_then_main_camera():
    source = read("AurexCharacterSocialAwarenessDriver.cs")
    assert "GetComponentInChildren<Camera>(true)" in source
    assert "return Camera.main;" in source


def test_social_awareness_builder_patch_initializes_component_once():
    patch = (ROOT / "Patches" / "Batch31_Builder_SocialAwareness_Integration.patch").read_text(encoding="utf-8")
    assert patch.count("socialAwareness.Initialize(motionRouter, conditionResponse, transform, Camera.main)") == 1
    assert "AurexCharacterSocialAwarenessDriver" in patch


def test_social_awareness_agent_and_driver_meta_guids_are_unique_with_34_scripts():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 34
    assert len(set(guids)) == 34

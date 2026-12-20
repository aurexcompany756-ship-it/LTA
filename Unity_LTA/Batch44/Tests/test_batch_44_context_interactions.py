from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_context_interaction_driver_exposes_world_interaction_types_and_phases():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["Door, Pickup, Phone, Dialogue, VehicleEntry, VehicleExit, Console, Sit",
                  "Ladder, PushObject, Inspect, ShopCounter, Custom",
                  "Idle, Reaching, Performing, Completed, Cancelled"]:
        assert token in source


def test_interaction_profiles_define_hand_reach_gaze_and_gesture_requirements():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["interactionId", "primaryHandIndex", "primaryHandPose", "useSupportHand",
                  "supportHandIndex", "supportHandPose", "requireReach", "lookAtTarget",
                  "startGesture", "suggestedDurationSeconds"]:
        assert token in source


def test_interaction_driver_connects_existing_router_bridge_and_hand_pose_components():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["AurexCharacterMotionStateRouter", "AurexCharacterInteractionBridge",
                  "AurexCharacterHandPoseDriver", "router.SetInteracting", "interactionBridge.BeginInteraction"]:
        assert token in source


def test_interaction_driver_can_begin_profile_interactions_on_transforms_or_world_points():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["BeginInteraction(string interactionId, Transform target)",
                  "BeginInteractionAt(string interactionId, Vector3 worldPoint)",
                  "interactionBridge.BeginInteractionAt", "BeginInternal"]:
        assert token in source


def test_interaction_driver_reaches_target_before_entering_reaching_phase():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["profile.requireReach", "reachStarted = useWorldPoint",
                  "if (!reachStarted) return false", "AurexCharacterInteractionPhase.Reaching"]:
        assert token in source


def test_interaction_driver_coordinates_hand_poses_and_support_hand_selection():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["ApplyHandPoses", "profile.primaryHandPose", "profile.supportHandPose",
                  "if (support == primary) support = 1 - primary", "RestoreHands"]:
        assert token in source


def test_interaction_driver_sets_gaze_interaction_state_and_optional_gesture():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["router.SetInteracting(true)", "router.SetLookTarget(target)",
                  "router.SetLookPoint(worldPoint)", "router.PlayGesture(profile.startGesture"]:
        assert token in source


def test_interaction_driver_exposes_phase_progress_and_type_events():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["onInteractionStarted.Invoke", "onInteractionFinished.Invoke", "onPhaseChanged.Invoke",
                  "onProgressChanged.Invoke", "SetProgress(", "Progress01"]:
        assert token in source


def test_interaction_completion_ends_reach_and_restores_gaze_and_hands():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["interactionBridge.CompleteInteraction(accepted)", "router.SetInteracting(false)",
                  "router.ClearLookTarget()", "RestoreHands()", "AurexCharacterInteractionPhase.Completed"]:
        assert token in source


def test_interaction_cancel_and_disable_release_reach_and_reset_character_state():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["interactionBridge.CancelInteraction()", "AurexCharacterInteractionPhase.Cancelled",
                  "private void OnDisable()", "if (activeProfile != null) CancelInteraction()"]:
        assert token in source


def test_context_interaction_profiles_support_runtime_registration_and_removal():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["RegisterProfile(", "UnregisterProfile(", "profiles = expanded", "profiles = reduced"]:
        assert token in source


def test_builder_initializes_context_interaction_driver_once():
    patch = (ROOT / "Patches" / "Batch31_Builder_ContextInteraction_Integration.patch").read_text(encoding="utf-8")
    assert patch.count("contextInteractions.Initialize(motionRouter, interactionBridge, handPose)") == 1
    assert "AurexCharacterContextInteractionDriver" in patch


def test_batch44_interaction_driver_has_unique_meta_guid_and_twenty_eight_total_scripts():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 34
    assert len(set(guids)) == 34


def test_interaction_restores_previous_weapon_grip_instead_of_forcing_relaxed_hands():
    source = read("AurexCharacterContextInteractionDriver.cs")
    for token in ["previousLeftHandPose", "previousRightHandPose", "SaveCurrentHandPoses()",
                  "handPose.GetHandPose(0)", "handPose.GetHandPose(1)",
                  "handPose.SetHandPose(0, previousLeftHandPose)",
                  "handPose.SetHandPose(1, previousRightHandPose)"]:
        assert token in source

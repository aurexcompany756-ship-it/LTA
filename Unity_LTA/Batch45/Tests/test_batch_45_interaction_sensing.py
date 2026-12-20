from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_world_interactable_exposes_profile_identity_and_contextual_prompt():
    source = read("AurexWorldInteractable.cs")
    for token in ["interactionId", "AurexCharacterInteractionType interactionType", "displayName",
                  "prompt", "Priority", "MaximumDistance", "MaximumViewAngle", "IsAvailable"]:
        assert token in source


def test_world_interactable_supports_separate_interaction_and_focus_anchors():
    source = read("AurexWorldInteractable.cs")
    for token in ["interactionAnchor", "focusAnchor", "InteractionTarget", "FocusTarget", "GetFocusPoint()"]:
        assert token in source


def test_world_interactable_exposes_focus_and_interaction_events():
    source = read("AurexWorldInteractable.cs")
    for token in ["onFocused", "onUnfocused", "onInteractionRequested", "NotifyFocused", "NotifyInteractionRequested"]:
        assert token in source


def test_sensor_uses_non_alloc_physics_queries_and_reusable_buffers():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["Physics.OverlapSphereNonAlloc", "Physics.RaycastNonAlloc", "overlapBuffer", "rayBuffer"]:
        assert token in source
    assert "new Collider[" in source
    update = source[source.index("private void Update()"):source.index("private void ScanForBestCandidate()")]
    assert "new Collider[" not in update and "new RaycastHit[" not in update


def test_sensor_deduplicates_interactable_candidates_from_multiple_colliders():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["HashSet<AurexWorldInteractable>", "uniqueCandidates.Clear()",
                  "uniqueCandidates.Add(interactable)", "candidates.Add(interactable)"]:
        assert token in source


def test_sensor_filters_targets_by_distance_and_view_angle():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["candidate.MaximumDistance", "candidate.MaximumViewAngle", "Vector3.Dot",
                  "Mathf.Cos", "if (rootDistance > allowedDistance || viewDistance < 0.001f)"]:
        assert token in source


def test_sensor_checks_line_of_sight_and_ignores_character_and_target_colliders():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["HasLineOfSight", "IsSelfCollider", "candidate.transform",
                  "parentInteractable == candidate", "lineOfSightMask", "if (count >= rayBuffer.Length) return false"]:
        assert token in source


def test_sensor_scores_distance_view_alignment_and_interactable_priority():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["distanceWeight", "viewWeight", "priorityWeight", "candidate.Priority",
                  "bestScore", "priorityScore"]:
        assert token in source


def test_sensor_updates_focus_prompt_and_character_gaze_together():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["onFocusChanged.Invoke(next)", "onPromptChanged.Invoke",
                  "router.SetLookTarget(next.FocusTarget)", "router.ClearLookTarget()",
                  "previous.NotifyFocused(false)", "next.NotifyFocused(true)"]:
        assert token in source


def test_sensor_starts_the_matching_context_interaction_profile():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["contextInteractions.BeginInteraction(", "selected.InteractionId",
                  "selected.InteractionTarget", "selected.NotifyInteractionRequested()",
                  "onInteractionStarted.Invoke"]:
        assert token in source


def test_sensor_rejects_interaction_when_busy_or_target_is_unavailable():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    assert "public bool CanInteract => HasFocus && contextInteractions != null && !contextInteractions.IsBusy;" in source
    assert "if (!selected.IsAvailable) return false;" in source
    assert "if (contextInteractions != null && contextInteractions.IsBusy)" in source


def test_sensor_supports_explicit_input_queue_and_public_interaction_api():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["RequestInteract()", "inputQueued = true", "TryBeginFocusedInteraction()",
                  "if (inputQueued)", "public void ClearFocus()"]:
        assert token in source


def test_sensor_resolves_camera_from_character_rig_then_main_camera():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    for token in ["ResolveCamera(characterRoot)", "GetComponentInChildren<Camera>(true)", "Camera.main"]:
        assert token in source


def test_builder_patch_initializes_interaction_sensor_once():
    patch = (ROOT / "Patches" / "Batch31_Builder_InteractionSensor_Integration.patch").read_text(encoding="utf-8")
    assert patch.count("interactionSensor.Initialize(contextInteractions, motionRouter, transform, Camera.main)") == 1
    assert "AurexCharacterInteractionSensorDriver" in patch


def test_all_thirty_character_meta_guids_are_unique():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 30
    assert len(set(guids)) == 30

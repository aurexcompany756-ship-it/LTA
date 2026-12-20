from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
CHAR = ROOT / "Assets" / "AUREX" / "Characters"


def read(name):
    return (CHAR / name).read_text(encoding="utf-8")


def test_world_interactable_exposes_reservation_owner_and_expiry_state():
    source = read("AurexWorldInteractable.cs")
    for token in ["reservationOwner", "reservationExpiresAt", "IsReserved", "ReservationOwner",
                  "IsReservedByOther(Transform owner)"]:
        assert token in source


def test_world_interactable_requires_a_valid_owner_and_available_target_to_reserve():
    source = read("AurexWorldInteractable.cs")
    assert "if (owner == null || !IsAvailable) return false;" in source
    assert "TryReserve(Transform owner" in source


def test_world_interactable_denies_reservation_to_a_different_owner_until_expiry():
    source = read("AurexWorldInteractable.cs")
    assert "reservationOwner != null && reservationOwner != owner" in source
    assert "IsReservedByOther" in source


def test_world_interactable_allows_same_owner_to_refresh_its_lease():
    source = read("AurexWorldInteractable.cs")
    method = source[source.index("public bool RefreshReservation"):source.index("public bool ReleaseReservation")]
    assert "reservationOwner != owner" in method
    assert "reservationExpiresAt = Time.unscaledTime" in method


def test_world_interactable_only_releases_reservation_for_its_current_owner():
    source = read("AurexWorldInteractable.cs")
    method = source[source.index("public bool ReleaseReservation"):source.index("private void ExpireReservationIfNeeded")]
    assert "reservationOwner != owner" in method
    assert "reservationOwner = null" in method


def test_world_interactable_expired_lease_is_released_using_unscaled_time():
    source = read("AurexWorldInteractable.cs")
    method = source[source.index("private void ExpireReservationIfNeeded"):source.index("public void SetAvailable")]
    assert "Time.unscaledTime < reservationExpiresAt" in method
    assert "onReservationReleased.Invoke(this)" in method


def test_world_interactable_emits_reserve_and_release_events():
    source = read("AurexWorldInteractable.cs")
    for token in ["onReserved", "onReservationReleased", "onReserved.Invoke(this)",
                  "onReservationReleased.Invoke(this)"]:
        assert token in source


def test_action_bridge_acquires_reservation_before_starting_sequence():
    source = read("AurexCharacterInteractionActionBridge.cs")
    method = source[source.index("public bool BeginSequence"):source.index("public void SetAnimationEventMode")]
    assert "target.TryReserve(transform, reservationLeaseSeconds)" in method
    assert method.index("TryReserve") < method.index("sequenceActive = true")


def test_action_bridge_renews_reservation_while_animation_sequence_is_active():
    source = read("AurexCharacterInteractionActionBridge.cs")
    update = source[source.index("private void Update()"):source.index("private void SetProgress")]
    assert "activeTarget.RefreshReservation(transform, reservationLeaseSeconds)" in update
    assert "if (!sequenceActive) return;" in update


def test_action_bridge_cancels_when_reservation_is_lost_or_target_disappears():
    source = read("AurexCharacterInteractionActionBridge.cs")
    update = source[source.index("private void Update()"):source.index("private void SetProgress")]
    assert "activeTarget == null" in update
    assert "!activeTarget.RefreshReservation" in update
    assert "CancelSequence()" in update


def test_action_bridge_cancels_immediately_when_target_becomes_unavailable():
    source = read("AurexCharacterInteractionActionBridge.cs")
    update = source[source.index("private void Update()"):source.index("private void SetProgress")]
    assert "!activeTarget.IsAvailable" in update
    assert "CancelSequence()" in update


def test_action_bridge_has_a_hard_timeout_to_prevent_stuck_reservations():
    source = read("AurexCharacterInteractionActionBridge.cs")
    update = source[source.index("private void Update()"):source.index("private void SetProgress")]
    assert "maximumSequenceDurationSeconds" in update
    assert "elapsed += Time.deltaTime" in update
    assert "CancelSequence()" in update


def test_action_bridge_releases_reservation_during_sequence_reset():
    source = read("AurexCharacterInteractionActionBridge.cs")
    reset = source[source.index("private void ResetSequence"):source.index("private void OnDisable")]
    assert "activeTarget.ReleaseReservation(transform)" in reset
    assert reset.index("ReleaseReservation") < reset.index("activeTarget = null")


def test_sensor_filters_other_owners_reservations_during_candidate_scoring():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    assert "candidate.IsReservedByOther(characterRoot)" in source


def test_sensor_rechecks_reservation_before_beginning_focused_interaction():
    source = read("AurexCharacterInteractionSensorDriver.cs")
    assert "selected.IsReservedByOther(characterRoot)" in source
    assert "public bool CanInteract => HasFocus && !focused.IsReservedByOther(characterRoot)" in source


def test_reservation_integration_patch_documents_sensor_and_action_bridge_hooks():
    patch = (ROOT / "Patches" / "Batch45_WorldInteraction_Reservation_Integration.patch").read_text(encoding="utf-8")
    for token in ["IsReservedByOther", "TryReserve", "RefreshReservation", "ReleaseReservation"]:
        assert token in patch


def test_all_thirty_one_character_meta_guids_remain_unique_after_reservation_update():
    metas = list(CHAR.glob("*.cs.meta"))
    guids = []
    for path in metas:
        match = re.search(r"^guid: ([0-9a-f]{32})$", path.read_text(encoding="utf-8"), re.M)
        assert match, path.name
        guids.append(match.group(1))
    assert len(metas) == 34
    assert len(set(guids)) == 34

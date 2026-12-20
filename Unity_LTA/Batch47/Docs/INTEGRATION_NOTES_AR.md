# Batch47 integration notes

- Reservation logic lives on AurexWorldInteractable and is consumed by the existing InteractionActionBridge and InteractionSensor.
- TryReserve(owner, leaseSeconds) acquires the reservation for the supplied character Transform. A different owner is rejected until the reservation expires or is released.
- RefreshReservation renews the lease for the current owner. ReleaseReservation is owner-checked.
- The ActionBridge acquires the reservation before activating the sequence and renews it while the animation is active.
- If the target disappears, becomes unavailable or loses its lease, the action sequence is cancelled and its context is released.
- The sensor filters objects reserved by another character from candidate scoring and rechecks the reservation immediately before interaction start.
- Bind onReserved and onReservationReleased to HUD/world feedback as required.
- The lease is local only. For multiplayer, route reserve/refresh/release through the authoritative networking/session system and replicate the granted owner/expiry.
- No Unity Compile, Play Mode, APK or device tests have been run.

- Set `maximumSequenceDurationSeconds` slightly above the longest authored interaction animation; it is a watchdog even when Animation Events are enabled.

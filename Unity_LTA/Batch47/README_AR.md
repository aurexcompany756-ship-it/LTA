# LTA Character Batch47 — Shared Interaction Reservations

Batch47 adds a temporary per-object reservation lease to the world interaction lifecycle:

- The first character to begin an interaction reserves the target with its own Transform identity.
- Other characters filter the reserved object from focus and start attempts.
- The active animation/action bridge renews the lease while reach, commit and completion are running.
- The reservation expires automatically after its lease if the interaction stops updating.
- The reservation is released on completion, cancellation, target loss or action failure.
- Only the current owner can refresh or release the reservation.
- Separate reserved/released events can drive HUD feedback.

This is a local Unity-scene reservation. It is not network replication or server authority; a Multiplayer layer must forward reservation requests to the authoritative session/server.

- Hard maximum duration for every interaction sequence; if no completion event arrives, the sequence cancels and releases its reservation.

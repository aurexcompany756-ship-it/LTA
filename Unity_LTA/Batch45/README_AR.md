# LTA Character Batch45 — Interaction Sensing

Batch45 adds world-target discovery on top of the Batch44 contextual interaction coordinator:

- `AurexWorldInteractable` defines a matching interaction Profile ID, type, display label, prompt, priority, range and view-angle limit.
- Separate `interactionAnchor` and `focusAnchor` keep hand reach and eye gaze at appropriate points rather than the object's origin.
- `AurexCharacterInteractionSensorDriver` scans with `OverlapSphereNonAlloc`, de-duplicates multi-collider objects and reuses fixed physics buffers.
- Candidates are filtered by distance, camera view cone and optional line-of-sight raycasts.
- A weighted score considers distance, view alignment and object priority.
- Focus changes update the character gaze, UI prompt and object focus events.
- `RequestInteract` / `TryBeginFocusedInteraction` starts the matching Batch44 interaction Profile.
- Sensor input is suppressed while a contextual interaction is already active.

The sensor selects and starts an interaction. The world object's own Gameplay component still owns the actual action (opening a door, picking an item up, entering a vehicle, etc.).

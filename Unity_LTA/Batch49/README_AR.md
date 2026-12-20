# LTA Character Batch49 — Social Awareness

Batch49 adds a lightweight social-awareness layer around the player character:

- Nearby NPCs/characters can register as `AurexSocialCharacterAgent` with a display name, role, friendliness, personal space and gaze/conversation anchors.
- The player scans nearby agents using `OverlapSphereNonAlloc` and reusable buffers.
- Candidates are scored by distance, camera view alignment and friendliness; multiple colliders are de-duplicated.
- Focus changes emit observed/unobserved events and update the social prompt and character gaze.
- A dwell timer, gaze hold and gaze break interval reduce repetitive staring.
- Greeting can trigger a gesture, facial expression and agent greeting event.
- Conversation start/end updates character interaction state and notifies the other agent.
- Gameplay can mark the social layer busy and clear its focus while a different interaction is active.

The system exposes social actions; NPC dialogue, personality AI and relationship persistence remain owned by the relevant Gameplay systems.

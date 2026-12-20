# Batch49 integration notes

1. Builder creates and initializes `AurexCharacterSocialAwarenessDriver` after the outcome driver.
2. Add `AurexSocialCharacterAgent` to NPC/player characters that should be visible to the social system.
3. Put agent colliders on layers included by `socialLayers`.
4. Set `displayName`, `role`, `friendliness`, `personalSpace`, and optional focus/conversation anchors.
5. The nearest candidate is selected by distance, view angle and friendliness. The driver updates gaze and emits the social prompt event.
6. Call `GreetFocused()` from the interaction button/UI to send a greeting gesture/expression and notify the NPC agent.
7. Call `BeginConversation()` when a dialogue system accepts the interaction. Call `EndConversation()` when it closes.
8. Call `SetExternallyBusy(true)` while a door/phone/vehicle interaction should suppress social scanning; reset it to false after the action.
9. Bind agent events to NPC AI/dialogue/relationship systems. This driver does not implement conversation text or online character replication.
10. No Unity Compile, Play Mode, APK or device tests have been run.

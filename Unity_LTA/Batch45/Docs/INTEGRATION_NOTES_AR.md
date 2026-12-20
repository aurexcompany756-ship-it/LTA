# Batch45 integration notes

1. Builder creates the sensor after `AurexCharacterContextInteractionDriver` and initializes it with the contextual driver, motion router, character root and view camera.
2. Add `AurexWorldInteractable` to each interactable door, phone, pickup, vehicle entry point, console or shop counter.
3. Match its `interactionId` to a Profile registered on the character's Batch44 contextual interaction driver.
4. Set `interactionAnchor` to the hand reach location and `focusAnchor` to the gaze/UI location.
5. Put its colliders on a layer included by `interactableLayers`. Include walls/obstacles in `lineOfSightMask`.
6. Bind `onPromptChanged` to the HUD. The first string is the object label and the second is the action prompt.
7. Call `RequestInteract()` from the Android/Windows input adapter, or call `TryBeginFocusedInteraction()` directly.
8. Execute actual world gameplay from the object's `onInteractionRequested` event or the character interaction lifecycle events.
9. Unity Compile, Play Mode, APK and device tests have not been run.

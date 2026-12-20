# Batch46 integration notes

1. Builder creates and initializes `AurexCharacterInteractionActionBridge` after the context interaction driver.
2. Builder passes the bridge into `AurexCharacterInteractionSensorDriver.Initialize`.
3. Configure the relevant Batch44 interaction Profile ID on each `AurexWorldInteractable`.
4. On the interaction animation clip, place `AnimationEvent_ReachContact` when the hand reaches the object.
5. Place `AnimationEvent_ActionCommit` at the frame where the hand actually presses, grasps, turns or activates the object. Bind `onActionCommitted` on the interactable to its real Gameplay action.
6. Optional `AnimationEvent_SetProgress(float)` events can update interaction HUD progress.
7. Place `AnimationEvent_Complete` at the release/settle frame; place `AnimationEvent_Cancel` on interruption/abort clips.
8. For clips without events, disable `useAnimationEvents`, enable the timed fallback and configure the commit/completion delays.
9. The bridge coordinates lifecycle and events only. Actual door logic, inventory changes, vehicle seating, phone UI and other world effects remain with the appropriate Gameplay components.
10. No Unity Compile, Play Mode, APK or device test has been performed.

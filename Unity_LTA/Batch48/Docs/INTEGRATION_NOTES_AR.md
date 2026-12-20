# Batch48 integration notes

1. Builder creates `AurexCharacterInteractionOutcomeDriver` after the action bridge and initializes it with ActionBridge, MotionStateRouter and ConditionResponse.
2. Add one outcome Profile per interaction type in Inspector or register it at runtime with `RegisterProfile`.
3. Successful action animation completion automatically triggers the `Succeeded` response.
4. Action cancellation automatically triggers `Cancelled`.
5. For gameplay failures or blocked results, call `ReportOutcome(target, Failed)` or `ReportOutcome(target, Blocked)`.
6. Configure success/failure/blocked/cancelled gestures, facial expressions, timing, expression intensity, audio and preferred arm per Profile.
7. Bind the `OnOutcome` UnityEvent to HUD feedback, counters or other game systems.
8. The driver unsubscribes from ActionBridge events when disabled and re-subscribes when re-enabled.
9. No Unity Compile, Play Mode, APK or device tests have been run.

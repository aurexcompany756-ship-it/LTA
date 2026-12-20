# LTA Character Batch46 — Animation-Timed Interaction Actions

Batch46 separates a contextual interaction into authored animation moments:

- Hand reach/contact: `AnimationEvent_ReachContact`.
- One-shot action commit: `AnimationEvent_ActionCommit`. This is the moment a door, pickup, lever, phone or prop should perform its gameplay action.
- Optional normalized progress: `AnimationEvent_SetProgress(float)`.
- Sequence completion: `AnimationEvent_Complete`.
- Sequence cancellation: `AnimationEvent_Cancel`.
- World objects expose independent action-committed, completed and cancelled UnityEvents.
- The interaction sensor starts the action bridge after the matching Batch44 profile begins; it rolls back the contextual interaction if the bridge refuses the target.
- A configurable timed fallback is available for clips without authored Animation Events.

The action bridge does not itself open a door, add an inventory item or enter a vehicle. It emits the exact lifecycle callbacks that each world object's Gameplay component should handle.

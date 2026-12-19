# Batch41 integration notes

- Builder creates `AurexCharacterInjuryLocomotionDriver`, initializes it with the existing `AurexCharacterInjuryMobilityDriver`, character root, upper-body anchor and forearm roots, then passes it into `AurexCharacterMotionStateRouter.Initialize`.
- The unified router sends current world velocity to the injury-locomotion driver during `ApplyMovement`.
- The driver reads live severities for Head, Torso, LeftArm, RightArm, LeftLeg and RightLeg. No separate copy of injury data is kept.
- Assign exact upper-arm, forearm, thigh, calf, pelvis and head anchors in Inspector when imported rig names differ from the optional discovery aliases.
- Use the provided `SetPresentationTuning` or Inspector values to tune guard/limp degrees on the final character model.
- `SetPresentationEnabled(false)` smoothly releases offsets; setting true resumes injury reactions.
- It is possible for multiple procedural systems to target the same bone. Review layering with the final Animator and imported character rig in Unity.
- This component does not change player velocity or animation controller parameters; the injury mobility factors remain the gameplay controller's responsibility.
- Unity Compile, Play Mode, APK and device checks have not been run.

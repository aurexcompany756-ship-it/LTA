# LTA — Batch 32R Character Interaction Overlay

This branch is based on the verified Batch 31 character source branch at commit 0842edbe18cef0b228d1efe106c376f47e3d8076.

Added C# source files:
- AurexCharacterPresenceDriver.cs and .meta
- AurexCharacterReachDriver.cs and .meta
- AurexCharacterReachMath.cs and .meta
- AurexCharacterInteractionBridge.cs and .meta
- Builder initialization patch in Patches/Batch31_to_CharacterBatch32_Initialize.patch

The extension provides target-facing head movement, social gestures, movement-aware torso posture, bounded two-bone reach and a common interaction API for doors, shops, phones and interior objects.

Important recovery boundary: this branch does not contain the full LTA Unity game archive or Batches 32 through 36 from prior claims. This is only an additive source overlay based on the verified Batch 31 source. Unity compilation, Play Mode and APK build were not run.

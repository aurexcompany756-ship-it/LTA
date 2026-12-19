# LTA Character Batch40 — Injury & Impact Response

Batch40 adds a body-zone injury state and a separate hit-reaction layer:

- Six injury zones: Head, Torso, LeftArm, RightArm, LeftLeg and RightLeg.
- Independent injury severities with versioned PlayerPrefs JSON persistence and a stable per-character persistence ID.
- Optional gradual recovery while resting, plus per-zone and full healing APIs.
- Separate movement, sprint, grip and aim factors exposed for the existing gameplay controller to consume.
- Optional Animator float parameters for per-limb injury and capability factors; missing parameters are ignored.
- Asymmetric leg injuries feed the existing balance driver for a subtle limp/weight shift.
- Zone-aware damage responses can be sent directly or inferred from a world hit point using optional rig anchors.
- Smoothed local bone recoil, optional Animator triggers/audio, facial reaction and impact events.

The injury driver does not alter health or directly move the player. The game's existing health/damage and Player Motor systems remain the authority and decide how to consume the exposed factors.

This is a cumulative source overlay, not a full Unity project, production character asset pack or APK. Configure the per-zone rig anchors, Animator parameters and audio on the actual character prefab and validate them in Unity.

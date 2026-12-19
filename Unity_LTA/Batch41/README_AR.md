# LTA Character Batch41 — Injury-Adaptive Locomotion

Batch41 turns the injury state from a numeric gameplay modifier into a visible movement response:

- Asymmetric limp and gait offsets for left/right leg injuries.
- Protective shoulder and forearm posture for injured arms.
- A mild guarded head/torso posture for head or torso injuries.
- Offset strength is read live from the saved Batch40 injury severities, so it gradually fades during recovery.
- Gait pulse speed follows current movement velocity.
- The system layers local offsets over the active Animator pose and removes them when disabled.
- A reusable fixed-size target array avoids allocating a new array every frame for Android performance.
- Presentation can be disabled and re-enabled without permanently disabling its per-zone settings.

This is presentation only. It does not directly change health or player movement authority; the existing injury mobility factors remain available to gameplay.

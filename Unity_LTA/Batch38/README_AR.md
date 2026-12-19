# LTA Character Batch38 — Eye Focus & Speech Performance

Batch38 adds two linked face-performance systems on top of the cumulative character source from Batch32R through Batch37:

- Eye tracking for a Transform or world point, automatically forwarding the same focus target to the existing head-presence driver.
- Smooth pupil/optional eye-bone movement with bounded eye angles and small randomized micro-saccades.
- Optional eye rig overrides for imported models, with automatic discovery of the generated Batch31 pupil nodes.
- Speech visemes for A, E, I, O, U, M, F and L, using common BlendShape aliases.
- Dialogue/voice hooks through SetViseme, SetVisemeWeights and SetSpeechAmplitude.
- A reversible additive lower-lip fallback for simple rigs without usable mouth BlendShapes.

No automatic microphone/audio phoneme analyzer, final facial model or speech audio is included. A dialogue or voice layer supplies the viseme events/amplitude.

This remains a cumulative source overlay, not the full Unity project or an APK. Unity compilation and runtime validation remain required.

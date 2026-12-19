# LTA Character Batch33

Batch33 extends the recovered Batch32R character interaction layer with four optional Unity runtime components:

- `AurexCharacterFacialExpressionDriver`: facial expressions, automatic blinking, BlendShape discovery, and fallback brow/lip/eyelid movement.
- `AurexCharacterHairMotionDriver`: low-cost hair-bone secondary motion, driven by character movement, world wind input, weather wetness, and swimming state.
- `AurexCharacterCustomizationDriver`: body proportions, skin/hair/eye/outfit tint groups, selectable hair/facial-hair/outfit/accessory renderer groups, and versioned PlayerPrefs JSON save/load.
- `AurexCharacterAnimationSignalBridge`: safe optional Animator parameters for speed, vertical speed, grounded, sprint, swimming, crouching, interacting, and aiming.

The Batch31 `AurexCharacterDetailBuilder.Initialize` method is updated on this branch to initialize the Batch32R interaction systems and all four Batch33 components. Hair motion receives the existing `AurexPlayerMotor` and `AurexWeatherSystem` references, using the already-exposed swimming and wetness properties.

## Required project context

This is a source extension over the recovered Batch31 character source, not a complete Unity project. It does not contain the missing full Unity archive, all scenes, all world assets, imported character models, sounds, or a compiled APK.

Open the restored project with Unity 6000.7.0f1, allow scripts to import, resolve compile errors if any arise, wire optional renderer groups/hair bones/Animator parameters in the Inspector, and run Editor + Play Mode + Android device checks before treating this as runtime-verified.
# Batch38 integration notes

- The character Builder creates and initializes `AurexCharacterEyeFocusDriver` and `AurexCharacterSpeechVisemeDriver`.
- Use SetLookTarget for a Transform and SetLookPoint for a world position. Eye focus forwards the same target to AurexCharacterPresenceDriver so head and eyes move together.
- Micro-saccades can be disabled or tuned from Inspector.
- Map imported facial BlendShapes to names resembling viseme_aa, viseme_e, viseme_i, viseme_oh, viseme_ou, viseme_mbp, viseme_fv and viseme_l. Additional aliases can be added to AddChannel after the final character model is selected.
- Dialogue can call SetViseme for each mouth phoneme. If simultaneous viseme weights are provided, call SetVisemeWeights. An audio amplitude source can use SetSpeechAmplitude as a coarse fallback.
- SetSilence or SetTalking(false) releases the mouth toward its rest pose.
- Without open-mouth BlendShapes, the simple-rig fallback adds a reversible lower-lip offset and composes with the previous facial expression layer.
- No automatic phoneme recognition or audio analysis is bundled. The external dialogue/voice system supplies the signals.
- Unity Compile, Play Mode, APK and device checks have not been run.

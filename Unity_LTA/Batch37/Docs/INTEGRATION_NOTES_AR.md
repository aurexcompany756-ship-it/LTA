# Batch37 integration notes

- `AurexCharacterFootstepDriver` is initialized by the unified character builder with the character Animator, surface-response driver and existing player motor.
- Configure the profile array with surface, PhysicMaterial and/or fallback tag, AudioClips, volume and pitch jitter.
- Use either `automaticCadence` or Animator events `AnimationEventLeftFoot` / `AnimationEventRightFoot`. Do not enable both timing paths together or steps can repeat.
- An external movement controller can call `SetMovementState`; otherwise the driver samples CharacterController velocity or root movement.
- Swimming, loss of ground contact and speeds below the configured minimum suppress automatic footsteps.
- UnityEvents expose surface and left/right foot side. They can be connected to audio, NPC hearing/noise, or surface gameplay reactions.
- The surface profile may add dirt or wetness. This requires the surface-response component and compatible shader properties.
- The player motor must call `ReportLanding(verticalImpactSpeed)` on the transition from falling to grounded. This hook is separate so the existing motor's movement logic is not silently rewritten.
- Audio clips and PhysicMaterial/Tag authoring are project data and must be assigned in Inspector.
- Unity Compile, Play Mode, APK and device checks have not been run.

# Batch40 integration notes

- Builder adds InjuryMobilityDriver and DamageResponseDriver after Batch39 balance initialization, then passes both to MotionStateRouter.
- Keep a stable persistenceId per character. The default value is intended for a single player character; give NPCs unique IDs if saving them.
- The injury driver stores six independent severities. SetInjury/AddInjury/Heal APIs alter only the injury state; they do not change health or damage values.
- The Player Motor/Gameplay system may read CurrentMovementFactor, CurrentSprintFactor, CurrentGripFactor and CurrentAimFactor and decide how to apply them.
- Rest recovery is disabled until SetResting(true) is called by an authoritative gameplay state (safehouse, bed, rest action etc.).
- Assign the per-zone head/torso/arm/leg transforms to DamageResponseDriver for reliable recoil. Name-based discovery is only a fallback.
- ApplyDamage(zone, impulse, severity) uses a known zone. ApplyDamageAtPoint infers the closest configured zone anchor.
- Optional Animator triggers are HitReact and HardHit by default. Optional float parameters are configurable in InjuryMobilityDriver and are ignored if absent.
- Wire onDamage/onHardDamage events to sound, camera, NPC reactions or gameplay signals. Audio clips are optional and must be assigned in the prefab.
- Unity Compile, Play Mode, APK and device checks have not been run.

# LTA Character Batch37 — Ground Feel

Batch37 adds a ground-contact feedback layer on top of the cumulative character systems from Batch32R through Batch36:

- Surface profiles detected by PhysicMaterial or a configured tag: Default, Concrete, Asphalt, Grass, Gravel, Sand, Wood, Metal, Water, Snow and Mud.
- Per-surface audio clip collections with random variation, volume and pitch jitter.
- Automatic cadence based on horizontal movement speed and separate stride distances for walk, sprint and crouch.
- Optional Animator footstep events for rigs that already have authored foot timing.
- Grounded, speed and swimming gates to avoid footsteps while airborne, stationary or swimming.
- Surface/foot-side UnityEvents that remain useful even when no AudioClip is assigned.
- Optional dirt and wetness accumulation through the existing character surface-response component.
- Landing impact hook with soft/hard landing events, optional audio and a brief expression response.

The source overlay does not include WAV/AudioClip content or PhysicMaterial assets. Configure surface profiles on the character prefab in the restored full project.

This is a cumulative source overlay, not the full Unity project, world content or an APK. Unity compile, Play Mode and device checks remain necessary.

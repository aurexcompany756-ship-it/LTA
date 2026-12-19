# LTA Character Batch34

Batch34 adds two practical character systems on top of Batch32R and Batch33:

- Equipment socket driver for hand-held items, back/hip accessories, head props and custom anchors. Attachment snapshots preserve original parent, local/world transform, scale and active state for detach/restore.
- Optional Humanoid foot contact IK using Animator IK callbacks, bounded ground raycasts, slope filtering and smoothed foot alignment.

The Batch31 character builder was updated to install the equipment driver and initialize the foot driver on the same GameObject as the Animator.

This is a cumulative character source overlay, not a complete Unity project archive, scene pack or APK. The full historical Unity archive and world assets have not been recovered. Unity Compile, Play Mode and Android device tests remain required.

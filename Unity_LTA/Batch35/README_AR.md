# LTA Character Batch35

Batch35 adds a data-driven six-slot character loadout: Primary, Secondary, Back, LeftHip, RightHip and Utility. Item definitions use stable IDs and prefab references; players can equip, unequip and swap slot contents, then save or restore the loadout as versioned JSON in PlayerPrefs.

For two-handed items, the definition can provide a secondary-grip child path or fallback local anchor. The loadout driver asks the existing arm-reach driver to move the support hand to this anchor.

The item prefab catalog must be assigned on the character prefab or registered at runtime. This overlay contains the loadout system source, not actual weapon/tool/prop models. The branch remains a source extension, not a full Unity project or APK.

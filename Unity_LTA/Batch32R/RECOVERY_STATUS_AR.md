# Recovery status — LTA Batch 32R

Verified parent: unity-lta-batch31-character-detail
Parent commit: 0842edbe18cef0b228d1efe106c376f47e3d8076

This branch preserves the new Batch 32R C# sources and Unity .meta files directly in GitHub. The ZIP delivery is separate and is only a character source overlay, not a complete game project archive.

Validation from the local overlay:
- Python source-contract tests: 9 passed
- Four C# files: delimiter and preprocessor checks passed
- Patch syntax: git apply --numstat passed

Not run: Unity compilation, Play Mode, Android APK, real device test.
Batches 32–36 previously cited in conversation could not be recovered from current workspace or inspected GitHub branches. Do not represent this overlay as a rebuild of them.

# AUREX DRIVE — Batch 06 Source Overlay

This isolated folder contains the source overlay for AUREX DRIVE Batch 06. It is committed on branch `aurex-drive-batch-06`; the existing `main` branch is unchanged.

## Exact baseline required

Start from the AUREX DRIVE Batch 05 integrated project. Required baseline archive SHA-256:

`75baf7fafc4c759dc1b42b5fa0c630ae2eff0f2e1d980b504876e7c2c83b9cb3`

Extract its `AUREX_DRIVE_Unity_Project/` folder.

## Reassemble and apply the source overlay

The compressed patch is split into **19 Base64 text fragments** because the GitHub connection accepts UTF-8 text files only. Download `Batch_06_Source_Overlay.part00.b64` through `part18.b64` from this folder.

**Windows PowerShell / Command Prompt**
1. Put all 19 fragments in the same folder.
2. Run `copy /b Batch_06_Source_Overlay.part00.b64+Batch_06_Source_Overlay.part01.b64+Batch_06_Source_Overlay.part02.b64+Batch_06_Source_Overlay.part03.b64+Batch_06_Source_Overlay.part04.b64+Batch_06_Source_Overlay.part05.b64+Batch_06_Source_Overlay.part06.b64+Batch_06_Source_Overlay.part07.b64+Batch_06_Source_Overlay.part08.b64+Batch_06_Source_Overlay.part09.b64+Batch_06_Source_Overlay.part10.b64+Batch_06_Source_Overlay.part11.b64+Batch_06_Source_Overlay.part12.b64+Batch_06_Source_Overlay.part13.b64+Batch_06_Source_Overlay.part14.b64+Batch_06_Source_Overlay.part15.b64+Batch_06_Source_Overlay.part16.b64+Batch_06_Source_Overlay.part17.b64+Batch_06_Source_Overlay.part18.b64 Batch_06_Source_Overlay.xz.b64`.
3. Decode with `certutil -decode Batch_06_Source_Overlay.xz.b64 Batch_06_Source_Overlay.patch.xz`.
4. Decompress the XZ file using 7-Zip to produce `Batch_06_Source_Overlay.patch`.

**Linux / macOS / Termux**
1. Download all 19 fragments into one folder.
2. Run `cat Batch_06_Source_Overlay.part*.b64 | base64 -d > Batch_06_Source_Overlay.patch.xz`.
3. Run `xz -d -k Batch_06_Source_Overlay.patch.xz`.

Then, from inside the extracted `AUREX_DRIVE_Unity_Project` folder:

```bash
git apply --check /path/to/Batch_06_Source_Overlay.patch
git apply /path/to/Batch_06_Source_Overlay.patch
```

Open the project with Unity `6000.7.0f1`. The overlay is source-only; it does not itself run Unity or build an APK.

## Included functionality

- Rear-view cockpit mirror using one RenderTexture camera, cockpit-only rendering, low-tier fallback and explicit resource release.
- Cockpit speed, gear, tyre temperature, brake temperature and suspension-compression instruments.
- Compass/distance guidance to Speed Gate, Drift Pad, Highland Lookout and Service Bay; this is not turn-by-turn routing.
- Android-first adaptive render profiles and live traffic/mirror budget updates.
- Visual collision feedback for camera, seated driver and HUD.
- Keyboard N/Q and touch NAV/QUALITY controls.

## Verification

- Python source-contract tests: **289/289 PASS**; Batch 06 focused tests: **31/31 PASS**.
- C# structural scan: **98 files / 0 delimiter errors**.
- JSON/asmdef parse: **15/15 PASS**.
- Baseline comparison: **196 unchanged / 16 modified / 12 added / 0 deleted**.
- Unity compile, Play Mode, Android APK, Windows Player and physical-device validation: **NOT RUN**.

## Full integrated archive

The complete Batch 06 ZIP delivered separately includes the full project and rollback archives Batch 01–05. It is not uploaded as a binary GitHub release asset through this connection.

Integrated archive SHA-256:
`e76343bad52ececcf28215103456f6ee642b85ccda8e7a58f2ec2234b9f37f4b`

Compressed patch XZ SHA-256:
`1f8b14cd35c3bff51e3e7615eb42fba02f5073f1ded426269beb6bcc668709e5`

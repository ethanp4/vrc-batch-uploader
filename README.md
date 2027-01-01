# VRChat Batch Uploader

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Unity](https://img.shields.io/badge/Unity-2022.3%20LTS+-black.svg?logo=unity)](https://unity.com/)

<p align="center">
  <img src="https://github.com/user-attachments/assets/b48bcbd5-00d7-404f-a540-4be5faa6f543" width="800" alt="VRC Batch Uploader UI Preview">
</p>

**VRChat Batch Uploader** is a free Unity Editor plugin (UPM / VCC compatible) built for VRChat creators. It lets you add multiple **avatars** or **world scenes** to a queue for fully automated, unattended (AFK) batch uploading across both **PC (Windows)** and **Quest (Android)**.

## ✨ Changes from Upstream

Forked from [steinlogic/vrc-batch-uploader](https://github.com/steinlogic/vrc-batch-uploader) and packaged as a native Unity Package Manager (UPM) package with major multiplatform, world-publishing, UI, and performance upgrades:

- **🔓 Public / Private Switching (v1.9.0):** Each uploaded avatar row shows a `Public` / `Private` pill read from the VRChat API; click it to flip visibility (making public asks first). The `Visibility` toolbar menu switches every avatar currently shown (respecting search and filters) in one go. Uses `VRCApi.UpdateAvatarInfo`, the same call as the SDK's own visibility dropdown. Worlds show their status read-only, since they go public through Community Labs.
- **🌍 VRChat Worlds Support (v1.8.0):** Automatically adapts to whichever SDK (`com.vrchat.avatars` or `com.vrchat.worlds`) is installed via assembly `defineConstraints`. In World projects, `Scan Worlds` discovers `.unity` scenes under `Assets/` containing a `VRCSceneDescriptor` (direct or prefab), supports drag-and-drop scenes, builds PC + Quest with automatic Android/ASTC platform switching, fetches live `VRCApi.GetWorld` status, and stores queues per-project in `UserSettings/VRCBatchUploaderQueue.json`.

- **📱 Full Per-Platform PC & Quest Tracking:** Automatically detects VRChat SDK `PerPlatformOverrides` (Android overrides), batches all Windows builds first, switches to Android/ASTC for Quest builds, and switches back to Windows when finished. Tracks per-platform fingerprints and upload timestamps in `UserSettings/VRCBatchUploads.json`.
- **🏷️ Clickable Per-Platform Status Pills:** Every row displays color-coded platform pills (`Win ✓ / ↑ / ⟳ / ✗`, `Quest ✓ / ↑ / ⟳ / ✗`). Click any pill to build & upload just that single platform on demand without touching the rest of the queue.
- **☁️ Live VRChat Platform Status (`Live: Win, Quest`):** Queries `VRCAvatar.UnityPackages` directly via the `Check Live` toolbar button or per-row `↻` button to show what is actually published on VRChat's servers — persisted cleanly across Android ↔ Windows domain reloads.
- **⚡ Fast, Accurate Change Detection (`Only Changed`):** Two-level prefab fingerprint cache (`Library/VRCBatchUploaderFastCache.txt`) powered by Unity's native C++ `AssetDatabase.GetAssetDependencyHash` + `PrefabUtility.GetPropertyModifications` (~4–7 ms/avatar warm vs ~150 ms full scene walk), plus targeted `ObjectChangeEvents` invalidation (0 ms on window focus). Automatically ignores VRChat SDK internal build mutations (`unityVersion`, `animationHashSet`) and root transform/active state so building or selecting an avatar never triggers false positives.
- **🔎 Large-Queue Ergonomics:** Added a real-time **Search bar** (matches name, hierarchy path, Blueprint ID, online name, or platform), quick filter chips (`All`, `Changed`, `Multi`, `Failed`), a per-row **Single-Avatar Upload (`▶`)** button, and an **Open in VRChat SDK (`↗`)** button that selects the avatar directly in the VRChat SDK Control Panel Builder dropdown.
- **📦 UPM / Git URL Package:** Packaged with `package.json` and `.asmdef` so it installs cleanly via Unity Package Manager from Git without copying scripts into `Assets/Editor/`.

## ✨ Core Features

- **🚀 Truly Unattended (AFK):** Deeply integrated with the latest VRChat SDK to automatically intercept and bypass the SDK's copyright confirmation ("I Agree") and commercialization reminder modals so long queues never stall mid-run.
- **☁️ Online Data Sync:** Automatically fetches each avatar's real online name, thumbnail, and live platform availability when added to the queue, preventing accidental overwrites from mismatched local names.
- **🆔 Blueprint ID Safety:** Blocks duplicate Blueprint IDs in real time and supports one-click **Detach** right inside the panel to turn a reused avatar into a fresh upload.
- **👁️ Deep Scene Integration:** One-click sort by Hierarchy order, automatic exclusion of linked Quest override GameObjects during `Scan Scene` (so Quest rigs never overwrite Windows slots), and an optional "auto-hide scene object after successful upload" toggle.
- **🛡️ Pre-Flight Safety Checks:** Instantly catches `Missing Script` errors before building so the SDK never hangs mid-queue; supports one-click failure log copy and pinging the failed object in the Hierarchy.
- **📱 Remote Notifications:** Supports Discord, Feishu (Lark), or Slack webhook URLs to send a summary report (success/fail counts + total elapsed time) to your phone when the batch completes.
- **🌐 Multi-Language UI:** Built-in **English**, **简体中文**, **日本語**, and **한국어** UI with saved preferences.
- **⏱️ Per-Avatar Live Timers:** Shows each avatar's live upload duration in the queue and locks in the final time on completion.
- **🧹 Memory & Performance Optimization:** Forced GC sweeps, shader variant cache cleanup, and main-thread yielding between uploads to prevent slowdowns across large queues (60+ avatars).
- **⏳ Configurable Cooldown:** Customizable countdown buffer between uploads with a visual progress bar, safe cancel, and a **Start Now** skip button.
- **📦 Flexible Queue Management:** Drag-and-drop from the Hierarchy or Project (including inactive/hidden objects), or click **Scan Scene** to grab every `VRCAvatarDescriptor` automatically.
- **♻️ Automatic Retry:** Automatically resets the timer and retries up to 3 times on transient network failures (while safely aborting if skipped manually).
- **🔔 Completion Sound:** Optional audio chime when the queue finishes.

## 🛠 Requirements

- **Unity:** `2022.3 LTS` or newer (recommended: VCC default Unity version)
- **VRChat SDK:** `3.7.0+` (`com.vrchat.avatars` or `com.vrchat.worlds`, compatible with the UI Toolkit Control Panel)
- Supports both VRChat **Avatar** and **World** batch uploading.

## 📥 Installation

### Option 1: Unity Package Manager via Git URL (Recommended)
1. Open **Window → Package Manager** in Unity.
2. Click **`+` → Add package from git URL...**
3. Enter:
   ```
   https://github.com/ethanp4/vrc-batch-uploader.git
   ```
4. Wait for Unity to import and compile.

### Option 2: Local Package (Development / Testing)
1. Clone or download this repository.
2. Open **Window → Package Manager → `+` → Add package from disk...**
3. Select `package.json` from the repository root.

### Option 3: Manual Source Copy
1. Copy the `Editor/` folder contents into `Assets/Editor/VRCBatchUploader/` in your Unity project.
   *(Must be inside an `Editor` folder.)*

> **Note:** If you previously installed an older copy in `Assets/Editor/VRCBatchUploader/`, remove that folder before adding the UPM package to avoid duplicate class definitions.

Once compiled, **Tools → VRC Batch Uploader** will appear in Unity's top menu bar.

## 📖 Usage

1. **Open the panel:** Click **Tools → VRC Batch Uploader** (or press `Ctrl + Shift + U`).
2. **Add avatars:** Drag avatars from the Hierarchy or Project into the drop zone, or click **Scan Scene**.
3. **Filter & reorder:** Use the **Search bar** and filter chips (`All`, `Changed`, `Multi`, `Failed`), reorder rows with `▲` / `▼`, sort by Hierarchy, or bump an avatar to the top with `↑`.
4. **Configure settings:** Open **Settings** to toggle **Only Changed**, choose language, adjust cooldown countdown, configure a Discord/Slack/Feishu webhook, or toggle auto-hide and completion sound.
5. **Upload:**
   - Click **▶ Start Upload** to run the full queue (with automatic Windows → Android platform switching when Quest overrides are linked).
   - Or click a single row's **`▶`** button, or click an individual **`Win`** / **`Quest`** status pill to upload just that avatar/platform.
   - Click **`↗`** on any row to select that avatar directly in the VRChat SDK Builder.

## ⚠️ Copyright & Terms Warning (Important)

This plugin includes automatic acceptance of the VRChat SDK copyright confirmation dialog to support unattended uploading. By using this plugin, you acknowledge and agree that:

1. You own full rights to all avatars and assets you upload, or have obtained proper authorization from their original creators.
2. Your uploads fully comply with the [VRChat Terms of Service](https://hello.vrchat.com/legal) and Community Guidelines.
3. **Use at your own responsibility:** This plugin is solely an automation and queue-management utility. Neither the original author (`逻辑XR` / `steinlogic`) nor the fork maintainer is responsible for any account action, ban, or legal dispute resulting from unauthorized or policy-violating uploads.

If you do not have the legal right to upload a model, do not use this plugin to upload it.

## 📄 License & Attribution

- **Original Author:** [逻辑XR (steinlogic)](https://github.com/steinlogic/vrc-batch-uploader)
- **Fork Maintainer:** [ethanp4](https://github.com/ethanp4/vrc-batch-uploader)
- **License:** [MIT License](LICENSE) — free and open source. Issues and Pull Requests are welcome!

# VRC Batch Uploader

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Unity](https://img.shields.io/badge/Unity-2022.3%20LTS+-black.svg)](https://unity.com/)

A Unity Editor package (UPM / VCC compatible) for unattended **VRChat SDK 3.x** avatar batch uploading, built on top of [steinlogic/vrc-batch-uploader](https://github.com/steinlogic/vrc-batch-uploader) with major multiplatform, UI, and performance upgrades.

## Features

- **Per-Platform PC & Quest Tracking**
  - Detects VRChat SDK `PerPlatformOverrides` automatically and saves per-platform fingerprints + timestamps in `UserSettings/VRCBatchUploads.json`.
  - Clickable color-coded status pills on every row (`Win ✓ / ↑ / ⟳ / ✗`, `Quest ✓ / ↑ / ⟳ / ✗`) — click any pill to upload just that single platform without touching the rest of the queue.
  - **Live VRChat Status (`Live: Win, Quest`)** queried directly from `VRCAvatar.UnityPackages` via the `Check Live` toolbar button or per-row `↻` button, persisted across Android ↔ Windows domain reloads.
  - Automatic platform switching (batches all Windows uploads first, then switches to Android/ASTC, then returns to Windows).
- **Fast, Accurate Change Detection (`Only Changed`)**
  - Two-level prefab fingerprint cache (`Library/VRCBatchUploaderFastCache.txt`) powered by Unity's native C++ `AssetDatabase.GetAssetDependencyHash` + `PrefabUtility.GetPropertyModifications` (~4–7 ms/avatar warm vs ~150 ms full walk).
  - Targeted `ObjectChangeEvents` invalidation — editing one avatar in the scene re-checks only that avatar (0 ms on window focus).
  - Ignores VRChat SDK internal mutations (`unityVersion`, `animationHashSet`) and root transform/active state so opening or building an avatar never triggers false positives.
- **Large Queue Ergonomics**
  - Real-time **Search bar** (matches name, hierarchy path, Blueprint ID, online name, or platform) and quick filter chips (`All`, `Changed`, `Multi`, `Failed`).
  - **Single-Avatar Upload (`▶`)** and **Open in VRChat SDK (`↗`)** buttons on every row (selects the avatar directly in the VRChat SDK Control Panel Builder dropdown).
  - Drag-and-drop or `Scan Scene` (supports inactive avatars, automatically excludes linked Quest override objects so they never overwrite Windows slots).
  - Missing-script pre-check, duplicate Blueprint ID detection & one-click detach, automatic retry (up to 3×), inter-upload countdown, memory cleanup between builds, and Discord/Slack/Feishu webhook notifications.
  - Multi-language UI (`English` / `简体中文` / `日本語` / `한국어`).

## Requirements

- Unity `2022.3 LTS` or newer
- VRChat Avatars SDK `3.7.0+` (`com.vrchat.avatars`)

## Installation

### Option 1: Unity Package Manager (Git URL)
1. Open **Window → Package Manager** in Unity.
2. Click **`+` → Add package from git URL...**
3. Enter the repository URL: `https://github.com/ethanp4/vrc-batch-uploader.git`.

### Option 2: Local Package (Testing / Development)
1. Open **Window → Package Manager** in Unity.
2. Click **`+` → Add package from disk...**
3. Select `package.json` from this repository.

> **Note:** If you previously had a copy inside `Assets/Editor/VRCBatchUploader/`, remove it before installing the package to avoid duplicate class definitions.

## Usage

Open **Tools → VRC Batch Uploader** (`Ctrl + Shift + U`):
- Click **Scan Scene** (or drag avatars into the drop zone).
- Use **Only Changed** to skip avatars/platforms whose fingerprint hasn't changed since the last upload.
- Click **Start Upload** to run the queue, or use **`▶`** / individual **`Win`** / **`Quest`** pills to upload one avatar or platform on demand.
- Click **`↗`** on any row to select that avatar directly in the VRChat SDK Builder.

## License & Attribution

MIT License — see [LICENSE](LICENSE).  
Originally created by [steinlogic (逻辑XR)](https://github.com/steinlogic/vrc-batch-uploader); extended with per-platform tracking, live VRChat status, search/filtering, SDK quick-open, and fast dependency-hash change detection.

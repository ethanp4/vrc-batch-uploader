// VRCWorldBackend.cs
// VRChat Worlds SDK (com.vrchat.worlds) backend for VRC Batch Uploader.
// Only compiled when com.vrchat.worlds >= 3.7.0 is installed (via VRCBatchUploader.Worlds.Editor.asmdef).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDK3.Components;
using VRC.SDK3.Editor;
using VRC.SDKBase.Editor;
using VRC.SDKBase.Editor.Api;
using Object = UnityEngine.Object;

namespace VRCBatchUploader
{
    [InitializeOnLoad]
    public sealed class VRCWorldBackend : IVRCContentBackend
    {
        // Script GUID for VRCSceneDescriptor (used as fast pre-filter on .unity YAML files)
        private const string SceneDescriptorGuid = "661092b4961be7145bfbe56e1e62337b";
        private const int ThumbWidth  = 1600;
        private const int ThumbHeight = 1200;

        static VRCWorldBackend()
        {
            VRCContentBackend.Register(new VRCWorldBackend());
        }

        public bool IsWorlds => true;

        public bool CanAcceptDragObject(Object obj)
        {
            if (!(obj is SceneAsset)) return false;
            string path = AssetDatabase.GetAssetPath(obj);
            return !string.IsNullOrEmpty(path) && path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Scans Assets/ for .unity scenes that contain a VRCSceneDescriptor and adds any new ones to the queue.
        /// </summary>
        public List<UploadQueueItem> ScanItems(UploadQueue existingQueue)
        {
            var added = new List<UploadQueueItem>();
            var guids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            var paths = guids.Select(AssetDatabase.GUIDToAssetPath)
                             .Where(p => !string.IsNullOrEmpty(p) && p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                             .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                             .ToList();

            try
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    string scenePath = paths[i];
                    EditorUtility.DisplayProgressBar(L10n.WindowTitle, $"Scanning {Path.GetFileNameWithoutExtension(scenePath)}...", (float)i / Mathf.Max(1, paths.Count));

                    if (existingQueue != null && existingQueue.items.Any(it => it.isWorld && string.Equals(it.sceneAssetPath, scenePath, StringComparison.OrdinalIgnoreCase)))
                        continue;

                    if (!TryInspectSceneForWorld(scenePath, out string blueprintId))
                        continue;

                    var item = CreateWorldItem(scenePath, blueprintId);
                    existingQueue?.Add(item);
                    added.Add(item);

                    if (!string.IsNullOrEmpty(blueprintId))
                        VRCBatchUploadController.FetchOnlineDataAsync(item);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
            return added;
        }

        public UploadQueueItem TryCreateItemFromObject(Object obj, UploadQueue existingQueue)
        {
            if (!(obj is SceneAsset)) return null;
            string scenePath = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(scenePath) || !scenePath.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                return null;

            if (existingQueue != null && existingQueue.items.Any(i => i.isWorld && string.Equals(i.sceneAssetPath, scenePath, StringComparison.OrdinalIgnoreCase)))
            {
                Debug.Log(L10n.LogSkipAlreadyInQueue(Path.GetFileNameWithoutExtension(scenePath)));
                return null;
            }

            if (!TryInspectSceneForWorld(scenePath, out string blueprintId))
            {
                Debug.LogWarning(L10n.LogSkipNoDescriptor(Path.GetFileNameWithoutExtension(scenePath)));
                return null;
            }

            var item = CreateWorldItem(scenePath, blueprintId);
            existingQueue?.Add(item);
            if (!string.IsNullOrEmpty(blueprintId))
                VRCBatchUploadController.FetchOnlineDataAsync(item);
            return item;
        }

        private static UploadQueueItem CreateWorldItem(string scenePath, string blueprintId)
        {
            string name = Path.GetFileNameWithoutExtension(scenePath);
            var item = new UploadQueueItem
            {
                guid             = Guid.NewGuid().ToString("N"),
                isWorld          = true,
                sceneAssetPath   = scenePath,
                avatarObjectPath = scenePath,
                avatarId         = blueprintId ?? string.Empty,
                displayName      = name,
                thumbnailPath    = string.Empty,
                status           = UploadItemStatus.Pending
            };
            item.SetUpPlatforms(EditorUserBuildSettings.activeBuildTarget);
            return item;
        }

        public void CleanupRedundantItems(UploadQueue queue) { }

        public List<BuildTarget> DiscoverPlatforms(UploadQueueItem item, BuildTarget singlePlatform)
        {
            bool androidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);

            if (item != null && !item.worldPlatformsCustomized)
            {
                if (item.isOnlineDataFetched && item.onlinePlatforms != null && item.onlinePlatforms.Count > 0)
                {
                    // Auto-match what is already live on VRChat (so PC-only worlds stay PC-only unless toggled on!)
                    item.worldIncludeWindows = item.onlinePlatforms.Contains("Win") || !item.onlinePlatforms.Contains("Quest");
                    item.worldIncludeQuest   = androidSupported && item.onlinePlatforms.Contains("Quest");
                }
                else
                {
                    // New / unfetched world: honor VRChat World SDK's multiplatform selection if active, else Settings defaults
                    var sdkPlatforms = WorldBuilderSessionState.WorldPlatforms;
                    if (sdkPlatforms != null && sdkPlatforms.Count > 0)
                    {
                        item.worldIncludeWindows = sdkPlatforms.Contains(BuildTarget.StandaloneWindows64);
                        item.worldIncludeQuest   = androidSupported && sdkPlatforms.Contains(BuildTarget.Android);
                        if (!item.worldIncludeWindows && !item.worldIncludeQuest)
                            item.worldIncludeWindows = true;
                    }
                    else
                    {
                        item.worldIncludeWindows = VRCContentBackend.WorldUploadWindows;
                        item.worldIncludeQuest   = androidSupported && VRCContentBackend.WorldUploadQuest;
                    }
                }
            }

            var list = new List<BuildTarget>();
            bool includeWin   = item != null ? item.worldIncludeWindows : VRCContentBackend.WorldUploadWindows;
            bool includeQuest = androidSupported && (item != null ? item.worldIncludeQuest : VRCContentBackend.WorldUploadQuest);
            if (includeWin)   list.Add(BuildTarget.StandaloneWindows64);
            if (includeQuest) list.Add(BuildTarget.Android);
            if (list.Count == 0)
                list.Add(singlePlatform);
            return list;
        }

        public GameObject GetPlatformTargetObject(UploadQueueItem item, BuildTarget platform) => null;

        public List<(BuildTarget platform, GameObject target)> GetAllPlatformOverrides(UploadQueueItem item)
            => new List<(BuildTarget, GameObject)>();

        public bool PickUpBlueprintId(UploadQueueItem item)
        {
            if (item == null || !item.IsFirstUpload || string.IsNullOrEmpty(item.sceneAssetPath))
                return false;
            if (TryInspectSceneForWorld(item.sceneAssetPath, out string bid) && !string.IsNullOrEmpty(bid))
            {
                item.avatarId = bid;
                return true;
            }
            return false;
        }

        public void DetachBlueprintId(UploadQueueItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.sceneAssetPath)) return;
            item.avatarId = string.Empty;
            item.isOnlineDataFetched = false;
            item.onlineDisplayName   = null;

            bool alreadyOpen = IsSceneOpen(item.sceneAssetPath, out Scene openScene);
            Scene sc = alreadyOpen ? openScene : EditorSceneManager.OpenScene(item.sceneAssetPath, OpenSceneMode.Additive);
            try
            {
                var desc = FindSceneDescriptor(sc);
                var pm = desc != null ? (desc.GetComponent<PipelineManager>() ?? FindPipelineManager(sc)) : FindPipelineManager(sc);
                if (pm != null)
                {
                    pm.blueprintId = string.Empty;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(pm);
                    EditorUtility.SetDirty(pm);
                    EditorSceneManager.SaveScene(sc);
                }
            }
            finally
            {
                if (!alreadyOpen && sc.IsValid())
                    EditorSceneManager.CloseScene(sc, true);
            }
        }

        public void CaptureThumbnail(UploadQueueItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.sceneAssetPath)) return;
            if (!IsSceneOpen(item.sceneAssetPath, out Scene sc)) return;

            Camera srcCam = null;
            var desc = FindSceneDescriptor(sc);
            if (desc != null && desc.ReferenceCamera != null)
                srcCam = desc.ReferenceCamera.GetComponent<Camera>();
            if (srcCam == null)
            {
                foreach (var root in sc.GetRootGameObjects())
                {
                    srcCam = root.GetComponentInChildren<Camera>(false);
                    if (srcCam != null) break;
                }
            }

            GameObject tempCamGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            RenderTexture prevRt = RenderTexture.active;
            try
            {
                Camera cam = srcCam;
                if (cam == null)
                {
                    tempCamGo = new GameObject("_VRCBatchWorldThumbCam") { hideFlags = HideFlags.HideAndDontSave };
                    cam = tempCamGo.AddComponent<Camera>();
                    cam.enabled = false;
                    if (desc != null && desc.spawns != null && desc.spawns.Length > 0 && desc.spawns[0] != null)
                    {
                        var sp = desc.spawns[0];
                        cam.transform.SetPositionAndRotation(sp.position + Vector3.up * 1.6f, sp.rotation);
                    }
                    else
                    {
                        cam.transform.SetPositionAndRotation(new Vector3(0f, 1.6f, -4f), Quaternion.identity);
                    }
                }

                var prevTarget = cam.targetTexture;
                rt = RenderTexture.GetTemporary(ThumbWidth, ThumbHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prevTarget;

                RenderTexture.active = rt;
                tex = new Texture2D(ThumbWidth, ThumbHeight, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, ThumbWidth, ThumbHeight), 0, 0);
                tex.Apply();

                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "VRCBatchUploader"));
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, item.guid + ".png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                item.thumbnailPath = path;

                if (item.thumbnailPreview != null) Object.DestroyImmediate(item.thumbnailPreview);
                item.thumbnailPreview = null;
                item.LoadThumbnailPreview();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VRCBatchUploader] World thumbnail capture failed: {ex.Message}");
            }
            finally
            {
                RenderTexture.active = prevRt;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                if (tempCamGo != null) Object.DestroyImmediate(tempCamGo);
            }
        }

        public void PingItem(UploadQueueItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.sceneAssetPath)) return;
            var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(item.sceneAssetPath);
            if (asset != null) EditorGUIUtility.PingObject(asset);
        }

        public bool IsAffectedByRootTransform(UploadQueueItem item, HashSet<Transform> touchedRoots)
        {
            if (item == null || string.IsNullOrEmpty(item.sceneAssetPath)) return false;
            var active = SceneManager.GetActiveScene();
            return string.Equals(active.path, item.sceneAssetPath, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Build-target-independent world scene fingerprint using file hashes of the scene and its asset dependencies.
        /// (Avoids AssetDatabase.GetAssetDependencyHash because Unity varies that hash by active BuildTarget.)
        /// Marks hasUnsavedFiles = true if the scene or a native dependency asset has unsaved edits.
        /// </summary>
        public string ComputeWorldFingerprint(UploadQueueItem item, BuildTarget platform, out bool hasUnsavedFiles)
        {
            hasUnsavedFiles = false;
            if (item == null || string.IsNullOrEmpty(item.sceneAssetPath)) return string.Empty;
            string scenePath = item.sceneAssetPath;
            if (!File.Exists(FileUtil.GetPhysicalPath(scenePath))) return string.Empty;

            if (IsSceneOpen(scenePath, out Scene openScene) && openScene.isDirty)
                hasUnsavedFiles = true;

            var hash = new Hash128();
            hash.Append("WORLD_V2");
            hash.Append(platform.ToString());
            hash.Append(scenePath);

            var deps = AssetDatabase.GetDependencies(scenePath, true)
                .OrderBy(p => p, StringComparer.Ordinal);
            foreach (var dep in deps)
            {
                string ext = Path.GetExtension(dep).ToLowerInvariant();
                if (ext == ".cs" || ext == ".dll" || ext == ".asmdef") continue;
                hash.Append(dep);
                if (dep.StartsWith("Packages/", StringComparison.Ordinal))
                {
                    hash.Append(AvatarFingerprint.HashFilePublic(string.Join("/", dep.Split('/').Take(2)) + "/package.json"));
                    continue;
                }
                hash.Append(AvatarFingerprint.HashFilePublic(dep));
                hash.Append(AvatarFingerprint.HashFilePublic(dep + ".meta"));
                if (!hasUnsavedFiles && AssetDatabase.IsMainAssetAtPathLoaded(dep))
                {
                    var asset = AssetDatabase.LoadMainAssetAtPath(dep);
                    if (asset != null && AssetDatabase.IsNativeAsset(asset) && EditorUtility.IsDirty(asset))
                        hasUnsavedFiles = true;
                }
            }

            return hash.ToString();
        }

        public async Task<OnlineContentInfo?> FetchOnlineInfoAsync(string blueprintId, bool forceRefresh)
        {
            if (string.IsNullOrEmpty(blueprintId)) return null;
            var worldData = await VRCApi.GetWorld(blueprintId, forceRefresh: forceRefresh);
            var livePlatforms = new List<string>();
            if (worldData.UnityPackages != null)
            {
                foreach (var pkg in worldData.UnityPackages)
                {
                    string p = pkg.Platform?.ToLowerInvariant() ?? "";
                    string label = p == "standalonewindows" ? "Win"
                                 : p == "android"           ? "Quest"
                                 : p == "ios"               ? "iOS"
                                 : string.IsNullOrEmpty(p)  ? null : p;
                    if (label != null && !livePlatforms.Contains(label))
                        livePlatforms.Add(label);
                }
            }

            string thumbUrl = !string.IsNullOrEmpty(worldData.ThumbnailImageUrl)
                ? worldData.ThumbnailImageUrl
                : worldData.ImageUrl;

            return new OnlineContentInfo
            {
                DisplayName   = worldData.Name,
                LivePlatforms = livePlatforms,
                ThumbnailUrl  = thumbUrl,
                ReleaseStatus = worldData.ReleaseStatus
            };
        }

        // Worlds become public through Community Labs (SDK Builder "Publish"), not a plain status flip
        public bool CanChangeReleaseStatus => false;

        public Task<string> SetReleaseStatusAsync(string blueprintId, string releaseStatus, CancellationToken ct)
            => throw new NotSupportedException("World visibility is changed with Publish to Community Labs in the VRChat SDK.");

        public async Task OpenInVrcSdkAsync(UploadQueueItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.sceneAssetPath)) return;
            var active = SceneManager.GetActiveScene();
            if (!string.Equals(active.path, item.sceneAssetPath, StringComparison.OrdinalIgnoreCase))
            {
                if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    EditorSceneManager.OpenScene(item.sceneAssetPath, OpenSceneMode.Single);
                else
                    return;
            }
            PingItem(item);

            EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
            if (VRCSdkControlPanel.window != null)
                VRCSdkControlPanel.window.Focus();
            VRCUploadAutomator.SelectBuilderTab();
            await Task.Delay(100);
        }

        public async Task<bool> ExecuteUploadAsync(UploadQueueItem task, CancellationToken ct)
        {
            task.status    = UploadItemStatus.Building;
            task.lastError = "";
            if (string.IsNullOrEmpty(task.startedAt))
                task.startedAt = DateTime.Now.ToString("o");

            try
            {
                if (string.IsNullOrEmpty(task.sceneAssetPath) || !File.Exists(FileUtil.GetPhysicalPath(task.sceneAssetPath)))
                    throw new Exception($"World scene not found: {task.sceneAssetPath}");

                // ── 1. Open target world scene ───────────────────────────────
                var activeScene = SceneManager.GetActiveScene();
                if (!string.Equals(activeScene.path, task.sceneAssetPath, StringComparison.OrdinalIgnoreCase))
                {
                    if (activeScene.isDirty)
                        EditorSceneManager.SaveOpenScenes();
                    activeScene = EditorSceneManager.OpenScene(task.sceneAssetPath, OpenSceneMode.Single);
                    await Task.Delay(250, ct);
                }
                else if (activeScene.isDirty)
                {
                    EditorSceneManager.SaveScene(activeScene);
                }

                var descriptor = FindSceneDescriptor(activeScene);
                if (descriptor == null)
                    throw new Exception(L10n.ErrNoDescriptor);

                var pipeline = descriptor.GetComponent<PipelineManager>() ?? FindPipelineManager(activeScene);
                if (pipeline != null && !string.IsNullOrEmpty(pipeline.blueprintId) && string.IsNullOrEmpty(task.avatarId))
                    task.avatarId = pipeline.blueprintId;

                // ── 2. Obtain World Builder ──────────────────────────────────
                if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkWorldBuilderApi>(out var builderApi))
                {
                    EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
                    await Task.Delay(1000, ct);
                    if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkWorldBuilderApi>(out builderApi))
                        throw new Exception(L10n.ErrNoBuilder);
                }

                // ── 3. Fetch or create VRCWorld metadata ─────────────────────
                VRCWorld worldData = await FetchOrCreateWorldData(task);
                bool isFirstUpload = task.IsFirstUpload || string.IsNullOrEmpty(worldData.ID);
                if (isFirstUpload)
                {
                    if (string.IsNullOrWhiteSpace(task.displayName))
                        throw new Exception(L10n.ErrNoName);
                    if (string.IsNullOrEmpty(task.thumbnailPath) || !File.Exists(task.thumbnailPath))
                        CaptureThumbnail(task);
                }

                // ── 4. Hook progress events ──────────────────────────────────
                EventHandler<string> onBuildProgress = (_, __) => { task.status = UploadItemStatus.Building; };
                EventHandler<(string status, float percentage)> onUploadProgress = (_, args) =>
                {
                    task.status         = UploadItemStatus.Uploading;
                    task.uploadProgress = args.percentage / 100f;
                };

                builderApi.OnSdkBuildProgress  += onBuildProgress;
                builderApi.OnSdkUploadProgress += onUploadProgress;

                try
                {
                    // Pass null thumbnail when updating an existing world so VRChat keeps its existing thumbnail
                    string thumbPath = isFirstUpload && !string.IsNullOrEmpty(task.thumbnailPath)
                        ? task.thumbnailPath
                        : null;

                    // VRCSdkControlPanelWorldBuilder.CheckBlueprintChanges() polls every 1s while UiEnabled is true;
                    // on a brand-new world, BuildAndUpload assigns a fresh wrld_* ID before setting BuildState=Building,
                    // which causes CheckBlueprintChanges to think it's unowned and clear it mid-agreement unless UiEnabled=false!
                    var uiEnabledProp = builderApi.GetType().GetProperty("UiEnabled",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    bool hadUiEnabled = uiEnabledProp != null && uiEnabledProp.CanWrite;
                    if (hadUiEnabled) uiEnabledProp.SetValue(builderApi, false);

                    using (var modalCts = new CancellationTokenSource())
                    {
                        _ = VRCUploadAutomator.AutoAcceptModalAsync(modalCts.Token);
                        try
                        {
                            await builderApi.BuildAndUpload(worldData, thumbPath, ct);
                        }
                        finally
                        {
                            modalCts.Cancel();
                            if (hadUiEnabled) uiEnabledProp.SetValue(builderApi, true);
                            if (isFirstUpload && pipeline != null)
                            {
                                task.avatarId = pipeline.blueprintId ?? string.Empty;
                                if (!string.IsNullOrEmpty(task.avatarId))
                                {
                                    PrefabUtility.RecordPrefabInstancePropertyModifications(pipeline);
                                    EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                                }
                            }
                        }
                    }
                }
                finally
                {
                    builderApi.OnSdkBuildProgress  -= onBuildProgress;
                    builderApi.OnSdkUploadProgress -= onUploadProgress;
                }

                if (isFirstUpload) task.thumbnailPath = string.Empty;
                Debug.Log(L10n.UploadSuccessLog(task.displayName));
                return true;
            }
            catch (Exception ex)
            {
                return VRCUploadAutomator.HandleUploadException(task, ex);
            }
            finally
            {
                EditorUtility.UnloadUnusedAssetsImmediate();
                GC.Collect(0, GCCollectionMode.Optimized);
            }
        }

        private static async Task<VRCWorld> FetchOrCreateWorldData(UploadQueueItem task)
        {
            var worldData = new VRCWorld();
            if (!string.IsNullOrEmpty(task.avatarId))
            {
                try { worldData = await VRCApi.GetWorld(task.avatarId, forceRefresh: true); }
                catch (ApiErrorException) { worldData.ID = task.avatarId; }
            }

            if (task.IsFirstUpload || string.IsNullOrEmpty(worldData.Name))
                worldData.Name = task.displayName;
            else
                task.displayName = worldData.Name;

            if (string.IsNullOrEmpty(worldData.ReleaseStatus)) worldData.ReleaseStatus = "private";
            if (worldData.Capacity <= 0) worldData.Capacity = 16;

            string suffix = EditorPrefs.GetString("VRCBatchUploader_DescSuffix", string.Empty);
            if (!string.IsNullOrEmpty(suffix) && task.platformsUploaded == 0)
            {
                worldData.Description = string.IsNullOrEmpty(worldData.Description)
                    ? suffix
                    : worldData.Description + suffix;
                Debug.Log(L10n.LogDescSuffixApplied(task.displayName, suffix));
            }

            return worldData;
        }

        private static bool TryInspectSceneForWorld(string scenePath, out string blueprintId)
        {
            blueprintId = string.Empty;

            if (IsSceneOpen(scenePath, out Scene openScene))
            {
                var desc = FindSceneDescriptor(openScene);
                if (desc == null) return false;
                var pm = desc.GetComponent<PipelineManager>() ?? FindPipelineManager(openScene);
                if (pm != null) blueprintId = pm.blueprintId ?? string.Empty;
                return true;
            }

            // Fast pre-filter before opening scene additive: check for VRCSceneDescriptor GUID or VRCWorld prefab dependency
            if (!MightContainWorldDescriptor(scenePath))
                return false;

            Scene sc = default;
            try
            {
                sc = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                var desc = FindSceneDescriptor(sc);
                if (desc == null) return false;
                var pm = desc.GetComponent<PipelineManager>() ?? FindPipelineManager(sc);
                if (pm != null) blueprintId = pm.blueprintId ?? string.Empty;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (sc.IsValid())
                    EditorSceneManager.CloseScene(sc, true);
            }
        }

        private static bool MightContainWorldDescriptor(string scenePath)
        {
            try
            {
                // Check dependencies (catches VRCWorld prefab / prefab variants!)
                var deps = AssetDatabase.GetDependencies(scenePath, false);
                foreach (var d in deps)
                {
                    if (d.IndexOf("VRCWorld", StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
                // Check raw scene text for direct VRCSceneDescriptor script GUID or prefab reference
                string phys = FileUtil.GetPhysicalPath(scenePath);
                if (!File.Exists(phys)) return false;
                using (var sr = new StreamReader(phys))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (line.IndexOf(SceneDescriptorGuid, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            line.IndexOf("VRCWorld", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            line.IndexOf("VRCSceneDescriptor", StringComparison.OrdinalIgnoreCase) >= 0)
                            return true;
                    }
                }
            }
            catch { return true; }
            return false;
        }

        private static bool IsSceneOpen(string scenePath, out Scene scene)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    scene = s;
                    return true;
                }
            }
            scene = default;
            return false;
        }

        private static VRCSceneDescriptor FindSceneDescriptor(Scene sc)
        {
            if (!sc.IsValid()) return null;
            foreach (var root in sc.GetRootGameObjects())
            {
                var desc = root.GetComponentInChildren<VRCSceneDescriptor>(true);
                if (desc != null) return desc;
            }
            return null;
        }

        private static PipelineManager FindPipelineManager(Scene sc)
        {
            if (!sc.IsValid()) return null;
            foreach (var root in sc.GetRootGameObjects())
            {
                var pm = root.GetComponentInChildren<PipelineManager>(true);
                if (pm != null) return pm;
            }
            return null;
        }
    }
}

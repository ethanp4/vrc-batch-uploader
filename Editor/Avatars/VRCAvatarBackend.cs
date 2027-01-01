// VRCAvatarBackend.cs
// VRChat Avatars SDK (com.vrchat.avatars) backend for VRC Batch Uploader.
// Only compiled when com.vrchat.avatars >= 3.7.0 is installed (via VRCBatchUploader.Avatars.Editor.asmdef).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using VRC.Core;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3A.Editor;
using VRC.SDKBase.Editor;
using VRC.SDKBase.Editor.Api;
using Object = UnityEngine.Object;

namespace VRCBatchUploader
{
    [InitializeOnLoad]
    public sealed class VRCAvatarBackend : IVRCContentBackend
    {
        static VRCAvatarBackend()
        {
            VRCContentBackend.Register(new VRCAvatarBackend());
        }

        public bool IsWorlds => false;

        public bool CanAcceptDragObject(Object obj)
            => obj is GameObject go && go.GetComponent<VRCAvatarDescriptor>() != null;

        public List<UploadQueueItem> ScanItems(UploadQueue existingQueue)
        {
            var added = new List<UploadQueueItem>();
            CleanupRedundantItems(existingQueue);
            var all = Resources.FindObjectsOfTypeAll<VRCAvatarDescriptor>();
            foreach (var d in all)
            {
                if (EditorUtility.IsPersistent(d.gameObject)) continue;
                var item = TryCreateItemFromObject(d.gameObject, existingQueue);
                if (item != null) added.Add(item);
            }
            return added;
        }

        public UploadQueueItem TryCreateItemFromObject(Object obj, UploadQueue existingQueue)
        {
            if (!(obj is GameObject go)) return null;
            if (go.GetComponent<VRCAvatarDescriptor>() == null)
            {
                Debug.LogWarning(L10n.LogSkipNoDescriptor(go.name));
                return null;
            }
            string mainAvatar = MainAvatarOf(go);
            if (mainAvatar != null)
            {
                Debug.Log(L10n.LogSkipPlatformVersion(go.name, mainAvatar));
                return null;
            }
            string path = UploadQueueItem.GetHierarchyPath(go);
            if (existingQueue != null && existingQueue.items.Any(i => !i.isWorld && i.avatarObjectPath == path))
            {
                Debug.Log(L10n.LogSkipAlreadyInQueue(go.name));
                return null;
            }

            var (bid, name, thumb) = ReadAvatarInfo(go);
            var item = new UploadQueueItem(go, bid, name, thumb);
            item.LoadThumbnailPreview();
            if (item.IsFirstUpload) CaptureThumbnail(item);
            item.SetUpPlatforms(EditorUserBuildSettings.activeBuildTarget);
            existingQueue?.Add(item);

            if (!string.IsNullOrEmpty(bid))
                VRCBatchUploadController.FetchOnlineDataAsync(item);

            return item;
        }

        public void CleanupRedundantItems(UploadQueue queue)
        {
            if (queue == null) return;
            queue.items.RemoveAll(i => !i.isWorld && i.status == UploadItemStatus.Pending
                && i.TryResolveGameObject() && MainAvatarOf(i.avatarGameObject) != null);
            QueuePersistence.Save(queue);
        }

        public List<BuildTarget> DiscoverPlatforms(UploadQueueItem item, BuildTarget singlePlatform)
        {
            var discovered = new List<BuildTarget> { singlePlatform };
            if (item != null && item.TryResolveGameObject() && item.avatarGameObject != null)
            {
                var overrides = PerPlatformOverrides.GetPlatformOverrides(item.avatarGameObject);
                if (overrides != null && overrides.Exists(o => o.avatar != null))
                {
                    discovered = new List<BuildTarget> { BuildTarget.StandaloneWindows64 };
                    foreach (var platformOverride in overrides)
                        if (platformOverride.avatar != null && !discovered.Contains(platformOverride.platform))
                            discovered.Add(platformOverride.platform);
                }
            }
            return discovered;
        }

        public GameObject GetPlatformTargetObject(UploadQueueItem item, BuildTarget platform)
        {
            if (item == null || item.avatarGameObject == null) return null;
            var overrides = PerPlatformOverrides.GetPlatformOverrides(item.avatarGameObject);
            if (overrides != null)
            {
                var matched = overrides.FirstOrDefault(o => o.avatar != null && o.platform == platform);
                if (matched.avatar != null)
                    return matched.avatar.gameObject;
            }
            return item.avatarGameObject;
        }

        public List<(BuildTarget platform, GameObject target)> GetAllPlatformOverrides(UploadQueueItem item)
        {
            var list = new List<(BuildTarget, GameObject)>();
            if (item == null || item.avatarGameObject == null) return list;
            var overrides = PerPlatformOverrides.GetPlatformOverrides(item.avatarGameObject);
            if (overrides != null)
                foreach (var o in overrides)
                    if (o.avatar != null)
                        list.Add((o.platform, o.avatar.gameObject));
            return list;
        }

        public bool PickUpBlueprintId(UploadQueueItem item)
        {
            if (item == null || !item.IsFirstUpload || !item.TryResolveGameObject() || item.avatarGameObject == null)
                return false;
            var pipeline = item.avatarGameObject.GetComponent<PipelineManager>();
            if (pipeline == null || string.IsNullOrEmpty(pipeline.blueprintId)) return false;
            item.avatarId = pipeline.blueprintId;
            return true;
        }

        public void DetachBlueprintId(UploadQueueItem item)
        {
            if (item == null) return;
            item.avatarId = string.Empty;
            if (item.TryResolveGameObject() && item.avatarGameObject != null)
            {
                var pipeline = item.avatarGameObject.GetComponent<PipelineManager>();
                if (pipeline != null) pipeline.blueprintId = string.Empty;
            }
            item.isOnlineDataFetched = false;
            item.onlineDisplayName   = null;
        }

        public void CaptureThumbnail(UploadQueueItem item)
        {
            if (item == null || !item.TryResolveGameObject() || item.avatarGameObject == null) return;
            item.thumbnailPath = VRCAvatarThumbnail.Capture(item.avatarGameObject, item.guid);
            if (item.thumbnailPreview != null) Object.DestroyImmediate(item.thumbnailPreview);
            item.thumbnailPreview = null;
            item.LoadThumbnailPreview();
        }

        public void PingItem(UploadQueueItem item)
        {
            if (item != null && item.TryResolveGameObject() && item.avatarGameObject != null)
                EditorGUIUtility.PingObject(item.avatarGameObject);
        }

        public bool IsAffectedByRootTransform(UploadQueueItem item, HashSet<Transform> touchedRoots)
        {
            if (item == null || !item.TryResolveGameObject() || item.avatarGameObject == null) return false;
            if (touchedRoots.Contains(item.avatarGameObject.transform.root)) return true;
            var ov = PerPlatformOverrides.GetPlatformOverrides(item.avatarGameObject);
            return ov != null && ov.Exists(o => o.avatar != null && touchedRoots.Contains(o.avatar.transform.root));
        }

        public string ComputeWorldFingerprint(UploadQueueItem item, BuildTarget platform, out bool hasUnsavedFiles)
        {
            hasUnsavedFiles = false;
            return string.Empty;
        }

        public async Task<OnlineContentInfo?> FetchOnlineInfoAsync(string blueprintId, bool forceRefresh)
        {
            if (string.IsNullOrEmpty(blueprintId)) return null;
            var avatarData = await VRCApi.GetAvatar(blueprintId, forceRefresh: forceRefresh);
            var livePlatforms = new List<string>();
            if (avatarData.UnityPackages != null)
            {
                foreach (var pkg in avatarData.UnityPackages)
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

            string thumbUrl = null;
            var thumbProp = avatarData.GetType().GetProperty("ThumbnailImageUrl");
            if (thumbProp != null) thumbUrl = thumbProp.GetValue(avatarData) as string;
            if (string.IsNullOrEmpty(thumbUrl))
            {
                var imgProp = avatarData.GetType().GetProperty("ImageUrl");
                if (imgProp != null) thumbUrl = imgProp.GetValue(avatarData) as string;
            }

            return new OnlineContentInfo
            {
                DisplayName   = avatarData.Name,
                LivePlatforms = livePlatforms,
                ThumbnailUrl  = thumbUrl,
                ReleaseStatus = avatarData.ReleaseStatus
            };
        }

        public bool CanChangeReleaseStatus => true;

        public async Task<string> SetReleaseStatusAsync(string blueprintId, string releaseStatus, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(blueprintId)) throw new ArgumentException("No Blueprint ID", nameof(blueprintId));
            // Re-fetch so name/description/tags/styles are sent back unchanged (UpdateAvatarInfo PUTs all of them)
            var avatarData = await VRCApi.GetAvatar(blueprintId, forceRefresh: true, cancellationToken: ct);
            if (string.Equals(avatarData.ReleaseStatus, releaseStatus, StringComparison.OrdinalIgnoreCase))
                return avatarData.ReleaseStatus;
            avatarData.ReleaseStatus = releaseStatus;
            var updated = await VRCApi.UpdateAvatarInfo(blueprintId, avatarData, ct);
            return string.IsNullOrEmpty(updated.ReleaseStatus) ? releaseStatus : updated.ReleaseStatus;
        }

        public async Task OpenInVrcSdkAsync(UploadQueueItem item)
        {
            if (item == null || !item.TryResolveGameObject() || item.avatarGameObject == null) return;
            var go = item.avatarGameObject;
            var descriptor = go.GetComponent<VRC.SDKBase.VRC_AvatarDescriptor>();
            if (descriptor == null) return;

            bool wasInactive = !go.activeSelf;
            if (wasInactive) go.SetActive(true);
            EditorGUIUtility.PingObject(go);

            bool panelWasClosed = VRCSdkControlPanel.window == null;
            EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
            if (VRCSdkControlPanel.window != null)
                VRCSdkControlPanel.window.Focus();

            VRCUploadAutomator.SelectBuilderTab();

            if (panelWasClosed || wasInactive)
                await Task.Delay(250);

            if (VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out var builderApi)
                && builderApi is VRCSdkControlPanelAvatarBuilder builder)
            {
                var findAvatars = typeof(VRCSdkControlPanelAvatarBuilder).GetMethod("FindAvatars",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                findAvatars?.Invoke(builder, null);

                var avatarsField = typeof(VRCSdkControlPanelAvatarBuilder).GetField("_avatars",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var selectorField = typeof(VRCSdkControlPanelAvatarBuilder).GetField("_avatarSelector",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var avatars = avatarsField?.GetValue(builder) as VRC.SDKBase.VRC_AvatarDescriptor[];
                var selector = selectorField?.GetValue(builder);
                if (avatars != null && selector != null)
                {
                    var list = new List<VRC.SDKBase.VRC_AvatarDescriptor>(avatars);
                    int idx = list.IndexOf(descriptor);
                    if (idx >= 0)
                    {
                        var setAvatars = selector.GetType().GetMethod("SetAvatars",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                        setAvatars?.Invoke(selector, new object[] { list, idx });
                    }
                }

                VRCSdkControlPanelAvatarBuilder.SelectAvatar(descriptor);
            }
        }

        public async Task<bool> ExecuteUploadAsync(UploadQueueItem task, CancellationToken ct)
        {
            task.status    = UploadItemStatus.Building;
            task.lastError = "";
            if (string.IsNullOrEmpty(task.startedAt))
                task.startedAt = DateTime.Now.ToString("o");

            GameObject targetGo            = null;
            bool       isPrefabAsset       = false;
            GameObject overrideGo          = null;
            bool       overrideWasInactive = false;

            try
            {
                if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out var builderApi))
                {
                    EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
                    await Task.Delay(800, ct);
                    if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out builderApi))
                        throw new Exception(L10n.ErrNoBuilder);
                }
                var builder = (VRCSdkControlPanelAvatarBuilder)builderApi;

                if (!task.TryResolveGameObject() || task.avatarGameObject == null)
                    throw new Exception(L10n.ErrNoAvatarInScene);

                isPrefabAsset = PrefabUtility.IsPartOfPrefabAsset(task.avatarGameObject);
                targetGo = isPrefabAsset
                    ? PrefabUtility.InstantiatePrefab(task.avatarGameObject) as GameObject
                    : task.avatarGameObject;

                if (targetGo == null)
                    throw new Exception(L10n.ErrInstantiateFailed);

                if (targetGo.GetComponent<VRCAvatarDescriptor>() == null)
                    throw new Exception(L10n.ErrNoDescriptor);

                targetGo.SetActive(true);

                VRCAvatar avatarData = await FetchOrCreateAvatarData(task);

                bool isFirstUpload = task.IsFirstUpload || avatarData.PendingUpload;
                if (isFirstUpload)
                {
                    if (string.IsNullOrWhiteSpace(task.displayName))
                        throw new Exception(L10n.ErrNoName);
                    CaptureThumbnail(task);
                }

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
                    string thumbPath = string.IsNullOrEmpty(task.thumbnailPath) ? null : task.thumbnailPath;
                    using (var modalCts = new CancellationTokenSource())
                    {
                        _ = VRCUploadAutomator.AutoAcceptModalAsync(modalCts.Token);
                        try
                        {
                            var platformOverrides = PerPlatformOverrides.GetPlatformOverrides(targetGo);
                            if (platformOverrides != null)
                            {
                                var activeTarget = EditorUserBuildSettings.activeBuildTarget;
                                var matched = platformOverrides.FirstOrDefault(o => o.avatar != null && o.platform == activeTarget);
                                if (matched.avatar != null && !matched.avatar.gameObject.activeSelf)
                                {
                                    overrideGo = matched.avatar.gameObject;
                                    overrideWasInactive = true;
                                    overrideGo.SetActive(true);
                                }
                            }
                            await builder.BuildAndUpload(targetGo, platformOverrides, avatarData, thumbPath, ct);
                        }
                        finally
                        {
                            modalCts.Cancel();
                            if (isFirstUpload) KeepNewBlueprintId(task, targetGo, isPrefabAsset);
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
                if (overrideGo != null && overrideWasInactive)
                    overrideGo.SetActive(false);

                if (targetGo != null)
                {
                    if (isPrefabAsset) Object.DestroyImmediate(targetGo);
                    else               targetGo.SetActive(false);
                }

                EditorUtility.UnloadUnusedAssetsImmediate();
                GC.Collect(0, GCCollectionMode.Optimized);
            }
        }

        private static (string blueprintId, string name, string thumbPath) ReadAvatarInfo(GameObject go)
        {
            string blueprintId = string.Empty;
            string name        = go != null ? go.name : string.Empty;
            string thumbPath   = string.Empty;
            if (go == null) return (blueprintId, name, thumbPath);

            var pipeline = go.GetComponent<PipelineManager>();
            if (pipeline != null) blueprintId = pipeline.blueprintId ?? string.Empty;

            var descriptor = go.GetComponent<VRCAvatarDescriptor>();
            if (descriptor != null && !string.IsNullOrEmpty(descriptor.Name))
                name = descriptor.Name;

            if (pipeline != null && !string.IsNullOrEmpty(pipeline.blueprintId))
            {
                var cachePath = Path.Combine(
                    Application.temporaryCachePath, "Avatars", pipeline.blueprintId + "_thumbnail.png");
                if (File.Exists(cachePath)) thumbPath = cachePath;

                var assetThumb = Path.Combine(
                    Application.dataPath, "..", "Assets", pipeline.blueprintId + ".png");
                if (File.Exists(assetThumb)) thumbPath = Path.GetFullPath(assetThumb);
            }
            return (blueprintId, name, thumbPath);
        }

        private static string MainAvatarOf(GameObject go)
        {
            foreach (var descriptor in Resources.FindObjectsOfTypeAll<VRCAvatarDescriptor>())
            {
                if (descriptor.gameObject == go || EditorUtility.IsPersistent(descriptor.gameObject)) continue;
                var overrides = PerPlatformOverrides.GetPlatformOverrides(descriptor.gameObject);
                if (overrides != null && overrides.Exists(o => o.avatar != null && o.avatar.gameObject == go))
                    return descriptor.name;
            }
            return null;
        }

        private static void KeepNewBlueprintId(UploadQueueItem task, GameObject uploaded, bool isPrefabAsset)
        {
            var pipeline = uploaded.GetComponent<PipelineManager>();
            task.avatarId = pipeline != null ? (pipeline.blueprintId ?? string.Empty) : string.Empty;

            if (isPrefabAsset)
            {
                pipeline = task.avatarGameObject.GetComponent<PipelineManager>();
                if (pipeline != null)
                {
                    pipeline.blueprintId = task.avatarId;
                    EditorUtility.SetDirty(pipeline);
                    PrefabUtility.SavePrefabAsset(task.avatarGameObject.transform.root.gameObject);
                }
            }
            else if (pipeline != null)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(pipeline);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(uploaded.scene);
            }
        }

        private static async Task<VRCAvatar> FetchOrCreateAvatarData(UploadQueueItem task)
        {
            var avatarData = new VRCAvatar();
            if (!string.IsNullOrEmpty(task.avatarId))
            {
                try { avatarData = await VRCApi.GetAvatar(task.avatarId, forceRefresh: true); }
                catch (ApiErrorException) { avatarData.ID = task.avatarId; }
            }
            if (task.IsFirstUpload || avatarData.PendingUpload || string.IsNullOrEmpty(avatarData.Name))
                avatarData.Name = task.displayName;
            else
                task.displayName = avatarData.Name;
            if (string.IsNullOrEmpty(avatarData.ReleaseStatus)) avatarData.ReleaseStatus = "private";

            string suffix = EditorPrefs.GetString("VRCBatchUploader_DescSuffix", string.Empty);
            if (!string.IsNullOrEmpty(suffix) && task.platformsUploaded == 0)
            {
                avatarData.Description = string.IsNullOrEmpty(avatarData.Description)
                    ? suffix
                    : avatarData.Description + suffix;
                Debug.Log(L10n.LogDescSuffixApplied(task.displayName, suffix));
            }

            return avatarData;
        }
    }
}

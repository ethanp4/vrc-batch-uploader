// VRCUploadAutomator.cs
// Core upload executor
// v1.6.0 — Added auto-disable on success, multi-language support

using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEditor;

#if VRC_SDK_VRCSDK3
using VRC.Core;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3A.Editor;
using VRC.SDKBase.Editor;
using VRC.SDKBase.Editor.Api;
#endif

namespace VRCBatchUploader
{
    public static class VRCUploadAutomator
    {
        public static async Task<bool> ExecuteUploadAsync(UploadQueueItem task, CancellationToken ct = default)
        {
            task.status    = UploadItemStatus.Building;
            task.lastError = "";
            // startedAt is set by VRCBatchUploadController before calling here; only stamp it
            // ourselves when the Automator is used standalone (e.g. unit tests).
            if (string.IsNullOrEmpty(task.startedAt))
                task.startedAt = DateTime.Now.ToString("o");

            GameObject targetGo      = null;
            bool       isPrefabAsset = false;
            GameObject overrideGo    = null;
            bool       overrideWasInactive = false;

            try
            {
#if VRC_SDK_VRCSDK3
                // ── 1. Obtain Builder ────────────────────────────────────────
                if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out var builderApi))
                {
                    EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
                    await Task.Delay(800, ct);
                    if (!VRCSdkControlPanel.TryGetBuilder<IVRCSdkAvatarBuilderApi>(out builderApi))
                        throw new Exception(L10n.ErrNoBuilder);
                }
                var builder = (VRCSdkControlPanelAvatarBuilder)builderApi;

                // ── 2. Resolve GameObject ────────────────────────────────────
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

                // ── 3. Fetch or create avatar data ───────────────────────────
                VRCAvatar avatarData = await FetchOrCreateAvatarData(task);

                // A first upload needs a picture, also when an earlier try only got as far as reserving the ID
                bool isFirstUpload = task.IsFirstUpload || avatarData.PendingUpload;
                if (isFirstUpload)
                {
                    if (string.IsNullOrWhiteSpace(task.displayName))
                        throw new Exception(L10n.ErrNoName);
                    task.CaptureThumbnail();
                }

                // NOTE: Do NOT set Selection.activeGameObject here.
                // Changing the editor selection causes the VRC SDK Control Panel to
                // immediately re-validate the new selection, triggering a second build
                // pass *before* BuildAndUpload even runs — the primary cause of the
                // "duplicate compile" slowdown.  BuildAndUpload(go, …) receives the
                // target GameObject explicitly and does not require the editor selection
                // to match it.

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
                    // ── 5. Build + Upload ────────────────────────────────────
                    string thumbPath = string.IsNullOrEmpty(task.thumbnailPath) ? null : task.thumbnailPath;

                    // Launch background monitor to auto-accept all copyright/blocking modals
                    using (var modalCts = new CancellationTokenSource())
                    {
                        _ = AutoAcceptModalAsync(modalCts.Token);

                        try
                        {
                            // The overrides swap in the version made for the current platform, like the Quest one.
                            // Ensure the active platform's override GameObject is enabled during the build!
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
                            await builder.BuildAndUpload(targetGo, platformOverrides,
                                avatarData, thumbPath, ct);
                        }
                        finally
                        {
                            // Stop polling immediately regardless of success or failure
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

                // ── 6. Success ───────────────────────────────────────────────
                // finishedAt and uploadProgress are finalised by the Controller
                // (VRCBatchUploadController.UploadItem) after this method returns,
                // so we only log here — no need to stamp them twice.
                // Later uploads keep the picture VRChat has.
                if (isFirstUpload) task.thumbnailPath = string.Empty;
                Debug.Log(L10n.UploadSuccessLog(task.displayName));
                return true;
#else
                await SimulateUpload(task, ct);
                task.finishedAt = DateTime.Now.ToString("o");
                return true;
#endif
            }
            catch (OperationCanceledException)
            {
                task.lastError  = L10n.ErrCancelledMsg;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
#if VRC_SDK_VRCSDK3
            catch (ValidationException ve)
            {
                task.lastError  = L10n.ErrValidation + string.Join(" | ", ve.Errors);
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            catch (UploadException ue)
            {
                task.lastError  = L10n.ErrUploadPrefix + ue.Message;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            catch (BuildBlockedException bbe)
            {
                task.lastError  = L10n.ErrBuildBlocked + bbe.Message;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            catch (CopyrightOwnershipAgreementException)
            {
                task.lastError  = L10n.ErrCopyrightFailed;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
#endif
            catch (Exception ex)
            {
                task.lastError  = L10n.ErrSystem + ex.Message;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            finally
            {
                // ── Per-item teardown ───────────────────────────────────────
                // Destroy / deactivate the target GameObject *before* unloading
                // assets so Unity doesn't attempt to render a half-freed object.
                if (overrideGo != null && overrideWasInactive)
                    overrideGo.SetActive(false);

                if (targetGo != null)
                {
                    if (isPrefabAsset) GameObject.DestroyImmediate(targetGo);
                    else               targetGo.SetActive(false);
                }

                // UnloadUnusedAssetsImmediate queues asset unloads on the Unity
                // native side.  The subsequent GC pass ensures managed wrappers
                // (Texture2D, Mesh, etc.) are also collected immediately rather
                // than accumulating until the next spontaneous GC.  The bulk of
                // the inter-upload cleanup still happens in ProcessNextItem so
                // that the Controller controls the full sequence.
                EditorUtility.UnloadUnusedAssetsImmediate();
                GC.Collect(0, GCCollectionMode.Optimized);  // fast gen-0 sweep
            }
        }

        // =====================================================================
        // Auto-bypass copyright / commercialization dialogs
        // =====================================================================

        private static async Task AutoAcceptModalAsync(CancellationToken ct)
        {
            // 1. Attempt to pre-accept via reflection to prevent the window appearing
            BypassCopyrightByReflection();

            // 2. Poll the SDK panel for any modal buttons and click them
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(500, ct);

                try
                {
#if VRC_SDK_VRCSDK3
                    var sdkPanel = EditorWindow.GetWindow(typeof(VRCSdkControlPanel), false, null, false);
                    if (sdkPanel != null && sdkPanel.rootVisualElement != null)
                    {
                        var buttons = sdkPanel.rootVisualElement.Query<Button>().ToList();
                        foreach (var btn in buttons)
                        {
                            string t = btn.text?.Trim().ToLower() ?? "";
                            if (t == "okay" || t == "ok" || t == "confirm" || t == "i agree" ||
                                t == "accept" || t == "yes" || t == "確認" || t == "確定" ||
                                t == "同意" || t == "确认" || t == "确定")
                            {
                                // Verify this button is inside a modal container
                                bool isModalBtn = false;
                                var p = btn.parent;
                                while (p != null)
                                {
                                    string pName = p.name?.ToLower() ?? "";
                                    string pType = p.GetType().Name.ToLower();
                                    if (pName.Contains("modal") || pType.Contains("modal") ||
                                        pName.Contains("dialog"))
                                    { isModalBtn = true; break; }
                                    p = p.parent;
                                }

                                if (isModalBtn && btn.resolvedStyle.display != DisplayStyle.None)
                                {
                                    Debug.Log(L10n.AutoAcceptLog(btn.text));
                                    try
                                    {
                                        using (var evt = NavigationSubmitEvent.GetPooled())
                                        { evt.target = btn; btn.SendEvent(evt); }
                                    } catch { }
                                    try
                                    {
                                        using (var evt = ClickEvent.GetPooled())
                                        { evt.target = btn; btn.SendEvent(evt); }
                                    } catch { }
                                }
                            }
                        }
                    }
#endif
                }
                catch { /* Ignore transient polling errors */ }
            }
        }

        private static void BypassCopyrightByReflection()
        {
            try
            {
                Type type = null;
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    type = asm.GetType("VRC.SDKBase.VRCCopyrightAgreement");
                    if (type != null) break;
                }

                if (type != null)
                {
                    var fields = type.GetFields(
                        BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    foreach (var f in fields)
                    {
                        if (f.FieldType == typeof(string))
                        {
                            string key = f.GetValue(null) as string;
                            if (!string.IsNullOrEmpty(key) && key.ToLower().Contains("copyright"))
                                SessionState.SetBool(key, true);
                        }
                        else if (f.FieldType == typeof(bool))
                        {
                            f.SetValue(null, true);
                        }
                    }

                    var props = type.GetProperties(
                        BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                    foreach (var p in props)
                        if (p.PropertyType == typeof(bool) && p.CanWrite) p.SetValue(null, true);
                }

                // Hard-coded fallback keys
                SessionState.SetBool("VRCSDK_CopyrightAgreementAccepted", true);
                SessionState.SetBool("VRC.SDKBase.VRCCopyrightAgreement", true);
                SessionState.SetBool("VRC_CopyrightAgreement", true);
            }
            catch { /* Reflection failure is fine — UI click fallback handles it */ }
        }

#if VRC_SDK_VRCSDK3
        /// <summary>
        /// The SDK puts a new avatar's ID on the uploaded GameObject. Also stores it in the queue, so a retry carries on
        /// with the same avatar, and on the prefab if that was uploaded, since its scene copy is deleted.
        /// If the build failed the SDK has already removed the ID again, then this clears it here too.
        /// </summary>
        private static void KeepNewBlueprintId(UploadQueueItem task, GameObject uploaded, bool isPrefabAsset)
        {
            var pipeline = uploaded.GetComponent<PipelineManager>();
            task.avatarId = pipeline.blueprintId ?? string.Empty;

            if (isPrefabAsset)
            {
                pipeline = task.avatarGameObject.GetComponent<PipelineManager>();
                pipeline.blueprintId = task.avatarId;
                EditorUtility.SetDirty(pipeline);
                PrefabUtility.SavePrefabAsset(task.avatarGameObject.transform.root.gameObject);
            }
            else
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
            // Only new avatars are named here. The queue shows the object's name until the online one is fetched, using
            // that would rename the avatar.
            if (task.IsFirstUpload || avatarData.PendingUpload || string.IsNullOrEmpty(avatarData.Name))
                avatarData.Name = task.displayName;
            else
                task.displayName = avatarData.Name;
            if (string.IsNullOrEmpty(avatarData.ReleaseStatus)) avatarData.ReleaseStatus = "private";

            // ── Auto-Description Versioning ──────────────────────────────────
            // Append the user-configured suffix (empty = no-op), once for all platforms.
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
#endif

        private static async Task SimulateUpload(UploadQueueItem task, CancellationToken ct)
        {
            /* Stub — preserves original no-op behaviour */
            await Task.CompletedTask;
        }
    }
}

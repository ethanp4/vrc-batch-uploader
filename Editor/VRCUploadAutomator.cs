// VRCUploadAutomator.cs
// Shared upload helpers & backend dispatcher for Avatars and Worlds.

using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

#if VRC_SDK_VRCSDK3
using VRC.SDKBase.Editor;
using VRC.SDKBase.Editor.Api;
#endif

namespace VRCBatchUploader
{
    public static class VRCUploadAutomator
    {
        public static async Task<bool> ExecuteUploadAsync(UploadQueueItem task, CancellationToken ct = default)
        {
            if (VRCContentBackend.Current != null)
                return await VRCContentBackend.Current.ExecuteUploadAsync(task, ct);

            task.status     = UploadItemStatus.Building;
            task.lastError  = "";
            if (string.IsNullOrEmpty(task.startedAt))
                task.startedAt = DateTime.Now.ToString("o");
            await Task.CompletedTask;
            task.finishedAt = DateTime.Now.ToString("o");
            return true;
        }

        public static bool HandleUploadException(UploadQueueItem task, Exception ex)
        {
            if (ex is OperationCanceledException)
            {
                task.lastError  = L10n.ErrCancelledMsg;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
#if VRC_SDK_VRCSDK3
            if (ex is ValidationException ve)
            {
                task.lastError  = L10n.ErrValidation + string.Join(" | ", ve.Errors);
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            if (ex is UploadException ue)
            {
                task.lastError  = L10n.ErrUploadPrefix + ue.Message;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            if (ex is BuildBlockedException bbe)
            {
                task.lastError  = L10n.ErrBuildBlocked + bbe.Message;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
            if (ex is CopyrightOwnershipAgreementException)
            {
                task.lastError  = L10n.ErrCopyrightFailed;
                task.finishedAt = DateTime.Now.ToString("o");
                return false;
            }
#endif
            task.lastError  = L10n.ErrSystem + ex.Message;
            task.finishedAt = DateTime.Now.ToString("o");
            return false;
        }

        public static void SelectBuilderTab()
        {
#if VRC_SDK_VRCSDK3
            if (VRCSdkControlPanel.window == null) return;
            var selectTab = typeof(VRCSdkControlPanel).GetMethod("SelectTab",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var panelTabEnum = typeof(VRCSdkControlPanel).GetNestedType("PanelTab",
                BindingFlags.NonPublic | BindingFlags.Public);
            if (selectTab != null && panelTabEnum != null)
            {
                var builderTab = Enum.Parse(panelTabEnum, "Builder");
                selectTab.Invoke(VRCSdkControlPanel.window, new[] { builderTab });
            }
#endif
        }

        // =====================================================================
        // Auto-bypass copyright / commercialization dialogs
        // =====================================================================

        public static async Task AutoAcceptModalAsync(CancellationToken ct)
        {
            BypassCopyrightByReflection();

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

                SessionState.SetBool("VRCSDK_CopyrightAgreementAccepted", true);
                SessionState.SetBool("VRC.SDKBase.VRCCopyrightAgreement", true);
                SessionState.SetBool("VRC_CopyrightAgreement", true);
            }
            catch { }
        }
    }
}

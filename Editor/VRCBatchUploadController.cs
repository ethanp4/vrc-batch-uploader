// VRCBatchUploadController.cs
// Core upload controller — bridges the queue with the VRChat SDK builder
// Compatible with VRChat SDK 3.x (3.7.1+) and Unity 2022.3 LTS+
// v1.6.0 — Auto-disable, Missing Script check, Webhook, online fetch

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;

#if VRC_SDK_VRCSDK3
using VRC.SDKBase.Editor;
#endif

namespace VRCBatchUploader
{
    /// <summary>
    /// Drives the sequential upload pipeline.
    /// One upload is active at a time; the controller advances the queue
    /// automatically as each item finishes.
    /// </summary>
    public class VRCBatchUploadController
    {
        // ── Singleton ─────────────────────────────────────────────────────────
        private static VRCBatchUploadController _instance;
        public  static VRCBatchUploadController Instance => _instance ??= new VRCBatchUploadController();

        // ── State ─────────────────────────────────────────────────────────────
        public  UploadQueue  Queue   { get; private set; }
        public  UploadLogger Logger  { get; private set; } = new UploadLogger();
        private CancellationTokenSource _cts;

        /// Fired whenever queue or item state changes (drives UI repaint)
        public event Action OnStateChanged;

        // ── Retry delay (seconds) ─────────────────────────────────────────────
        private const float RetryDelaySeconds = 5f;

        // ── Inter-upload countdown ─────────────────────────────────────────────
        private const string PrefsKey_Countdown = "VRCBatchUploader_CountdownSec";
        
        /// <summary>Duration of the between-upload pause the user can interact with.</summary>
        public int CountdownTotalSeconds
        {
            get => EditorPrefs.GetInt(PrefsKey_Countdown, 5);
            set => EditorPrefs.SetInt(PrefsKey_Countdown, Mathf.Max(0, value));
        }

        /// <summary>True while the countdown is actively ticking between two uploads.</summary>
        public bool IsCountingDown     { get; private set; }

        /// <summary>Seconds remaining in the current inter-upload countdown (0 when idle).</summary>
        public int  CountdownRemaining { get; private set; }

        // Separate CTS so "Skip" only cancels the delay, not the whole queue.
        private CancellationTokenSource _countdownSkipCts;

        // No countdown before the very first item of each run.
        private bool _isFirstItem = true;

        // ── Audio feedback ────────────────────────────────────────────────────
        private const string PrefsKey_Audio = "VRCBatchUploader_AudioEnabled";
        public bool AudioFeedbackEnabled
        {
            get => EditorPrefs.GetBool(PrefsKey_Audio, true);
            set => EditorPrefs.SetBool(PrefsKey_Audio, value);
        }

        // ── Auto-Description Versioning ───────────────────────────────────────
        private const string PrefsKey_DescSuffix = "VRCBatchUploader_DescSuffix";
        /// <summary>Text appended to each avatar's Description before upload. Empty = no-op.</summary>
        public string DescriptionSuffix
        {
            get => EditorPrefs.GetString(PrefsKey_DescSuffix, string.Empty);
            set => EditorPrefs.SetString(PrefsKey_DescSuffix, value ?? string.Empty);
        }

        // ── v1.6.0: Auto-disable scene object on success ────────────────────
        private const string PrefsKey_AutoDisable = "VRCBatchUploader_AutoDisableOnSuccess";
        public bool AutoDisableOnSuccess
        {
            get => EditorPrefs.GetBool(PrefsKey_AutoDisable, false);
            set => EditorPrefs.SetBool(PrefsKey_AutoDisable, value);
        }

        // ── Leave out avatars that are the same as when they were last uploaded ──
        private const string PrefsKey_OnlyChanged = "VRCBatchUploader_OnlyChanged";
        public bool OnlyUploadChanged
        {
            get => EditorPrefs.GetBool(PrefsKey_OnlyChanged, true);
            set => EditorPrefs.SetBool(PrefsKey_OnlyChanged, value);
        }

        // ── v1.6.0: Webhook push notification ───────────────────────────────
        private const string PrefsKey_WebhookUrl = "VRCBatchUploader_WebhookUrl";
        public string WebhookUrl
        {
            get => EditorPrefs.GetString(PrefsKey_WebhookUrl, string.Empty);
            set => EditorPrefs.SetString(PrefsKey_WebhookUrl, value ?? string.Empty);
        }

        // ── Session statistics ────────────────────────────────────────────────
        private DateTime _sessionStartTime;
        private int      _sessionSuccessCount;
        private int      _sessionFailedCount;
        private int      _sessionSkippedCount;

        /// <summary>Summary of the most-recently-completed (or stopped) upload session.</summary>
        public SessionSummary LastSessionSummary { get; private set; }

        // ── Platform switching ────────────────────────────────────────────────
        private const string SessionKey_StartPlatform = "VRCBatchUploader_StartPlatform";
        private const string SessionKey_Switch        = "VRCBatchUploader_PlatformSwitch";
        private const double SwitchTimeoutSeconds     = 120;
        private const double LoginTimeoutSeconds      = 120;
        private const double ScriptErrorSeconds       = 10;

        /// <summary>When non-empty, only the queue item with this guid is uploaded (other items stay untouched).</summary>
        private string _singleItemGuid;
        public  string SingleItemGuid => _singleItemGuid;
        private bool        _hasSinglePlatformFilter;
        private BuildTarget _singlePlatformFilter;

        /// <summary>The platform being switched to, null when no switch is going on.</summary>
        public BuildTarget? SwitchingTo { get; private set; }

        /// <summary>The platform the queue was started on. The editor goes back to it at the end.</summary>
        private static BuildTarget StartPlatform
            => (BuildTarget)SessionState.GetInt(SessionKey_StartPlatform, (int)EditorUserBuildSettings.activeBuildTarget);

        /// <summary>What the queue needs to carry on after the switch, which reloads all scripts.</summary>
        [Serializable]
        private class PlatformSwitch
        {
            public BuildTarget target;
            public bool   isRunning;
            public bool   isPaused;
            public string sessionStart;
            public int    successCount;
            public int    failedCount;
            public int    skippedCount;
            public string singleItemGuid;
            public bool        hasSinglePlatformFilter;
            public BuildTarget singlePlatformFilter;
            public List<string> pendingLiveRefreshGuids;
            public List<UploadLogEntry> log;
        }

        private List<string> _pendingLiveRefreshGuids = new List<string>();

        private VRCBatchUploadController()
        {
            Queue = QueuePersistence.Load();
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Public Controls
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>Start processing the queue from the first pending item.</summary>
        public async Task StartQueue()
        {
            if (Queue.IsRunning || SwitchingTo != null) return;

            _singleItemGuid          = null;
            _hasSinglePlatformFilter = false;
            Queue.IsRunning = true;
            Queue.IsPaused  = false;
            _cts = new CancellationTokenSource();
            _isFirstItem = true;   // no countdown before the very first upload

            // Reset session statistics
            _sessionStartTime    = DateTime.Now;
            _sessionSuccessCount = 0;
            _sessionFailedCount  = 0;
            _sessionSkippedCount = 0;
            _pendingLiveRefreshGuids.Clear();
            LastSessionSummary   = default;

            SessionState.SetInt(SessionKey_StartPlatform, (int)EditorUserBuildSettings.activeBuildTarget);

            // ── v1.6.0: Pre-check for Missing Scripts ────────────────────────
            int preCheckFailed = 0;
            foreach (var item in Queue.items)
            {
                if (item.status != UploadItemStatus.Pending) continue;
                item.TryResolveGameObject();
                if (item.HasMissingScripts())
                {
                    item.status    = UploadItemStatus.Failed;
                    item.lastError = L10n.ErrMissingScript;
                    Logger.Log(item, L10n.ErrMissingScript);
                    Debug.LogWarning(L10n.LogMissingScriptSkipped(item.displayName));
                    _sessionFailedCount++;
                    preCheckFailed++;
                }
            }
            if (preCheckFailed > 0)
            {
                int preCheckPassed = Queue.PendingItems().Count;
                Debug.Log(L10n.LogPreCheckResults(preCheckPassed, preCheckFailed));
                QueuePersistence.Save(Queue);
            }

            NotifyStateChanged();
            await ProcessNextItem();
        }

        /// <summary>
        /// Uploads just one specific avatar (optionally scoped to a single platform) without disturbing the rest of the queue.
        /// </summary>
        public async Task StartSingleItem(UploadQueueItem item, BuildTarget? onlyPlatform = null)
        {
            if (item == null || Queue.IsRunning || SwitchingTo != null) return;

            if (!item.TryResolveGameObject() || (!item.isWorld && item.avatarGameObject == null))
            {
                item.status    = UploadItemStatus.Failed;
                item.lastError = L10n.ErrNoAvatarInController;
                QueuePersistence.Save(Queue);
                NotifyStateChanged();
                return;
            }
            if (item.HasMissingScripts())
            {
                item.status    = UploadItemStatus.Failed;
                item.lastError = L10n.ErrMissingScript;
                QueuePersistence.Save(Queue);
                NotifyStateChanged();
                return;
            }

            item.status            = UploadItemStatus.Pending;
            item.retryCount        = 0;
            item.lastError         = null;
            item.uploadProgress    = 0f;
            item.isUnchanged       = false;
            item.EnsurePlatformList(EditorUserBuildSettings.activeBuildTarget);
            item.failedPlatforms   = new List<BuildTarget>();

            if (onlyPlatform.HasValue)
            {
                // Keep item.platforms intact! Only mark the other platforms as pre-skipped for this single-platform run.
                item.uploadedPlatforms = item.platforms.FindAll(p => p != onlyPlatform.Value);
                _hasSinglePlatformFilter = true;
                _singlePlatformFilter    = onlyPlatform.Value;
            }
            else
            {
                item.uploadedPlatforms = new List<BuildTarget>();
                _hasSinglePlatformFilter = false;
            }
            item.platformsUploaded = item.uploadedPlatforms.Count;

            _singleItemGuid = item.guid;
            Queue.IsRunning = true;
            Queue.IsPaused  = false;
            _cts            = new CancellationTokenSource();
            _isFirstItem    = true;

            _sessionStartTime    = DateTime.Now;
            _sessionSuccessCount = 0;
            _sessionFailedCount  = 0;
            _sessionSkippedCount = 0;
            _pendingLiveRefreshGuids.Clear();
            LastSessionSummary   = default;

            SessionState.SetInt(SessionKey_StartPlatform, (int)EditorUserBuildSettings.activeBuildTarget);
            QueuePersistence.Save(Queue);
            NotifyStateChanged();
            await ProcessNextItem();
        }

        /// <summary>Pause after the current item completes.</summary>
        public void PauseQueue()
        {
            Queue.IsPaused = true;
            if (SwitchingTo != null) SavePlatformSwitch();
            NotifyStateChanged();
        }

        /// <summary>Resume a paused queue.</summary>
        public async Task ResumeQueue()
        {
            if (!Queue.IsRunning || !Queue.IsPaused) return;
            Queue.IsPaused = false;
            NotifyStateChanged();
            // the queue carries on by itself after the switch
            if (SwitchingTo != null) { SavePlatformSwitch(); return; }
            await ProcessNextItem();
        }

        /// <summary>Stop queue and cancel any in-progress upload or countdown.</summary>
        public void StopQueue()
        {
            // an upload or countdown that is being cancelled finishes the queue itself
            bool isWorking = Queue.ActiveItem != null || IsCountingDown;

            _cts?.Cancel();
            _countdownSkipCts?.Cancel();   // abort any active inter-upload countdown
            Queue.IsRunning = false;
            Queue.IsPaused  = false;

            // Revert any "Building/Uploading" item back to Pending
            foreach (var item in Queue.items)
                if (item.IsActive)
                {
                    item.status         = UploadItemStatus.Pending;
                    item.activePlatform = null;
                }

            _singleItemGuid          = null;
            _hasSinglePlatformFilter = false;
            QueuePersistence.Save(Queue);
            NotifyStateChanged();

            if (SwitchingTo != null)
                SavePlatformSwitch();
            else if (!isWorking && EditorUserBuildSettings.activeBuildTarget != StartPlatform)
                FinishQueue();
        }

        /// <summary>
        /// Skip the current inter-upload countdown and start the next item immediately.
        /// Has no effect if no countdown is in progress.
        /// </summary>
        public void SkipCountdown() => _countdownSkipCts?.Cancel();

        /// <summary>Cancel the upload for the currently active item only.</summary>
        public void CancelCurrentItem()
        {
            _cts?.Cancel();
            _cts = new CancellationTokenSource(); // new token for the next item

            var active = Queue.ActiveItem;
            if (active != null)
            {
                active.status    = UploadItemStatus.Skipped;
                active.lastError = L10n.LogUserCancelledLabel;
                Logger.Log(active, L10n.LogUserCancelled);
            }
            QueuePersistence.Save(Queue);
            NotifyStateChanged();
            // The cancelled upload starts the next item once it has stopped. Starting it here as well would run two at once.
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Internal Pipeline
        // ═══════════════════════════════════════════════════════════════════════

        private List<UploadQueueItem> GetScopedPendingItems()
        {
            var pending = Queue.PendingItems();
            if (!string.IsNullOrEmpty(_singleItemGuid))
                pending = pending.FindAll(i => i.guid == _singleItemGuid);
            return pending;
        }

        private async Task ProcessNextItem()
        {
            if (_cts == null || _cts.IsCancellationRequested) { FinishQueue(); return; }
            if (Queue.IsPaused) return;

            var pending = GetScopedPendingItems();
            if (pending.Count == 0) { FinishQueue(); return; }

            // ── Inter-upload countdown ──────────────────────────────────────
            // Give the user a 5-second window to reorder, skip, or adjust the
            // queue before the next build starts.  We skip this on the very
            // first item so the queue starts immediately after pressing Start.
            if (!_isFirstItem)
            {
                await RunInterUploadCountdown();

                // Re-check: user may have stopped/paused during the countdown.
                if (_cts == null || _cts.IsCancellationRequested) { FinishQueue(); return; }
                if (Queue.IsPaused) return;
                pending = GetScopedPendingItems();
                if (pending.Count == 0) { FinishQueue(); return; }
            }

            // ── Inter-upload cleanup ────────────────────────────────────────
            // Flush the managed heap and shader-variant caches accumulated by
            // the previous build so they don't bleed into the next one.
            await Task.Yield();
            EditorUtility.UnloadUnusedAssetsImmediate();
            AssetDatabase.ReleaseCachedFileHandles();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            await Task.Yield();

            _isFirstItem = false;

            foreach (var pendingItem in pending)
                if (string.IsNullOrEmpty(_singleItemGuid))
                    pendingItem.SetUpPlatforms(StartPlatform);

            // Everything for the current platform goes first, so the editor switches as few times as possible
            var activeTarget = EditorUserBuildSettings.activeBuildTarget;
            var item = pending.Find(i => i.HasRemainingPlatform(activeTarget));
            if (item == null)
            {
                var firstWithRemaining = pending.Find(i => i.GetRemainingPlatforms().Count > 0);
                if (firstWithRemaining == null) { FinishQueue(); return; }

                var platform = firstWithRemaining.NextPlatform;
                if (SwitchPlatform(platform)) return;

                FailItemsFor(platform);
                await ProcessNextItem();
                return;
            }
            await UploadItem(item, activeTarget);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Platform Switching
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Starts switching the editor to another platform. Returns false if that isn't possible.
        /// The switch reloads all scripts, ResumeAfterSwitch then carries on with the queue.
        /// </summary>
        private bool SwitchPlatform(BuildTarget target)
        {
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (BuildPipeline.IsBuildTargetSupported(group, target))
            {
                SwitchingTo = target;
                QueuePersistence.Save(Queue);
                SavePlatformSwitch();
                NotifyStateChanged();
                Debug.Log(L10n.LblSwitchingPlatform(UploadQueueItem.PlatformName(target)));

                // The format VRChat wants on Android. Set before the switch so textures are imported only once, like the SDK does.
                if (target == BuildTarget.Android)
                    EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
                EditorUserBuildSettings.selectedBuildTargetGroup = group;
                if (EditorUserBuildSettings.SwitchActiveBuildTargetAsync(group, target))
                {
                    _ = GiveUpOnScriptErrors(target);
                    return true;
                }

                SwitchingTo = null;
                SessionState.EraseString(SessionKey_Switch);
            }
            Debug.LogError(L10n.ErrSwitchFailed(UploadQueueItem.PlatformName(target)));
            return false;
        }

        /// <summary>
        /// Scripts that don't compile for the new platform are not reloaded, so ResumeAfterSwitch never runs. This waits
        /// in the old ones and carries on without that platform, which also takes the editor back.
        /// </summary>
        private async Task GiveUpOnScriptErrors(BuildTarget target)
        {
            double failedSince = EditorApplication.timeSinceStartup;
            while (SwitchingTo == target)
            {
                await Task.Delay(500);
                bool isStuck = EditorUserBuildSettings.activeBuildTarget == target && EditorUtility.scriptCompilationFailed
                    && !EditorApplication.isCompiling && !EditorApplication.isUpdating;
                if (!isStuck) failedSince = EditorApplication.timeSinceStartup;
                // Unity can compile again right after an import
                if (EditorApplication.timeSinceStartup - failedSince < ScriptErrorSeconds) continue;

                SwitchingTo = null;
                SessionState.EraseString(SessionKey_Switch);
                Debug.LogError(L10n.ErrSwitchFailed(UploadQueueItem.PlatformName(target)));
                FailItemsFor(target);
                if (Queue.IsRunning) await ProcessNextItem();
                else FinishQueue();
            }
        }

        private void FailItemsFor(BuildTarget platform)
        {
            foreach (var item in GetScopedPendingItems().FindAll(i => i.HasRemainingPlatform(platform) || i.NextPlatform == platform))
            {
                item.status    = UploadItemStatus.Failed;
                item.lastError = L10n.ErrSwitchFailed(UploadQueueItem.PlatformName(platform));
                if (item.failedPlatforms == null) item.failedPlatforms = new List<BuildTarget>();
                if (!item.failedPlatforms.Contains(platform)) item.failedPlatforms.Add(platform);
                Logger.Log(item, item.lastError);
                _sessionFailedCount++;
            }
            QueuePersistence.Save(Queue);
        }

        private void SavePlatformSwitch()
        {
            SessionState.SetString(SessionKey_Switch, JsonUtility.ToJson(new PlatformSwitch
            {
                target         = SwitchingTo.Value,
                isRunning      = Queue.IsRunning,
                isPaused       = Queue.IsPaused,
                sessionStart   = _sessionStartTime.ToString("o"),
                successCount   = _sessionSuccessCount,
                failedCount    = _sessionFailedCount,
                skippedCount   = _sessionSkippedCount,
                singleItemGuid          = _singleItemGuid ?? string.Empty,
                hasSinglePlatformFilter = _hasSinglePlatformFilter,
                singlePlatformFilter    = _singlePlatformFilter,
                pendingLiveRefreshGuids = new List<string>(_pendingLiveRefreshGuids),
                log                     = new List<UploadLogEntry>(Logger.Entries)
            }));
        }

        [InitializeOnLoadMethod]
        private static void ResumeAfterSwitch()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(SessionKey_Switch, string.Empty))) return;
            // the scene isn't there yet while scripts load
            EditorApplication.delayCall += () => _ = Instance.ContinueAfterSwitch();
        }

        private async Task ContinueAfterSwitch()
        {
            L10n.LoadFromPrefs();
            var saved = JsonUtility.FromJson<PlatformSwitch>(SessionState.GetString(SessionKey_Switch, string.Empty));
            SwitchingTo              = saved.target;
            Queue.IsRunning          = saved.isRunning;
            Queue.IsPaused           = saved.isPaused;
            _sessionStartTime        = DateTime.Parse(saved.sessionStart, null, System.Globalization.DateTimeStyles.RoundtripKind);
            _sessionSuccessCount     = saved.successCount;
            _sessionFailedCount      = saved.failedCount;
            _sessionSkippedCount     = saved.skippedCount;
            _singleItemGuid          = string.IsNullOrEmpty(saved.singleItemGuid) ? null : saved.singleItemGuid;
            _hasSinglePlatformFilter = saved.hasSinglePlatformFilter;
            _singlePlatformFilter    = saved.singlePlatformFilter;
            _pendingLiveRefreshGuids = saved.pendingLiveRefreshGuids ?? new List<string>();
            Logger.Restore(saved.log);
            _cts         = new CancellationTokenSource();
            _isFirstItem = true;
            NotifyStateChanged();

            // Another reload can come before the switch is done, the saved state stays until then
            double waitStart = EditorApplication.timeSinceStartup;
            while (EditorApplication.isCompiling || EditorApplication.isUpdating
                || EditorUserBuildSettings.activeBuildTarget != saved.target)
            {
                if (EditorApplication.timeSinceStartup - waitStart > SwitchTimeoutSeconds
                    && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
                {
                    SwitchingTo = null;
                    SessionState.EraseString(SessionKey_Switch);
                    SessionState.EraseInt(SessionKey_StartPlatform);
                    Queue.IsRunning = false;
                    Debug.LogError(L10n.ErrSwitchFailed(UploadQueueItem.PlatformName(saved.target)));
                    NotifyStateChanged();
                    return;
                }
                await Task.Delay(500);
            }
            SwitchingTo = null;
            SessionState.EraseString(SessionKey_Switch);
            NotifyStateChanged();

            if (!Queue.IsRunning) { FinishQueue(); return; }
#if VRC_SDK_VRCSDK3
            if (Queue.HasPending && !await WaitForLogin())
            {
                Queue.IsPaused = true;
                Debug.LogError(L10n.ErrNotLoggedIn);
                NotifyStateChanged();
            }
#endif
            if (Queue.IsRunning) await ProcessNextItem();
        }

#if VRC_SDK_VRCSDK3
        /// <summary>
        /// The SDK panel logs in again after a reload, uploads fail until it has. In a background tab it only does that
        /// once it is shown.
        /// </summary>
        private static async Task<bool> WaitForLogin()
        {
            if (VRC.Core.APIUser.CurrentUser != null) return true;
            EditorApplication.ExecuteMenuItem("VRChat SDK/Show Control Panel");
            double waitStart = EditorApplication.timeSinceStartup;
            while (VRC.Core.APIUser.CurrentUser == null)
            {
                if (EditorApplication.timeSinceStartup - waitStart > LoginTimeoutSeconds) return false;
                await Task.Delay(500);
            }
            return true;
        }
#endif

        private void KeepUploadForNextPlatform(UploadQueueItem item)
        {
            item.status         = UploadItemStatus.Pending;
            item.retryCount     = 0;
            item.uploadProgress = 0f;
            item.startedAt      = string.Empty;
            item.finishedAt     = string.Empty;
            if (item.avatarGameObject != null) item.avatarGameObject.SetActive(true);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Inter-upload Countdown
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Counts down between uploads.
        /// The user can press "Start Now" to cancel the delay early.
        /// Pausing the queue also aborts the countdown so the pipeline stays idle.
        /// </summary>
        private async Task RunInterUploadCountdown()
        {
            // Fresh skip-CTS for this countdown window.
            _countdownSkipCts?.Dispose();
            _countdownSkipCts = new CancellationTokenSource();

            // A linked token fires when EITHER the queue is stopped (_cts)
            // OR the user presses "Start Now" (_countdownSkipCts).
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(
                _cts.Token, _countdownSkipCts.Token);

            int totalSeconds = CountdownTotalSeconds;
            
            if (totalSeconds <= 0)
            {
                IsCountingDown = false;
                CountdownRemaining = 0;
                return;
            }

            IsCountingDown     = true;
            CountdownRemaining = totalSeconds;
            NotifyStateChanged();

            try
            {
                for (int i = totalSeconds; i > 0; i--)
                {
                    // Abort countdown when queue is paused so it stays idle.
                    if (Queue.IsPaused) break;

                    CountdownRemaining = i;
                    NotifyStateChanged();

                    try   { await Task.Delay(1000, linked.Token); }
                    catch (OperationCanceledException) { break; }
                }
            }
            finally
            {
                IsCountingDown     = false;
                CountdownRemaining = 0;
                NotifyStateChanged();
            }
        }

        private async Task UploadItem(UploadQueueItem item, BuildTarget targetPlatform)
        {
            item.status         = UploadItemStatus.Building;
            item.activePlatform = targetPlatform;
            item.startedAt      = DateTime.Now.ToString("o");
            item.uploadProgress = 0f;
            item.failedPlatforms?.Remove(targetPlatform);
            NotifyStateChanged();

            try
            {
                // ── Resolve runtime GameObject (Avatars) or scene file (Worlds) ──
                if (!item.TryResolveGameObject() || (!item.isWorld && item.avatarGameObject == null))
                    throw new Exception(L10n.ErrNoAvatarInController);

                string platformFingerprint = AvatarFingerprint.ComputeForPlatform(item, targetPlatform, out _);
                if (item.uploadedPlatforms.Count == 0)
                    item.fingerprint = AvatarFingerprint.Compute(item);

#if VRC_SDK_VRCSDK3
                await RunVRCUpload(item, _cts.Token);
#else
                // ── Stub for editor testing without VRC SDK ─────────────────
                await SimulateUpload(item, _cts.Token);
#endif

                // ── Per-platform Success (saved immediately so partial failures never lose progress!) ──
                item.activePlatform = null;
                if (item.uploadedPlatforms == null) item.uploadedPlatforms = new List<BuildTarget>();
                if (!item.uploadedPlatforms.Contains(targetPlatform))
                    item.uploadedPlatforms.Add(targetPlatform);
                item.failedPlatforms?.Remove(targetPlatform);
                item.platformsUploaded = item.uploadedPlatforms.Count;

                // Recompute world fingerprint after build in case VRCSDK updated scene NetworkIDs during build
                if (item.isWorld)
                    platformFingerprint = AvatarFingerprint.ComputeForPlatform(item, targetPlatform, out _);

                UploadRecords.SavePlatform(item, targetPlatform, platformFingerprint);
                if (item.platformWillUpload != null)
                    item.platformWillUpload[targetPlatform] = false;
                if (!_pendingLiveRefreshGuids.Contains(item.guid))
                    _pendingLiveRefreshGuids.Add(item.guid);

                Logger.Log(item, $"{L10n.LogUploadSuccess} ({UploadQueueItem.PlatformName(targetPlatform)})", "Success");

                bool hasPlatformsLeft = item.GetRemainingPlatforms().Count > 0;
                if (!hasPlatformsLeft)
                {
                    item.status         = UploadItemStatus.Success;
                    item.finishedAt     = DateTime.Now.ToString("o");
                    item.uploadProgress = 1f;
                    // Only update legacy combined fingerprint when every configured platform is now up to date
                    bool allUpToDate = !_hasSinglePlatformFilter;
                    if (!allUpToDate)
                    {
                        item.CheckForChanges(StartPlatform);
                        allUpToDate = item.willSkip == true;
                    }
                    if (allUpToDate)
                        UploadRecords.Save(item, AvatarFingerprint.Compute(item));
                    item.needsCheck = true;
                    _sessionSuccessCount++;
                    PlaySound(true);
                }
                Debug.Log(L10n.LogUploadSuccessController($"{item.displayName} [{UploadQueueItem.ShortPlatformName(targetPlatform)}]"));

#if VRC_SDK_VRCSDK3
                if (!string.IsNullOrEmpty(item.avatarId))
                    FetchOnlineDataAsync(item, force: true);
#endif

                // ── v1.6.0: Auto-disable scene object on success ────────────
                if (hasPlatformsLeft)
                {
                    KeepUploadForNextPlatform(item);
                }
                else if (AutoDisableOnSuccess && item.avatarGameObject != null)
                {
                    item.avatarGameObject.SetActive(false);
                    Debug.Log(L10n.LogAutoDisabled(item.displayName));
                }
                else if (item.avatarGameObject != null)
                {
                    // Automator deactivated the GO for cleanup; restore it
                    item.avatarGameObject.SetActive(true);
                }
            }
            catch (OperationCanceledException)
            {
                item.activePlatform = null;
                item.status     = UploadItemStatus.Skipped;
                item.finishedAt = DateTime.Now.ToString("o");
                Logger.Log(item, L10n.LogCancelled);
                _sessionSkippedCount++;

                // Restore scene object visibility
                if (item.avatarGameObject != null)
                    item.avatarGameObject.SetActive(true);
            }
            catch (Exception ex)
            {
                item.activePlatform = null;
                item.retryCount++;
                item.lastError = $"[{UploadQueueItem.ShortPlatformName(targetPlatform)}] {ex.Message}";
                if (item.failedPlatforms == null) item.failedPlatforms = new List<BuildTarget>();
                if (!item.failedPlatforms.Contains(targetPlatform)) item.failedPlatforms.Add(targetPlatform);

                // Restore scene object visibility so user can see which ones failed
                if (item.avatarGameObject != null)
                    item.avatarGameObject.SetActive(true);

                if (string.IsNullOrEmpty(item.finishedAt))
                    item.finishedAt = DateTime.Now.ToString("o");

                bool userCancelled = item.status == UploadItemStatus.Skipped;
                if (!userCancelled)
                    item.status = UploadItemStatus.Failed;

                Debug.LogWarning(L10n.LogUploadFailedController(
                    item.displayName, item.retryCount, UploadQueueItem.MaxRetries, item.lastError));

                if (!userCancelled && item.CanRetry)
                {
                    item.status     = UploadItemStatus.Pending;
                    item.startedAt  = string.Empty;
                    item.finishedAt = string.Empty;
                    Logger.Log(item, L10n.LogRetry(
                        RetryDelaySeconds, item.retryCount, UploadQueueItem.MaxRetries, item.lastError));
                    QueuePersistence.Save(Queue);
                    NotifyStateChanged();

                    await Task.Delay(TimeSpan.FromSeconds(RetryDelaySeconds), _cts.Token);
                    await UploadItem(item, targetPlatform);
                    return;
                }
                else
                {
                    if (!userCancelled)
                    {
                        Logger.Log(item, L10n.LogFinalFailed(item.lastError));
                        _sessionFailedCount++;
                        PlaySound(false);
                    }
                }
            }

            QueuePersistence.Save(Queue);
            NotifyStateChanged();

            // Advance to next item
            if (Queue.IsRunning && !Queue.IsPaused && !(_cts?.IsCancellationRequested ?? true))
                await ProcessNextItem();
            else if (!Queue.IsRunning && EditorUserBuildSettings.activeBuildTarget != StartPlatform)
                FinishQueue();
        }

        private void FinishQueue()
        {
            // Finishes after the switch back, the reload would lose the summary
            if (EditorUserBuildSettings.activeBuildTarget != StartPlatform && SwitchPlatform(StartPlatform)) return;
            SessionState.EraseInt(SessionKey_StartPlatform);

            _singleItemGuid          = null;
            _hasSinglePlatformFilter = false;
            Queue.IsRunning = false;
            Queue.IsPaused  = false;

            // Ensure every item re-evaluates its local change badges cleanly after the run / platform switch
            foreach (var qItem in Queue.items)
                qItem.needsCheck = true;

#if VRC_SDK_VRCSDK3
            // Re-fetch live VRChat platforms for items uploaded during this run (survives Android -> Windows reload!)
            if (_pendingLiveRefreshGuids.Count > 0)
            {
                var toRefresh = new List<string>(_pendingLiveRefreshGuids);
                _pendingLiveRefreshGuids.Clear();
                _ = RefreshGuidsLiveStatusAsync(toRefresh);
            }
#endif

            // Build session summary for UI display
            LastSessionSummary = new SessionSummary
            {
                HasData      = _sessionSuccessCount + _sessionFailedCount + _sessionSkippedCount > 0,
                SuccessCount = _sessionSuccessCount,
                FailedCount  = _sessionFailedCount,
                SkippedCount = _sessionSkippedCount,
                StartTime    = _sessionStartTime,
                EndTime      = DateTime.Now
            };

            QueuePersistence.Save(Queue);
            NotifyStateChanged();

            Debug.Log(L10n.LogQueueDone(Queue.SuccessCount, Queue.FailedCount));

            // ── v1.6.0: Webhook push notification ────────────────────────────
            if (!string.IsNullOrEmpty(WebhookUrl) && LastSessionSummary.HasData)
            {
                _ = WebhookNotifier.SendAsync(
                    WebhookUrl,
                    L10n.WebhookFinishMsg(
                        LastSessionSummary.SuccessCount,
                        LastSessionSummary.FailedCount,
                        LastSessionSummary.SkippedCount,
                        LastSessionSummary.DurationLabel));
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        // VRC SDK Upload Integration
        // ═══════════════════════════════════════════════════════════════════════

#if VRC_SDK_VRCSDK3
        /// <summary>
        /// Thin wrapper — simply delegates to VRCUploadAutomator, which owns
        /// all SDK interaction, event hooks, and error handling.
        ///
        /// The previous version re-acquired the builder here AND inside the
        /// Automator, and subscribed to OnSdkBuildProgress / OnSdkUploadProgress
        /// twice, causing every progress callback to fire twice and the SDK
        /// Control Panel to see a second subscriber it didn't expect.
        /// </summary>
        private async Task RunVRCUpload(UploadQueueItem item, CancellationToken ct)
        {
            bool success = await VRCUploadAutomator.ExecuteUploadAsync(item, ct);
            if (!success)
                throw new Exception(string.IsNullOrEmpty(item.lastError)
                    ? L10n.ErrUploadFailed
                    : item.lastError);
        }
#endif

        // ─── Stub for testing without VRC SDK ────────────────────────────────
        private async Task SimulateUpload(UploadQueueItem item, CancellationToken ct)
        {
            item.status = UploadItemStatus.Building;
            NotifyStateChanged();
            for (int i = 0; i < 5; i++)
            {
                ct.ThrowIfCancellationRequested();
                await Task.Delay(300, ct);
            }

            item.status = UploadItemStatus.Uploading;
            for (float p = 0f; p <= 1f; p += 0.1f)
            {
                ct.ThrowIfCancellationRequested();
                item.uploadProgress = p;
                NotifyStateChanged();
                await Task.Delay(200, ct);
            }
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Avatar Info Reader
        // ═══════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Reads Avatar ID, name, and thumbnail path from a scene GameObject.
        /// The avatar must have PipelineManager and VRCAvatarDescriptor attached.
        /// </summary>
        public static (string blueprintId, string name, string thumbPath) ReadAvatarInfo(GameObject go)
        {
            string blueprintId = string.Empty;
            string name        = go != null ? go.name : string.Empty;
            string thumbPath   = string.Empty;

#if VRC_SDK_VRCSDK3
            if (go == null) return (blueprintId, name, thumbPath);

            var pipeline = go.GetComponent<VRC.Core.PipelineManager>();
            if (pipeline != null) blueprintId = pipeline.blueprintId ?? string.Empty;

            if (pipeline != null && !string.IsNullOrEmpty(pipeline.blueprintId))
            {
                var cachePath = System.IO.Path.Combine(
                    Application.temporaryCachePath, "Avatars", pipeline.blueprintId + "_thumbnail.png");
                if (System.IO.File.Exists(cachePath)) thumbPath = cachePath;

                var assetThumb = System.IO.Path.Combine(
                    Application.dataPath, "..", "Assets", pipeline.blueprintId + ".png");
                if (System.IO.File.Exists(assetThumb)) thumbPath = System.IO.Path.GetFullPath(assetThumb);
            }
#endif
            return (blueprintId, name, thumbPath);
        }

        // ═══════════════════════════════════════════════════════════════════════
        // Helpers
        // ═══════════════════════════════════════════════════════════════════════

        private void NotifyStateChanged()
        {
            EditorApplication.delayCall += () => OnStateChanged?.Invoke();
        }

        private void PlaySound(bool success)
        {
            if (!AudioFeedbackEnabled) return;
            // The original code used reflection to find "Beep" but specified BindingFlags.NonPublic, 
            // causing it to return null. EditorApplication.Beep is actually a public API.
            EditorApplication.Beep();
        }

        /// <summary>Clears the session summary banner so it won't show again.</summary>
        public void DismissSessionSummary() => LastSessionSummary = default;

        // ═══════════════════════════════════════════════════════════════════════
        // v1.6.0: Async Online Avatar Data Fetch
        // ═══════════════════════════════════════════════════════════════════════

#if VRC_SDK_VRCSDK3
        /// <summary>
        /// Fetches the real avatar name (and optionally thumbnail URL) from VRChat API
        /// and updates the queue item in-place. Safe to fire-and-forget.
        /// </summary>
        public static async void FetchOnlineDataAsync(UploadQueueItem item, bool force = false)
        {
            if (string.IsNullOrEmpty(item.avatarId)) return;
            if (!force && (item.isOnlineDataFetched || item.isFetchingOnlineData)) return;
            if (item.isFetchingOnlineData) return;

            item.isFetchingOnlineData = true;
            Debug.Log(L10n.LogFetchingOnlineData(item.avatarId));

            try
            {
                var info = VRCContentBackend.Current != null
                    ? await VRCContentBackend.Current.FetchOnlineInfoAsync(item.avatarId, force)
                    : null;
                if (info.HasValue)
                {
                    if (!string.IsNullOrEmpty(info.Value.DisplayName))
                    {
                        item.onlineDisplayName = info.Value.DisplayName;
                        item.displayName       = info.Value.DisplayName;
                    }
                    item.onlinePlatforms = info.Value.LivePlatforms ?? new List<string>();
                    item.onlineReleaseStatus = info.Value.ReleaseStatus;

                    string thumbUrl = info.Value.ThumbnailUrl;
                    if (!string.IsNullOrEmpty(thumbUrl) && item.thumbnailPreview == null)
                    {
                        try
                        {
                            using (var www = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(thumbUrl))
                            {
                                var op = www.SendWebRequest();
                                while (!op.isDone) await Task.Delay(50);
                                if (www.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                                {
                                    item.thumbnailPreview = UnityEngine.Networking.DownloadHandlerTexture.GetContent(www);
                                }
                            }
                        }
                        catch { /* Thumbnail download failure is non-critical */ }
                    }

                    item.isOnlineDataFetched = true;
                    if (item.isWorld && !item.worldPlatformsCustomized)
                    {
                        item.EnsurePlatformList(EditorUserBuildSettings.activeBuildTarget);
                        item.needsCheck = true;
                    }
                    QueuePersistence.Save(Instance.Queue);
                    Debug.Log(L10n.LogOnlineDataFetched(item.avatarId, item.displayName));
                }
            }
            catch
            {
                Debug.LogWarning(L10n.LogOnlineDataFailed(item.avatarId));
            }
            finally
            {
                item.isFetchingOnlineData = false;
                Instance.NotifyStateChanged();
            }
        }

        private async Task RefreshGuidsLiveStatusAsync(List<string> guids)
        {
            if (guids == null || guids.Count == 0) return;
            // Wait briefly for VRCSDK login after a platform-switch domain reload
            if (!await WaitForLogin()) return;
            foreach (var g in guids)
            {
                var item = Queue.items.Find(i => i.guid == g);
                if (item == null || string.IsNullOrEmpty(item.avatarId)) continue;
                FetchOnlineDataAsync(item, force: true);
                await Task.Delay(250);
            }
        }

        // ── Public / private switching ────────────────────────────────────────

        private bool _isChangingReleaseStatus;
        public  bool IsChangingReleaseStatus => _isChangingReleaseStatus;

        /// <summary>True if this item can be switched between public and private right now.</summary>
        public bool CanChangeReleaseStatus(UploadQueueItem item)
            => item != null
            && VRCContentBackend.Current != null && VRCContentBackend.Current.CanChangeReleaseStatus
            && !string.IsNullOrEmpty(item.avatarId)
            && !item.IsActive                 // an upload in flight would write its own status back
            && !item.isChangingReleaseStatus;

        /// <summary>Sets one item public or private on VRChat. Returns null on success, else the error message.</summary>
        public async Task<string> SetReleaseStatusAsync(UploadQueueItem item, bool makePublic)
        {
            if (!CanChangeReleaseStatus(item)) return L10n.ErrCannotChangeVisibility;
            if (!VRC.Core.APIUser.IsLoggedIn) return L10n.ErrNotLoggedInVisibility;

            string wanted = makePublic ? "public" : "private";
            item.isChangingReleaseStatus = true;
            NotifyStateChanged();
            try
            {
                item.onlineReleaseStatus = await VRCContentBackend.Current.SetReleaseStatusAsync(
                    item.avatarId, wanted, CancellationToken.None);
                QueuePersistence.Save(Queue);
                Debug.Log(L10n.LogVisibilityChanged(item.displayName, item.onlineReleaseStatus));
                return null;
            }
            catch (Exception ex)
            {
                string msg = ex is VRC.SDKBase.Editor.Api.ApiErrorException api ? api.ErrorMessage : ex.Message;
                Debug.LogError(L10n.LogVisibilityFailed(item.displayName, wanted, msg));
                return msg;
            }
            finally
            {
                item.isChangingReleaseStatus = false;
                NotifyStateChanged();
            }
        }

        /// <summary>Sets several items public or private, one at a time. Returns (changed, failed) counts.</summary>
        public async Task<(int changed, int failed)> SetReleaseStatusAsync(List<UploadQueueItem> items, bool makePublic)
        {
            if (_isChangingReleaseStatus) return (0, 0);
            _isChangingReleaseStatus = true;
            NotifyStateChanged();
            int changed = 0, failed = 0;
            try
            {
                string wanted = makePublic ? "public" : "private";
                foreach (var item in items)
                {
                    if (!CanChangeReleaseStatus(item)) continue;
                    if (string.Equals(item.onlineReleaseStatus, wanted, StringComparison.OrdinalIgnoreCase)) continue;
                    if (await SetReleaseStatusAsync(item, makePublic) == null) changed++;
                    else failed++;
                    await Task.Delay(250); // stay gentle with the VRChat API
                }
            }
            finally
            {
                _isChangingReleaseStatus = false;
                NotifyStateChanged();
            }
            return (changed, failed);
        }

        private bool _isRefreshingLive;
        public  bool IsRefreshingLive => _isRefreshingLive;

        /// <summary>Fetches live platform info from VRChat for all queued avatars with a Blueprint ID.</summary>
        public async Task RefreshAllLiveStatusAsync()
        {
            if (_isRefreshingLive || !VRC.Core.APIUser.IsLoggedIn) return;
            _isRefreshingLive = true;
            NotifyStateChanged();
            try
            {
                var items = new List<UploadQueueItem>(Queue.items);
                foreach (var item in items)
                {
                    if (string.IsNullOrEmpty(item.avatarId)) continue;
                    FetchOnlineDataAsync(item, force: true);
                    await Task.Delay(250);
                }
            }
            finally
            {
                _isRefreshingLive = false;
                NotifyStateChanged();
            }
        }
#endif
    }

    // ── Session summary data ──────────────────────────────────────────────────

    /// <summary>Immutable snapshot of a completed upload session for UI display.</summary>
    public struct SessionSummary
    {
        public bool     HasData;
        public int      SuccessCount;
        public int      FailedCount;
        public int      SkippedCount;
        public DateTime StartTime;
        public DateTime EndTime;

        public float TotalSeconds => (float)(EndTime - StartTime).TotalSeconds;

        /// <summary>Human-readable elapsed time, e.g. "45s" or "2m 03s" or "1h 05m".</summary>
        public string DurationLabel
        {
            get
            {
                int s = (int)TotalSeconds;
                if (s < 0) s = 0;
                if (s < 60)   return $"{s}s";
                if (s < 3600) return $"{s / 60}m {s % 60:D2}s";
                return $"{s / 3600}h {(s % 3600) / 60:D2}m";
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════════════
    // v1.6.0: Lightweight Webhook Notifier
    // ══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Sends a simple text payload to a Discord, Feishu/Lark, or Slack Incoming Webhook.
    /// Auto-detects the service by URL pattern and formats the JSON accordingly.
    /// </summary>
    public static class WebhookNotifier
    {
        public static async Task SendAsync(string url, string message)
        {
            if (string.IsNullOrEmpty(url)) return;

            try
            {
                string json = BuildPayload(url, message);
                byte[] body = System.Text.Encoding.UTF8.GetBytes(json);

                using (var www = new UnityEngine.Networking.UnityWebRequest(url, "POST"))
                {
                    www.uploadHandler   = new UnityEngine.Networking.UploadHandlerRaw(body);
                    www.downloadHandler = new UnityEngine.Networking.DownloadHandlerBuffer();
                    www.SetRequestHeader("Content-Type", "application/json");

                    var op = www.SendWebRequest();
                    while (!op.isDone) await Task.Delay(100);

                    if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
                        Debug.LogWarning(L10n.LogWebhookFailed(www.error));
                    else
                        Debug.Log(L10n.LogWebhookSent);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning(L10n.LogWebhookFailed(ex.Message));
            }
        }

        private static string BuildPayload(string url, string message)
        {
            // Escape JSON special chars
            string escaped = message
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\n", "\\n")
                .Replace("\r", "");

            // Feishu / Lark
            if (url.Contains("feishu.cn") || url.Contains("larksuite.com"))
                return $"{{\"msg_type\":\"text\",\"content\":{{\"text\":\"{escaped}\"}}}}";

            // Slack
            if (url.Contains("hooks.slack.com"))
                return $"{{\"text\":\"{escaped}\"}}";

            // Discord (default)
            return $"{{\"content\":\"{escaped}\"}}";
        }
    }
}
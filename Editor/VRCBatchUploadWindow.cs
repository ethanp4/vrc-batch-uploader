// VRCBatchUploadWindow.cs
// Main EditorWindow — VRC Batch Upload Tool  v1.6.0
// Open via: Tools > VRC Batch Uploader  (or Ctrl+Shift+U)
//
// How to add avatars (three methods, all support inactive objects):
//   1. Drag a GameObject from the Hierarchy (active or inactive)
//   2. Drag a Prefab asset from the Project window
//   3. Toolbar "Scan Scene" to add every Avatar in the current scene
//
// Upload flow: Tool activates the current item → auto-dismisses dialogs
//              → uploads → disables, fully automated.
//
// v1.3 changes:
//   • Multi-language UI support: 简体中文 / 日本語 / English
//   • Language selector popup in the Settings tab (persisted via EditorPrefs)

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;

namespace VRCBatchUploader
{
    public class VRCBatchUploadWindow : EditorWindow
    {[MenuItem("Tools/VRC Batch Uploader %#u", priority = 100)]
        public static void ShowWindow()
        {
            var w = GetWindow<VRCBatchUploadWindow>();
            w.minSize = new Vector2(500, 560);
            w.Show();
            // Title is set in OnEnable so it picks up the current language
        }

        // ── refs ──────────────────────────────────────────────────────────────
        private VRCBatchUploadController _ctrl;

        // ── UI state ──────────────────────────────────────────────────────────
        private enum Tab { Queue, Log, Settings }
        private enum QueueFilter { All, Changed, MultiPlatform, Failed }
        private Tab         _tab          = Tab.Queue;
        private QueueFilter _filter       = QueueFilter.All;
        private string      _searchText   = string.Empty;
        private Vector2     _queueScroll;
        private Vector2     _logScroll;
        private bool        _confirmClear = false;

        // ── colors ────────────────────────────────────────────────────────────
        private static readonly Color ColGreen = new Color(0.31f, 0.78f, 0.47f);
        private static readonly Color ColAmber = new Color(0.95f, 0.75f, 0.15f);
        private static readonly Color ColCyan  = new Color(0.35f, 0.80f, 0.95f);
        private static readonly Color ColRed   = new Color(0.90f, 0.30f, 0.30f);
        private static readonly Color ColGrey  = new Color(0.55f, 0.55f, 0.55f);

        // ── styles (lazy) ─────────────────────────────────────────────────────
        private GUIStyle _styleHeader;
        private GUIStyle _styleRow;
        private GUIStyle _styleRowActive;
        private GUIStyle _styleRowDone;
        private GUIStyle _styleRowFailed;
        private GUIStyle _styleSmallBtn;
        private bool     _stylesReady;
        private Texture2D _thumbPlaceholder;

        // =====================================================================
        // Unity lifecycle
        // =====================================================================

        private void OnEnable()
        {
            // Restore saved language before touching any L10n strings
            L10n.LoadFromPrefs();

            _ctrl = VRCBatchUploadController.Instance;
            _ctrl.OnStateChanged += Repaint;
            ObjectChangeEvents.changesPublished += OnObjectsChanged;
            EditorApplication.projectChanged += CheckAllForChanges;

            RefreshWindowTitle();
        }

        private void OnDisable()
        {
            if (_ctrl != null) _ctrl.OnStateChanged -= Repaint;
            ObjectChangeEvents.changesPublished -= OnObjectsChanged;
            EditorApplication.projectChanged -= CheckAllForChanges;
        }

        private void OnFocus() { /* projectChanged and OnObjectsChanged already trigger targeted re-checks */ }

        private void OnObjectsChanged(ref ObjectChangeEventStream stream)
        {
            if (_ctrl == null || _ctrl.Queue.items.Count == 0) return;

            var touchedRoots = new System.Collections.Generic.HashSet<Transform>();
            bool fullCheck = false;

            for (int i = 0; i < stream.length; i++)
            {
                int id = 0;
                switch (stream.GetEventType(i))
                {
                    case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                        stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var propEvt);
                        id = propEvt.instanceId;
                        break;
                    case ObjectChangeKind.ChangeGameObjectStructure:
                        stream.GetChangeGameObjectStructureEvent(i, out var structEvt);
                        id = structEvt.instanceId;
                        break;
                    case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                        stream.GetChangeGameObjectStructureHierarchyEvent(i, out var hierEvt);
                        id = hierEvt.instanceId;
                        break;
                    case ObjectChangeKind.ChangeGameObjectParent:
                        stream.GetChangeGameObjectParentEvent(i, out var parentEvt);
                        id = parentEvt.instanceId;
                        break;
                    case ObjectChangeKind.CreateGameObjectHierarchy:
                        stream.GetCreateGameObjectHierarchyEvent(i, out var createEvt);
                        id = createEvt.instanceId;
                        break;
                    case ObjectChangeKind.ChangeScene:
                    case ObjectChangeKind.UpdatePrefabInstances:
                        fullCheck = true;
                        break;
                    default:
                        continue;
                }
                if (fullCheck) break;
                if (id == 0) continue;

                var obj = EditorUtility.InstanceIDToObject(id);
                Transform tr = (obj as GameObject)?.transform ?? (obj as Component)?.transform;
                if (tr != null) touchedRoots.Add(tr.root);
            }

            if (fullCheck)
            {
                CheckAllForChanges();
                return;
            }
            if (touchedRoots.Count == 0) return;

            bool anyMarked = false;
            foreach (var item in _ctrl.Queue.items)
            {
                bool hit = VRCContentBackend.Current != null && VRCContentBackend.Current.IsAffectedByRootTransform(item, touchedRoots);
                if (hit)
                {
                    item.needsCheck = true;
                    anyMarked = true;
                }
            }
            if (anyMarked)
                _checkAfter = EditorApplication.timeSinceStartup + 0.5;
        }

        // =====================================================================
        // Which avatars will be skipped
        // =====================================================================

        private double _checkAfter;

        private void CheckAllForChanges()
        {
            if (_ctrl == null) return;
            foreach (var item in _ctrl.Queue.items) item.needsCheck = true;
            // wait until a drag or a series of edits is over
            _checkAfter = EditorApplication.timeSinceStartup + 0.5;
        }

        /// <summary>Checks queued avatars within a 15ms budget per frame so cached checks finish almost instantly.</summary>
        private void CheckNextForChanges()
        {
            if (_ctrl.SwitchingTo != null || EditorApplication.timeSinceStartup < _checkAfter
                || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool checkedAny = false;
            bool platformsChanged = false;
            var activeTarget = EditorUserBuildSettings.activeBuildTarget;
            while (sw.ElapsedMilliseconds < 15)
            {
                var item = _ctrl.Queue.items.Find(i => i.needsCheck);
                if (item == null) break;
                int prevCount = item.platforms?.Count ?? 0;
                item.CheckForChanges(activeTarget);
                if ((item.platforms?.Count ?? 0) != prevCount)
                    platformsChanged = true;
                checkedAny = true;
            }
            if (checkedAny)
            {
                if (platformsChanged) QueuePersistence.Save(_ctrl.Queue);
                if (!_ctrl.Queue.items.Exists(i => i.needsCheck)) AvatarFingerprint.SaveCache();
                Repaint();
            }
        }

        /// <summary>Says what Start will do with an avatar, or null when its status already does.</summary>
        private string ChangeLabel(UploadQueueItem item)
        {
            if (!_ctrl.OnlyUploadChanged || _ctrl.Queue.IsRunning || !item.IsCheckedForChanges || item.willSkip == null) return null;
            if (item.willSkip == false)
            {
                if (item.IsFirstUpload) return L10n.LblWillUploadNew;
                if (item.IsMultiPlatform && item.platformWillUpload != null && item.platformWillUpload.Count > 0)
                {
                    var changed = item.platforms.Where(p => item.platformWillUpload.TryGetValue(p, out bool up) && up)
                                                .Select(UploadQueueItem.ShortPlatformName).ToList();
                    if (changed.Count > 0 && changed.Count < item.platforms.Count)
                        return $"{L10n.LblWillUpload} ({string.Join(" + ", changed)})";
                }
                return L10n.LblWillUpload;
            }
            return item.status == UploadItemStatus.Pending ? L10n.LblWillSkip : null;
        }

        /// <summary>
        /// Called ~10 times/sec while the window is visible.
        /// Repaints during an active upload (live timer) and during the
        /// inter-upload countdown so the second counter ticks in real time.
        /// Idle when the queue is stopped or paused.
        /// </summary>
        private void Update()
        {
            if (_ctrl?.Queue?.IsRunning == true && !(_ctrl.Queue.IsPaused))
                Repaint();
            else if (_ctrl?.IsCountingDown == true)
                Repaint();

            if (_ctrl?.Queue == null) return;
            if (_ctrl.Queue.IsRunning)
                foreach (var item in _ctrl.Queue.items) item.needsCheck = true;
            else
                CheckNextForChanges();
        }

        private void OnGUI()
        {
            BuildStyles();
            DrawHeader();
            DrawTabBar();

            switch (_tab)
            {
                case Tab.Queue:    DrawQueueTab();    break;
                case Tab.Log:      DrawLogTab();      break;
                case Tab.Settings: DrawSettingsTab(); break;
            }
        }

        /// <summary>Updates the EditorWindow title to the current language.</summary>
        private void RefreshWindowTitle()
        {
            titleContent = new GUIContent(L10n.WindowTitle);
        }

        // =====================================================================
        // Header
        // =====================================================================

        private void DrawHeader()
        {
            Rect r = GUILayoutUtility.GetRect(0, 50, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(r, new Color(0.10f, 0.10f, 0.10f));
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - 3, r.width, 3), ColGreen);

            GUI.Label(new Rect(r.x + 12, r.y + 8, 300, 24), L10n.HeaderTitle, _styleHeader);

            var q      = _ctrl.Queue;
            var active = q.ActiveItem;
            string badge = active != null
                ? L10n.BadgeUploading(q.items.IndexOf(active) + 1, q.TotalCount)
                : L10n.BadgeSummary(q.TotalCount, q.SuccessCount, q.FailedCount);

            GUI.Label(new Rect(r.xMax - 240, r.y + 14, 228, 22), badge, EditorStyles.miniLabel);
        }

        // =====================================================================
        // Tab bar + global start / stop
        // =====================================================================

        private void DrawTabBar()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);

            TabBtn(L10n.TabQueue,    Tab.Queue);
            TabBtn(L10n.TabLog,      Tab.Log);
            TabBtn(L10n.TabSettings, Tab.Settings);

            GUILayout.FlexibleSpace();

            var q = _ctrl.Queue;
            if (q.IsRunning)
            {
                if (q.IsPaused)
                {
                    if (GUILayout.Button(L10n.BtnResume, EditorStyles.toolbarButton, GUILayout.Width(76)))
                        _ = _ctrl.ResumeQueue();
                }
                else
                {
                    if (GUILayout.Button(L10n.BtnPause, EditorStyles.toolbarButton, GUILayout.Width(90)))
                        _ctrl.PauseQueue();
                }
                if (GUILayout.Button(L10n.BtnStop, EditorStyles.toolbarButton, GUILayout.Width(62)))
                    _ctrl.StopQueue();
            }
            else
            {
                // finished avatars are checked for changes again
                bool canStart = q.HasPending || (_ctrl.OnlyUploadChanged && q.TotalCount > 0);
                EditorGUI.BeginDisabledGroup(!canStart || _ctrl.SwitchingTo != null);
                if (GUILayout.Button(L10n.BtnStartUpload, EditorStyles.toolbarButton, GUILayout.Width(96)))
                    OnStartQueueClicked();
                EditorGUI.EndDisabledGroup();
            }

            GUILayout.EndHorizontal();
        }

        private void OnStartQueueClicked()
        {
            var q = _ctrl.Queue;

#if VRC_SDK_VRCSDK3
            RemovePlatformVersions();
            foreach (var item in q.items)
                if (item.status == UploadItemStatus.Pending && item.PickUpBlueprintId())
                    VRCBatchUploadController.FetchOnlineDataAsync(item);
#endif

            if (_ctrl.OnlyUploadChanged)
            {
                q.SelectChanged(EditorUserBuildSettings.activeBuildTarget);
                QueuePersistence.Save(q);
                if (!q.HasPending)
                {
                    EditorUtility.DisplayDialog(L10n.WindowTitle, L10n.MsgNothingChanged, L10n.DialogOk);
                    return;
                }
            }

            // ── Guard 1: Duplicate Blueprint IDs ───────────────────────────
            var dupes = q.GetDuplicateBlueprintIds();
            if (dupes.Count > 0)
            {
                string idList = string.Join("\n", dupes.ConvertAll(id => "  • " + id));
                EditorUtility.DisplayDialog(
                    L10n.ErrDuplicateBlueprintTitle,
                    L10n.ErrDuplicateBlueprintMsg(idList),
                    L10n.DialogOk);
                return;   // Block — user must fix duplicates first
            }

            // ── Guard 2: No Blueprint ID, so a new avatar will be created ───
            var noBlueprint = q.GetNoBlueprintPendingItems();
            if (noBlueprint.Count > 0)
            {
                if (noBlueprint.Any(i => string.IsNullOrWhiteSpace(i.displayName)))
                {
                    EditorUtility.DisplayDialog(L10n.WarnNoBlueprintTitle, L10n.ErrNoName, L10n.DialogOk);
                    return;
                }

                string nameList = string.Join("\n", noBlueprint.ConvertAll(i => "  • " + i.displayName));
                int choice = EditorUtility.DisplayDialogComplex(
                    L10n.WarnNoBlueprintTitle,
                    L10n.WarnNoBlueprintMsg(nameList),
                    L10n.BtnCreateNewAvatars,
                    L10n.DialogCancel,
                    L10n.WarnNoBlueprintSkipBtn);
                if (choice == 1) return;

                // Mark no-blueprint items as Skipped so the pipeline ignores them
                if (choice == 2)
                {
                    foreach (var item in noBlueprint)
                        item.status = UploadItemStatus.Skipped;
                }
                QueuePersistence.Save(q);

                // If nothing is left to upload, bail out gracefully
                if (!q.HasPending) return;
            }

            // All checks passed — start the queue
            _ = _ctrl.StartQueue();
        }

        private void TabBtn(string label, Tab t)
        {
            bool on = _tab == t;
            if (GUILayout.Toggle(on, label, EditorStyles.toolbarButton, GUILayout.Width(64)) && !on)
                _tab = t;
        }

        // =====================================================================
        // Queue tab
        // =====================================================================

        private void DrawQueueTab()
        {
            // ── Secondary toolbar ───────────────────────────────────────────
            GUILayout.BeginHorizontal(EditorStyles.toolbar);

            string scanLabel = VRCContentBackend.IsWorlds ? L10n.BtnScanWorlds : L10n.BtnScanScene;
            if (GUILayout.Button(scanLabel, EditorStyles.toolbarButton, GUILayout.Width(86)))
                ScanAndAddAllFromScene();

            GUILayout.Space(4);

            // v1.6.0: Sort queue by Hierarchy order
            if (GUILayout.Button(L10n.BtnSortHierarchy, EditorStyles.toolbarButton, GUILayout.Width(100)))
            {
                _ctrl.Queue.SortByHierarchy();
                QueuePersistence.Save(_ctrl.Queue);
                Debug.Log(L10n.LogSortedByHierarchy);
            }

            GUILayout.Space(4);

            if (GUILayout.Button(L10n.BtnRetryFailed, EditorStyles.toolbarButton, GUILayout.Width(90)))
            { _ctrl.Queue.ResetFailed(); QueuePersistence.Save(_ctrl.Queue); }

            if (GUILayout.Button(L10n.BtnResetAll, EditorStyles.toolbarButton, GUILayout.Width(90)))
            { _ctrl.Queue.ResetAll(); QueuePersistence.Save(_ctrl.Queue); }

            GUILayout.Space(4);

            _ctrl.OnlyUploadChanged = GUILayout.Toggle(_ctrl.OnlyUploadChanged,
                new GUIContent(L10n.ToggleOnlyChanged, L10n.TipOnlyChanged), EditorStyles.toolbarButton, GUILayout.Width(100));

#if VRC_SDK_VRCSDK3
            EditorGUI.BeginDisabledGroup(_ctrl.IsRefreshingLive || _ctrl.Queue.TotalCount == 0);
            if (GUILayout.Button(new GUIContent(_ctrl.IsRefreshingLive ? L10n.BtnCheckingLive : L10n.BtnCheckLive,
                L10n.TipCheckLive),
                EditorStyles.toolbarButton, GUILayout.Width(76)))
            {
                _ = _ctrl.RefreshAllLiveStatusAsync();
            }
            EditorGUI.EndDisabledGroup();

            if (VRCContentBackend.Current != null && VRCContentBackend.Current.CanChangeReleaseStatus)
            {
                EditorGUI.BeginDisabledGroup(_ctrl.IsChangingReleaseStatus || _ctrl.Queue.TotalCount == 0);
                var visRect = GUILayoutUtility.GetRect(new GUIContent(L10n.BtnVisibility), EditorStyles.toolbarDropDown, GUILayout.Width(78));
                if (GUI.Button(visRect, new GUIContent(_ctrl.IsChangingReleaseStatus ? L10n.BtnVisibilityBusy : L10n.BtnVisibility,
                    L10n.TipVisibilityMenu), EditorStyles.toolbarDropDown))
                {
                    var menu = new GenericMenu();
                    menu.AddItem(new GUIContent(L10n.MenuMakeShownPublic),  false, () => SetVisibilityForShown(true));
                    menu.AddItem(new GUIContent(L10n.MenuMakeShownPrivate), false, () => SetVisibilityForShown(false));
                    menu.DropDown(visRect);
                }
                EditorGUI.EndDisabledGroup();
            }
#endif

            GUILayout.FlexibleSpace();

            if (_confirmClear)
            {
                GUILayout.Label(L10n.LblConfirm, EditorStyles.miniLabel);
                if (GUILayout.Button(L10n.BtnClear, EditorStyles.toolbarButton, GUILayout.Width(42)))
                { _ctrl.Queue.Clear(); QueuePersistence.Save(_ctrl.Queue); _confirmClear = false; }
                if (GUILayout.Button(L10n.BtnCancel, EditorStyles.toolbarButton, GUILayout.Width(54)))
                    _confirmClear = false;
            }
            else
            {
                if (GUILayout.Button(L10n.BtnClearQueue, EditorStyles.toolbarButton, GUILayout.Width(76)))
                    _confirmClear = true;
            }

            if (GUILayout.Button(L10n.BtnExportLog, EditorStyles.toolbarButton, GUILayout.Width(70)))
                ExportLog();

            GUILayout.EndHorizontal();

            // ── Persistent drop zone ────────────────────────────────────────
            DrawDropZone();

            if (_ctrl.SwitchingTo != null)
                EditorGUILayout.HelpBox(
                    L10n.LblSwitchingPlatform(UploadQueueItem.PlatformName(_ctrl.SwitchingTo.Value)), MessageType.Info);

            // ── Inter-upload countdown banner ───────────────────────────────
            if (_ctrl.IsCountingDown)
                DrawCountdownBanner();

            // ── Session summary banner (shown after queue finishes) ──────────
            if (_ctrl.LastSessionSummary.HasData)
                DrawSessionSummaryBanner();

            // ── Duplicate Blueprint ID warning ──────────────────────────────
            var dupes = _ctrl.Queue.GetDuplicateBlueprintIds();
            if (dupes.Count > 0)
            {
                var style = new GUIStyle(EditorStyles.helpBox)
                    { wordWrap = true, normal = { textColor = ColAmber } };
                string idLine = string.Join(", ", dupes);
                EditorGUILayout.HelpBox(
                    L10n.ErrDuplicateBlueprintTitle + "\n" + idLine,
                    MessageType.Warning);

                // v1.6.0: One-click detach all duplicates
                if (GUILayout.Button(L10n.BtnDetachAllDuplicates, GUILayout.Height(22)))
                {
                    int count = _ctrl.Queue.DetachDuplicateBlueprintIds();
                    QueuePersistence.Save(_ctrl.Queue);
                    Debug.Log(L10n.LogDetachedAllDuplicates(count));
                }
            }

            // ── Search & Filter bar ─────────────────────────────────────────
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label(L10n.LblSearch, EditorStyles.miniLabel, GUILayout.Width(46));
            _searchText = EditorGUILayout.TextField(_searchText, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120), GUILayout.ExpandWidth(true));
            if (!string.IsNullOrEmpty(_searchText))
            {
                if (GUILayout.Button("✕", EditorStyles.toolbarButton, GUILayout.Width(20)))
                {
                    _searchText = string.Empty;
                    GUI.FocusControl(null);
                }
            }
            GUILayout.Space(4);
            FilterBtn(L10n.FilterAll,     QueueFilter.All,           44);
            FilterBtn(L10n.FilterChanged, QueueFilter.Changed,       58);
            FilterBtn(L10n.FilterMulti,   QueueFilter.MultiPlatform, 48);
            FilterBtn(L10n.FilterFailed,  QueueFilter.Failed,        44);
            GUILayout.EndHorizontal();

            // ── Queue list ──────────────────────────────────────────────────
            if (_ctrl.Queue.TotalCount == 0)
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label(
                    L10n.EmptyQueue,
                    new GUIStyle(EditorStyles.centeredGreyMiniLabel)
                        { wordWrap = true, alignment = TextAnchor.MiddleCenter },
                    GUILayout.ExpandWidth(true));
                GUILayout.FlexibleSpace();
                return;
            }

            var visibleIndices = new System.Collections.Generic.List<int>();
            for (int i = 0; i < _ctrl.Queue.items.Count; i++)
                if (MatchesFilter(_ctrl.Queue.items[i]))
                    visibleIndices.Add(i);

            if (!string.IsNullOrEmpty(_searchText) || _filter != QueueFilter.All)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(6);
                GUILayout.Label(L10n.LblShowingCount(visibleIndices.Count, _ctrl.Queue.TotalCount), EditorStyles.miniLabel);
                GUILayout.EndHorizontal();
            }

            _queueScroll = GUILayout.BeginScrollView(_queueScroll);
            if (visibleIndices.Count == 0)
            {
                GUILayout.Space(20);
                GUILayout.Label(L10n.LblNoSearchMatches, EditorStyles.centeredGreyMiniLabel);
            }
            else
            {
                foreach (int idx in visibleIndices)
                    DrawRow(_ctrl.Queue.items[idx], idx);
            }
            GUILayout.EndScrollView();
        }

        private void FilterBtn(string label, QueueFilter f, float width)
        {
            bool on = _filter == f;
            if (GUILayout.Toggle(on, label, EditorStyles.toolbarButton, GUILayout.Width(width)) && !on)
                _filter = f;
        }

        private bool MatchesFilter(UploadQueueItem item)
        {
            switch (_filter)
            {
                case QueueFilter.Changed:
                    if (item.platformWillUpload != null && item.platformWillUpload.Count > 0)
                    {
                        if (!item.platformWillUpload.Values.Any(v => v)) return false;
                    }
                    else
                    {
                        if (item.willSkip == true) return false;
                        if (item.willSkip == null && item.status == UploadItemStatus.Success) return false;
                    }
                    break;
                case QueueFilter.MultiPlatform:
                    if (!item.IsMultiPlatform) return false;
                    break;
                case QueueFilter.Failed:
                    if (item.status != UploadItemStatus.Failed && (item.failedPlatforms == null || item.failedPlatforms.Count == 0))
                        return false;
                    break;
            }
            if (string.IsNullOrWhiteSpace(_searchText)) return true;
            string q = _searchText.Trim().ToLowerInvariant();
            if ((item.displayName ?? "").ToLowerInvariant().Contains(q)) return true;
            if ((item.avatarObjectPath ?? "").ToLowerInvariant().Contains(q)) return true;
            if ((item.avatarId ?? "").ToLowerInvariant().Contains(q)) return true;
            if ((item.onlineDisplayName ?? "").ToLowerInvariant().Contains(q)) return true;
            if (item.platforms != null && item.platforms.Any(p =>
                UploadQueueItem.PlatformName(p).ToLowerInvariant().Contains(q) ||
                UploadQueueItem.ShortPlatformName(p).ToLowerInvariant().Contains(q))) return true;
            return false;
        }

        // ── Session summary banner ────────────────────────────────────────────

        private void DrawSessionSummaryBanner()
        {
            var s = _ctrl.LastSessionSummary;

            Rect r = GUILayoutUtility.GetRect(0, 52, GUILayout.ExpandWidth(true));
            r = new Rect(r.x + 4, r.y + 2, r.width - 8, r.height - 4);

            Color bgColor     = new Color(0.08f, 0.20f, 0.10f);
            Color borderColor = ColGreen;

            EditorGUI.DrawRect(r, bgColor);
            EditorGUI.DrawRect(new Rect(r.x,        r.y,        r.width, 1), borderColor);
            EditorGUI.DrawRect(new Rect(r.x,        r.yMax - 1, r.width, 1), borderColor);
            EditorGUI.DrawRect(new Rect(r.x,        r.y,        1, r.height), borderColor);
            EditorGUI.DrawRect(new Rect(r.xMax - 1, r.y,        1, r.height), borderColor);

            var styleTitle = new GUIStyle(EditorStyles.boldLabel)
                { normal = { textColor = ColGreen }, fontSize = 12 };
            var styleBody  = new GUIStyle(EditorStyles.miniLabel)
                { normal = { textColor = new Color(0.6f, 0.85f, 0.65f) }, wordWrap = true };

            float btnW = 68f;
            float pad  = 10f;
            float textW = r.width - btnW - pad * 3;

            string startStr = s.StartTime.ToString("HH:mm:ss");
            string endStr   = s.EndTime.ToString("HH:mm:ss");
            string body = L10n.SessionSummaryBody(
                s.SuccessCount, s.FailedCount, s.SkippedCount,
                s.DurationLabel, startStr, endStr);

            GUI.Label(new Rect(r.x + pad, r.y + 5,  textW, 20), L10n.SessionSummaryBannerTitle, styleTitle);
            GUI.Label(new Rect(r.x + pad, r.y + 25, textW, 22), body, styleBody);

            var styleBtn = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 10, fontStyle = FontStyle.Bold,
                normal   = { textColor = ColGreen }
            };
            Rect btnRect = new Rect(r.xMax - btnW - pad, r.y + (r.height - 20) / 2f, btnW, 20);
            if (GUI.Button(btnRect, L10n.BtnDismiss, styleBtn))
                _ctrl.DismissSessionSummary();
        }

        // ── Inter-upload countdown banner ─────────────────────────────────────

        private void DrawCountdownBanner()
        {
            // Outer rect — amber-tinted background to catch the eye
            Rect r = GUILayoutUtility.GetRect(0, 52, GUILayout.ExpandWidth(true));
            r = new Rect(r.x + 4, r.y + 2, r.width - 8, r.height - 4);

            Color bgColor     = new Color(0.22f, 0.18f, 0.06f);   // dark amber fill
            Color borderColor = ColAmber;

            EditorGUI.DrawRect(r, bgColor);
            // 1-px amber border
            EditorGUI.DrawRect(new Rect(r.x,        r.y,        r.width, 1), borderColor);
            EditorGUI.DrawRect(new Rect(r.x,        r.yMax - 1, r.width, 1), borderColor);
            EditorGUI.DrawRect(new Rect(r.x,        r.y,        1, r.height), borderColor);
            EditorGUI.DrawRect(new Rect(r.xMax - 1, r.y,        1, r.height), borderColor);

            // ── Progress bar (fills left→right over the countdown) ──────────
            int    sec   = _ctrl.CountdownRemaining;
            float  total = _ctrl.CountdownTotalSeconds;
            float  frac  = total > 0 ? (total - sec) / total : 1f;  // 0 at start → 1 at end
            Rect   bar   = new Rect(r.x + 1, r.yMax - 4, (r.width - 2) * frac, 3);
            EditorGUI.DrawRect(bar, new Color(0.95f, 0.75f, 0.15f, 0.6f));

            // ── Text layout ─────────────────────────────────────────────────
            // Left side: main label + hint
            var styleMain = new GUIStyle(EditorStyles.boldLabel)
                { normal = { textColor = ColAmber }, fontSize = 12 };
            var styleHint = new GUIStyle(EditorStyles.miniLabel)
                { normal = { textColor = new Color(0.75f, 0.65f, 0.35f) } };

            float btnW   = 84f;
            float pad    = 10f;
            float textW  = r.width - btnW - pad * 3;

            GUI.Label(new Rect(r.x + pad, r.y + 6,  textW, 20), L10n.CountdownLabel(sec),  styleMain);
            GUI.Label(new Rect(r.x + pad, r.y + 26, textW, 16), L10n.CountdownHint,        styleHint);

            // ── "Start Now" button ───────────────────────────────────────────
            var styleBtn = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal  = { textColor = ColAmber },
                hover   = { textColor = Color.white }
            };
            Rect btnRect = new Rect(r.xMax - btnW - pad, r.y + (r.height - 22) / 2f, btnW, 22);
            if (GUI.Button(btnRect, L10n.BtnSkipCountdown, styleBtn))
                _ctrl.SkipCountdown();
        }

        // ── Drop zone (persistent) ────────────────────────────────────────────

        private void DrawDropZone()
        {
            Event evt  = Event.current;
            bool drag  = evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform;
            bool valid = drag && HasValidDrag();

            Color bg     = valid ? new Color(0.18f, 0.32f, 0.18f) : new Color(0.15f, 0.15f, 0.15f);
            Color border = valid ? ColGreen : new Color(0.28f, 0.28f, 0.28f);
            string label = VRCContentBackend.IsWorlds
                ? (valid ? L10n.DropZoneWorldsReady : L10n.DropZoneWorldsIdle)
                : (valid ? L10n.DropZoneReady : L10n.DropZoneIdle);

            Rect zone = GUILayoutUtility.GetRect(0, 40, GUILayout.ExpandWidth(true));
            zone = new Rect(zone.x + 4, zone.y + 2, zone.width - 8, zone.height - 4);

            EditorGUI.DrawRect(zone, bg);
            EditorGUI.DrawRect(new Rect(zone.x,        zone.y,        zone.width, 1), border);
            EditorGUI.DrawRect(new Rect(zone.x,        zone.yMax - 1, zone.width, 1), border);
            EditorGUI.DrawRect(new Rect(zone.x,        zone.y,        1, zone.height), border);
            EditorGUI.DrawRect(new Rect(zone.xMax - 1, zone.y,        1, zone.height), border);

            GUI.Label(zone, label, new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal    = { textColor = valid ? ColGreen : ColGrey }
            });

            if (!drag || !zone.Contains(evt.mousePosition)) return;

            DragAndDrop.visualMode = valid ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;

            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                int n = 0;
                foreach (var o in DragAndDrop.objectReferences)
                    n += TryAdd(o);
                if (n > 0) QueuePersistence.Save(_ctrl.Queue);
            }
            evt.Use();
        }

        private bool HasValidDrag()
        {
            if (VRCContentBackend.Current == null) return false;
            foreach (var o in DragAndDrop.objectReferences)
                if (VRCContentBackend.Current.CanAcceptDragObject(o)) return true;
            return false;
        }

        private int TryAdd(UnityEngine.Object obj)
        {
            if (VRCContentBackend.Current == null) return 0;
            return VRCContentBackend.Current.TryCreateItemFromObject(obj, _ctrl.Queue) != null ? 1 : 0;
        }

        /// <summary>Scans active scene for Avatars, or Assets/ for World scenes with VRCSceneDescriptor.</summary>
        private void ScanAndAddAllFromScene()
        {
            if (VRCContentBackend.Current == null) return;
            var added = VRCContentBackend.Current.ScanItems(_ctrl.Queue);
            if (added.Count > 0) QueuePersistence.Save(_ctrl.Queue);
            Debug.Log(VRCContentBackend.IsWorlds ? L10n.LogScanWorldsDone(added.Count) : L10n.LogScanDone(added.Count));
        }

        /// <summary>Takes out waiting items that became another item's platform override after they were added.</summary>
        private void RemovePlatformVersions()
        {
            VRCContentBackend.Current?.CleanupRedundantItems(_ctrl.Queue);
        }

        // ── Queue row ─────────────────────────────────────────────────────────

        private void DrawRow(UploadQueueItem item, int idx)
        {
            bool active = item.IsActive;
            bool done   = item.status == UploadItemStatus.Success;
            bool failed = item.status == UploadItemStatus.Failed;

            GUIStyle style = active ? _styleRowActive
                           : done   ? _styleRowDone
                           : failed ? _styleRowFailed
                           : _styleRow;

            EditorGUILayout.BeginVertical(style);
            EditorGUILayout.BeginHorizontal();

            // Row number (highlighted while active)
            GUI.color = active ? ColAmber : ColGrey;
            GUILayout.Label($"#{idx + 1}", EditorStyles.centeredGreyMiniLabel, GUILayout.Width(26));
            GUI.color = Color.white;

            // Thumbnail — v1.6.0: click to ping object in Hierarchy
            item.LoadThumbnailPreview();
            // new avatars show their picture larger, to check it before it is uploaded
            bool    isNew     = item.IsFirstUpload && item.status == UploadItemStatus.Pending;
            Vector2 thumbSize = isNew ? new Vector2(96, 72) : new Vector2(40, 40);
            Rect thumbRect = GUILayoutUtility.GetRect(thumbSize.x, thumbSize.y,
                GUILayout.Width(thumbSize.x), GUILayout.Height(thumbSize.y));
            GUI.DrawTexture(thumbRect,
                item.thumbnailPreview != null ? item.thumbnailPreview : Placeholder(),
                ScaleMode.ScaleToFit);
            if (Event.current.type == EventType.MouseDown && thumbRect.Contains(Event.current.mousePosition))
            {
                VRCContentBackend.Current?.PingItem(item);
                Event.current.Use();
            }
            GUILayout.Space(4);

            // Info column
            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            if (isNew)
            {
                GUILayout.Label(L10n.LblAvatarName, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                EditorGUI.BeginChangeCheck();
                item.displayName = EditorGUILayout.TextField(item.displayName);
                if (EditorGUI.EndChangeCheck()) QueuePersistence.Save(_ctrl.Queue);
            }
            else
            {
                GUILayout.Label(item.displayName, EditorStyles.boldLabel);
            }
            // v1.6.0: Show [Online] badge when data was fetched from VRChat API
            if (item.isOnlineDataFetched)
                GUILayout.Label(L10n.LblOnline, new GUIStyle(EditorStyles.miniLabel)
                    { normal = { textColor = ColGreen } });
            if (item.isFetchingOnlineData)
                GUILayout.Label("⏳", EditorStyles.miniLabel);
            if (item.priority == ItemPriority.Urgent)
                GUILayout.Label(L10n.LblUrgent, new GUIStyle(EditorStyles.miniLabel)
                    { normal = { textColor = ColAmber } });
            GUILayout.EndHorizontal();

            string idStr = string.IsNullOrEmpty(item.avatarId) ? L10n.LblNoBlueprintId : item.avatarId;
            GUILayout.Label(idStr, EditorStyles.miniLabel);

            // ── Per-platform status pills (always visible — click a pill to upload just that platform!) ──
            if (item.platforms == null || item.platforms.Count == 0)
                item.EnsurePlatformList(EditorUserBuildSettings.activeBuildTarget);
            DrawPlatformBadges(item);

            // ── Inline warnings ────────────────────────────────────────────
            // No Blueprint ID hint
            if (isNew)
            {
                Color prev = GUI.color;
                GUI.color = ColAmber;
                GUILayout.Label(L10n.LblFirstUploadHint, EditorStyles.miniLabel);
                GUI.color = prev;
            }

            // Duplicate Blueprint ID chip
            if (!string.IsNullOrEmpty(item.avatarId) && item.status == UploadItemStatus.Pending)
            {
                var dupes = _ctrl.Queue.GetDuplicateBlueprintIds();
                if (dupes.Contains(item.avatarId))
                {
                    Color prev = GUI.color;
                    GUI.color = ColRed;
                    GUILayout.Label(L10n.LblDuplicateIdWarning, EditorStyles.miniLabel);
                    GUI.color = prev;
                }
            }

            if (active)
            {
                Rect bar = GUILayoutUtility.GetRect(0, 5, GUILayout.ExpandWidth(true));
                EditorGUI.DrawRect(bar, new Color(0.22f, 0.22f, 0.22f));
                EditorGUI.DrawRect(new Rect(bar.x, bar.y, bar.width * item.uploadProgress, 5), ColGreen);
            }

            string changeLabel = ChangeLabel(item);
            GUI.color = changeLabel == null ? StatusColor(item.status) : item.willSkip == true ? ColGrey : ColAmber;
            GUILayout.Label(changeLabel ?? item.StatusLabel, EditorStyles.miniLabel);
            GUI.color = Color.white;

            // ── Timer chip ───────────────────────────────────────────────
            // Show a live elapsed clock for active items and a frozen final
            // duration once the upload has finished (success / failed / skipped).
            if (!string.IsNullOrEmpty(item.startedAt))
            {
                string dur = item.DurationLabel;
                if (!string.IsNullOrEmpty(dur))
                {
                    Color timerColor = item.IsActive ? ColAmber
                                     : item.status == UploadItemStatus.Success ? ColGreen
                                     : ColGrey;
                    GUI.color = timerColor;
                    GUILayout.Label(L10n.LblElapsedTime(dur), EditorStyles.miniLabel);
                    GUI.color = Color.white;
                }
            }

            if (failed && !string.IsNullOrEmpty(item.lastError))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("  " + item.lastError, EditorStyles.wordWrappedMiniLabel);
                // v1.6.0: Copy error to clipboard
                if (GUILayout.Button(new GUIContent("📋", L10n.TipCopyError),
                    _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(16)))
                {
                    GUIUtility.systemCopyBuffer = item.lastError;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();

            // Individual Upload (▶) + Open in VRChat SDK (↗)
            GUILayout.BeginVertical(GUILayout.Width(28));
            EditorGUI.BeginDisabledGroup(_ctrl.Queue.IsRunning || _ctrl.SwitchingTo != null);
            Color prevBtnCol = GUI.color;
            GUI.color = ColGreen;
            string upTip = item.IsMultiPlatform
                ? L10n.TipUploadSinglePlatforms(item.displayName, string.Join(" + ", item.platforms.Select(UploadQueueItem.ShortPlatformName)))
                : L10n.TipUploadSingle(item.displayName);
            if (GUILayout.Button(new GUIContent("▶", upTip), _styleSmallBtn, GUILayout.Width(26), GUILayout.Height(18)))
            {
                OnUploadSingleClicked(item, null);
            }
            GUI.color = prevBtnCol;
            EditorGUI.EndDisabledGroup();

#if VRC_SDK_VRCSDK3
            Color prevSdkCol = GUI.color;
            GUI.color = ColCyan;
            if (GUILayout.Button(new GUIContent("↗", L10n.TipOpenInSdk(item.displayName)), _styleSmallBtn, GUILayout.Width(26), GUILayout.Height(18)))
            {
                _ = OpenInVrcSdkAsync(item);
            }
            GUI.color = prevSdkCol;
#endif
            GUILayout.EndVertical();

            // Move up / down
            GUILayout.BeginVertical(GUILayout.Width(24));
            EditorGUI.BeginDisabledGroup(idx == 0 || active);
            if (GUILayout.Button("▲", _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(18)))
            { _ctrl.Queue.MoveUp(item); QueuePersistence.Save(_ctrl.Queue); }
            EditorGUI.EndDisabledGroup();

            EditorGUI.BeginDisabledGroup(idx >= _ctrl.Queue.items.Count - 1 || active);
            if (GUILayout.Button("▼", _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(18)))
            { _ctrl.Queue.MoveDown(item); QueuePersistence.Save(_ctrl.Queue); }
            EditorGUI.EndDisabledGroup();
            GUILayout.EndVertical();

            // Urgent toggle + detach ID + remove/cancel
            GUILayout.BeginVertical(GUILayout.Width(24));
            if (item.status == UploadItemStatus.Pending)
            {
                bool urg = item.priority == ItemPriority.Urgent;
                if (GUILayout.Button(
                    new GUIContent(urg ? "↓" : "↑", urg ? L10n.TipCancelUrgent : L10n.TipMarkUrgent),
                    _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(18)))
                {
                    item.priority = urg ? ItemPriority.Normal : ItemPriority.Urgent;
                    QueuePersistence.Save(_ctrl.Queue);
                }

                // v1.6.0: Detach Blueprint ID button
                if (!string.IsNullOrEmpty(item.avatarId))
                {
                    if (GUILayout.Button(
                        new GUIContent("⊘", L10n.TipDetachId),
                        _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(18)))
                    {
                        UploadQueue.DetachSingleItem(item);
                        QueuePersistence.Save(_ctrl.Queue);
                        Debug.Log(L10n.LogDetachedId(item.displayName));
                    }
                }
            }

            if (active)
            {
                if (GUILayout.Button(new GUIContent("✕", L10n.TipCancelItem),
                    _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(18)))
                    _ctrl.CancelCurrentItem();
            }
            else
            {
                if (GUILayout.Button(new GUIContent("✕", L10n.TipRemoveItem),
                    _styleSmallBtn, GUILayout.Width(22), GUILayout.Height(18)))
                { _ctrl.Queue.Remove(item); QueuePersistence.Save(_ctrl.Queue); }
            }
            GUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

#if VRC_SDK_VRCSDK3
        // ── Public / private ─────────────────────────────────────────────────

        private void DrawVisibilityPill(UploadQueueItem item)
        {
            if (string.IsNullOrEmpty(item.onlineReleaseStatus) && !item.isChangingReleaseStatus) return;

            GUILayout.Space(4);
            bool isPublic = item.IsPublic;
            string label = item.isChangingReleaseStatus ? L10n.LblVisibilityChanging
                         : isPublic ? L10n.LblPublic : L10n.LblPrivate;
            bool canChange = _ctrl.CanChangeReleaseStatus(item);
            string tip = !(VRCContentBackend.Current?.CanChangeReleaseStatus ?? false) ? L10n.TipVisibilityWorld
                       : isPublic ? L10n.TipMakePrivate : L10n.TipMakePublic;

            Color prev = GUI.color;
            GUI.color = isPublic ? ColCyan : ColGrey;
            EditorGUI.BeginDisabledGroup(!canChange);
            if (GUILayout.Button(new GUIContent(label, tip), _styleSmallBtn, GUILayout.ExpandWidth(false), GUILayout.Height(16)))
            {
                bool makePublic = !isPublic;
                if (!makePublic || EditorUtility.DisplayDialog(L10n.WindowTitle,
                        L10n.ConfirmMakePublic(item.displayName), L10n.BtnMakePublic, L10n.BtnCancel))
                    _ = SetVisibilitySingleAsync(item, makePublic);
            }
            EditorGUI.EndDisabledGroup();
            GUI.color = prev;
        }

        private async Task SetVisibilitySingleAsync(UploadQueueItem item, bool makePublic)
        {
            string err = await _ctrl.SetReleaseStatusAsync(item, makePublic);
            ShowNotification(new GUIContent(err == null
                ? L10n.NotifyVisibilityChanged(item.displayName, item.onlineReleaseStatus)
                : L10n.NotifyVisibilityFailed(item.displayName, err)));
            Repaint();
        }

        /// <summary>Switches every queued item that passes the current search/filter.</summary>
        private void SetVisibilityForShown(bool makePublic)
        {
            if (!VRC.Core.APIUser.IsLoggedIn)
            {
                ShowNotification(new GUIContent(L10n.ErrNotLoggedInVisibility));
                return;
            }
            string wanted = makePublic ? "public" : "private";
            var targets = _ctrl.Queue.items.Where(i => MatchesFilter(i) && _ctrl.CanChangeReleaseStatus(i)
                && !string.Equals(i.onlineReleaseStatus, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (targets.Count == 0)
            {
                ShowNotification(new GUIContent(L10n.NotifyVisibilityNothing));
                return;
            }
            string names = string.Join("\n", targets.Take(15).Select(i => "• " + i.displayName))
                         + (targets.Count > 15 ? $"\n… +{targets.Count - 15}" : "");
            if (!EditorUtility.DisplayDialog(L10n.WindowTitle,
                    L10n.ConfirmBulkVisibility(targets.Count, makePublic) + "\n\n" + names,
                    makePublic ? L10n.BtnMakePublic : L10n.BtnMakePrivate, L10n.BtnCancel))
                return;
            _ = SetVisibilityBulkAsync(targets, makePublic);
        }

        private async Task SetVisibilityBulkAsync(System.Collections.Generic.List<UploadQueueItem> targets, bool makePublic)
        {
            var (changed, failed) = await _ctrl.SetReleaseStatusAsync(targets, makePublic);
            ShowNotification(new GUIContent(L10n.NotifyBulkVisibility(changed, failed, makePublic)));
            Repaint();
        }
#endif

        private void DrawPlatformBadges(UploadQueueItem item)
        {
            item.SyncUploadedPlatformsFromLegacy();
            bool canClick = !_ctrl.Queue.IsRunning && _ctrl.SwitchingTo == null;

            GUILayout.BeginHorizontal();
            if (item.isWorld)
            {
                bool androidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
                DrawWorldPlatformChip(item, BuildTarget.StandaloneWindows64, item.worldIncludeWindows, canClick, v =>
                {
                    if (!v && !item.worldIncludeQuest) return;
                    item.worldIncludeWindows = v;
                    item.worldPlatformsCustomized = true;
                    item.EnsurePlatformList(EditorUserBuildSettings.activeBuildTarget);
                    item.needsCheck = true;
                    QueuePersistence.Save(_ctrl.Queue);
                });
                if (androidSupported)
                {
                    GUILayout.Space(4);
                    DrawWorldPlatformChip(item, BuildTarget.Android, item.worldIncludeQuest, canClick, v =>
                    {
                        if (!v && !item.worldIncludeWindows) return;
                        item.worldIncludeQuest = v;
                        item.worldPlatformsCustomized = true;
                        item.EnsurePlatformList(EditorUserBuildSettings.activeBuildTarget);
                        item.needsCheck = true;
                        QueuePersistence.Save(_ctrl.Queue);
                    });
                }
            }
            else
            {
                foreach (var platform in item.platforms)
                {
                    DrawPlatformPill(item, platform, enabledForBatch: true, canClick);
                }
            }

#if VRC_SDK_VRCSDK3
            if (!item.IsFirstUpload)
            {
                GUILayout.Space(4);
                if (item.onlinePlatforms != null && item.onlinePlatforms.Count > 0)
                {
                    bool allLive = item.platforms.All(p => item.onlinePlatforms.Contains(UploadQueueItem.ShortPlatformName(p)));
                    Color prev = GUI.color;
                    GUI.color = allLive ? ColGreen : ColAmber;
                    string liveText = L10n.LblLivePlatforms(string.Join(", ", item.onlinePlatforms));
                    GUILayout.Label(new GUIContent(liveText,
                        allLive ? L10n.TipLiveAll : L10n.TipLivePartial),
                        EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                    GUI.color = prev;
                }
                else if (item.isOnlineDataFetched)
                {
                    Color prev = GUI.color;
                    GUI.color = ColAmber;
                    GUILayout.Label(L10n.LblLiveNone, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
                    GUI.color = prev;
                }

                EditorGUI.BeginDisabledGroup(item.isFetchingOnlineData);
                if (GUILayout.Button(new GUIContent("↻", L10n.TipRefreshLive),
                    _styleSmallBtn, GUILayout.Width(18), GUILayout.Height(16)))
                {
                    VRCBatchUploadController.FetchOnlineDataAsync(item, force: true);
                }
                EditorGUI.EndDisabledGroup();

                DrawVisibilityPill(item);
            }
#endif
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void DrawWorldPlatformChip(UploadQueueItem item, BuildTarget platform, bool included, bool canClick, Action<bool> onToggle)
        {
            EditorGUI.BeginDisabledGroup(!canClick);
            bool next = GUILayout.Toggle(included, GUIContent.none, GUILayout.Width(14), GUILayout.Height(17));
            if (next != included) onToggle(next);
            EditorGUI.EndDisabledGroup();

            DrawPlatformPill(item, platform, included, canClick);
        }

        private void DrawPlatformPill(UploadQueueItem item, BuildTarget platform, bool enabledForBatch, bool canClick)
        {
            bool isBuildingThis = item.IsActive && item.activePlatform.HasValue && item.activePlatform.Value == platform;
            bool isFailedThis   = item.failedPlatforms != null && item.failedPlatforms.Contains(platform);
            bool isUploadedRun  = item.uploadedPlatforms != null && item.uploadedPlatforms.Contains(platform);
            bool needsUp = true;
            bool hasChangeInfo  = item.platformWillUpload != null && item.platformWillUpload.TryGetValue(platform, out needsUp);
            bool isUpToDate     = _ctrl.Queue.IsRunning
                ? isUploadedRun
                : (hasChangeInfo ? !needsUp : isUploadedRun);

            string shortName = UploadQueueItem.ShortPlatformName(platform);
            string icon;
            Color  col;
            string stateDesc;
            if (!enabledForBatch && !isBuildingThis)
            {
                icon = "—"; col = ColGrey; stateDesc = "Excluded from batch (check box to include, or click pill to upload once)";
            }
            else if (isBuildingThis)
            {
                icon = "⟳"; col = ColCyan; stateDesc = L10n.PlatformStateUploading;
            }
            else if (isFailedThis)
            {
                icon = "✗"; col = ColRed; stateDesc = L10n.PlatformStateFailed;
            }
            else if (isUpToDate)
            {
                icon = "✓"; col = ColGreen; stateDesc = L10n.PlatformStateUpToDate;
            }
            else
            {
                icon = "↑"; col = ColAmber; stateDesc = L10n.PlatformStatePending;
            }

            EditorGUI.BeginDisabledGroup(!canClick);
            Color prev = GUI.color;
            GUI.color = col;
            var content = new GUIContent($"{shortName} {icon}", $"{UploadQueueItem.PlatformName(platform)}: {stateDesc}");
            if (GUILayout.Button(content, _styleSmallBtn, GUILayout.Height(17), GUILayout.ExpandWidth(false)))
            {
                if (item.isWorld && !item.platforms.Contains(platform))
                    item.platforms.Add(platform);
                OnUploadSingleClicked(item, platform);
            }
            GUI.color = prev;
            EditorGUI.EndDisabledGroup();
        }

        private void OnUploadSingleClicked(UploadQueueItem item, BuildTarget? onlyPlatform)
        {
            if (item == null || _ctrl.Queue.IsRunning || _ctrl.SwitchingTo != null) return;
#if VRC_SDK_VRCSDK3
            if (item.PickUpBlueprintId())
                VRCBatchUploadController.FetchOnlineDataAsync(item);
#endif
            if (item.IsFirstUpload)
            {
                if (string.IsNullOrWhiteSpace(item.displayName))
                {
                    EditorUtility.DisplayDialog(L10n.WarnNoBlueprintTitle, L10n.ErrNoName, L10n.DialogOk);
                    return;
                }
                if (!EditorUtility.DisplayDialog(
                    L10n.WarnNoBlueprintTitle,
                    L10n.ConfirmCreateSingleAvatar(item.displayName),
                    L10n.BtnCreateNewAvatars, L10n.DialogCancel))
                    return;
            }
            _ = _ctrl.StartSingleItem(item, onlyPlatform);
        }

#if VRC_SDK_VRCSDK3
        public static async Task OpenInVrcSdkAsync(UploadQueueItem item)
        {
            if (VRCContentBackend.Current != null)
                await VRCContentBackend.Current.OpenInVrcSdkAsync(item);
        }
#endif

        // =====================================================================
        // Log tab
        // =====================================================================

        private void DrawLogTab()
        {
            GUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label(L10n.LogEntryCount(_ctrl.Logger.Entries.Count), EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(L10n.BtnClear, EditorStyles.toolbarButton, GUILayout.Width(50)))
                _ctrl.Logger.Clear();
            if (GUILayout.Button(L10n.BtnExportTxt, EditorStyles.toolbarButton, GUILayout.Width(76)))
                ExportLog();
            GUILayout.EndHorizontal();

            _logScroll = GUILayout.BeginScrollView(_logScroll);
            if (_ctrl.Logger.Entries.Count == 0)
            {
                GUILayout.Label(L10n.LogNoEntries, EditorStyles.centeredGreyMiniLabel);
            }
            else
            {
                foreach (var e in _ctrl.Logger.Entries)
                {
                    bool ok = e.status == "Success";
                    EditorGUILayout.BeginVertical("box");
                    EditorGUILayout.BeginHorizontal();
                    Color prev = GUI.color;
                    GUI.color = ok ? ColGreen : e.status == "Failed" ? ColRed : ColGrey;
                    GUILayout.Label(ok ? "✓" : "✗", GUILayout.Width(14));
                    GUI.color = prev;
                    GUILayout.Label(e.displayName, EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label(e.timestamp, EditorStyles.miniLabel);
                    EditorGUILayout.EndHorizontal();
                    GUILayout.Label(L10n.LogIdDuration(e.avatarId, e.durationSeconds), EditorStyles.miniLabel);
                    if (!string.IsNullOrEmpty(e.message))
                        GUILayout.Label(e.message, EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.EndVertical();
                }
            }
            GUILayout.EndScrollView();
        }

        // =====================================================================
        // Settings tab
        // =====================================================================

        private void DrawSettingsTab()
        {
            GUILayout.Space(8);

            // ── Language selector ─────────────────────────────────────────
            EditorGUILayout.LabelField(L10n.SettingsLangTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Language / 言語 / 语言 / 한국어", GUILayout.Width(200));

            int currentIdx = (int)L10n.Language;
            int newIdx = EditorGUILayout.Popup(currentIdx, L10n.LanguageDisplayNames, GUILayout.Width(130));
            if (newIdx != currentIdx)
            {
                L10n.Language = (AppLanguage)newIdx;
                // Immediately refresh the window title and force a full repaint
                RefreshWindowTitle();
                _stylesReady = false; // force style rebuild in case font metrics shift
                Repaint();
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("Language change takes effect immediately.", MessageType.None);
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // ── Upload settings ───────────────────────────────────────────
            EditorGUILayout.LabelField(L10n.SettingsUploadTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");

            if (VRCContentBackend.IsWorlds)
            {
                EditorGUILayout.LabelField(L10n.SettingsWorldPlatformsTitle, EditorStyles.miniBoldLabel);
                bool pc    = VRCContentBackend.WorldUploadWindows;
                bool quest = VRCContentBackend.WorldUploadQuest;
                bool androidInstalled = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);

                bool newPc = EditorGUILayout.ToggleLeft(L10n.SettingsWorldPC, pc);
                EditorGUI.BeginDisabledGroup(!androidInstalled);
                bool newQuest = EditorGUILayout.ToggleLeft(L10n.SettingsWorldQuest, androidInstalled && quest);
                EditorGUI.EndDisabledGroup();

                if (newPc != pc || newQuest != quest)
                {
                    if (!newPc && !newQuest) newPc = true;
                    VRCContentBackend.WorldUploadWindows = newPc;
                    VRCContentBackend.WorldUploadQuest   = newQuest;
                    foreach (var it in _ctrl.Queue.items)
                    {
                        if (!it.isWorld) continue;
                        it.EnsurePlatformList(EditorUserBuildSettings.activeBuildTarget);
                        it.needsCheck = true;
                    }
                    QueuePersistence.Save(_ctrl.Queue);
                }
                GUILayout.Space(6);
            }

            _ctrl.CountdownTotalSeconds = EditorGUILayout.IntField(
                L10n.SettingsCountdownLabel, _ctrl.CountdownTotalSeconds);
            if (_ctrl.CountdownTotalSeconds < 0) _ctrl.CountdownTotalSeconds = 0;
            
            GUILayout.Space(4);

            _ctrl.AudioFeedbackEnabled = EditorGUILayout.ToggleLeft(
                L10n.SettingsAudioFeedback, _ctrl.AudioFeedbackEnabled);

            GUILayout.Space(4);

            // v1.6.0: Auto-disable scene object on success
            _ctrl.AutoDisableOnSuccess = EditorGUILayout.ToggleLeft(
                L10n.SettingsAutoDisableOnSuccess, _ctrl.AutoDisableOnSuccess);
            if (_ctrl.AutoDisableOnSuccess)
                EditorGUILayout.HelpBox(L10n.SettingsAutoDisableHint, MessageType.None);

            EditorGUILayout.HelpBox(L10n.SettingsRetryInfo, MessageType.Info);
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // ── Auto-Description Versioning ───────────────────────────────
            EditorGUILayout.LabelField(L10n.SettingsDescSuffixTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(L10n.SettingsDescSuffixLabel, GUILayout.Width(160));
            string newSuffix = EditorGUILayout.TextField(_ctrl.DescriptionSuffix);
            if (newSuffix != _ctrl.DescriptionSuffix)
                _ctrl.DescriptionSuffix = newSuffix;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(L10n.SettingsDescSuffixHint, MessageType.Info);
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // ── v1.6.0: Webhook push notification ─────────────────────────
            EditorGUILayout.LabelField(L10n.SettingsWebhookTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(L10n.SettingsWebhookUrlLabel, GUILayout.Width(100));
            string newUrl = EditorGUILayout.TextField(_ctrl.WebhookUrl);
            if (newUrl != _ctrl.WebhookUrl)
                _ctrl.WebhookUrl = newUrl;
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(_ctrl.WebhookUrl));
            if (GUILayout.Button(L10n.BtnTestWebhook, GUILayout.Width(80), GUILayout.Height(22)))
            {
                _ = TestWebhookAsync(_ctrl.WebhookUrl);
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(L10n.SettingsWebhookHint, MessageType.Info);
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // ── Data management ───────────────────────────────────────────
            EditorGUILayout.LabelField(L10n.SettingsDataTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");
            if (GUILayout.Button(L10n.BtnClearPersistData, GUILayout.Height(24)))
            {
                if (EditorUtility.DisplayDialog(
                    L10n.DialogClearTitle, L10n.DialogClearMsg,
                    L10n.DialogOk, L10n.DialogCancel))
                { QueuePersistence.Clear(); _ctrl.Queue.Clear(); }
            }
            if (GUILayout.Button(L10n.BtnExportUploadLog, GUILayout.Height(24)))
                ExportLog();
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);

            // ── About ─────────────────────────────────────────────────────
            EditorGUILayout.LabelField(L10n.SettingsAboutTitle, EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical("box");

            GUILayout.Label("VRC Batch Uploader  v1.8.0", EditorStyles.boldLabel);
            GUILayout.Label(L10n.VersionDesc, EditorStyles.miniLabel);

            GUILayout.Space(6);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(L10n.BtnGitHub, GUILayout.Height(24)))
                Application.OpenURL("https://github.com/ethanp4/vrc-batch-uploader");
            if (GUILayout.Button(L10n.BtnAuthor, GUILayout.Height(24)))
                Application.OpenURL("https://github.com/steinlogic");
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(6);

            EditorGUILayout.HelpBox(L10n.Disclaimer, MessageType.Warning);

            EditorGUILayout.EndVertical();
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private void ExportLog()
        {
            string p = EditorUtility.SaveFilePanel(L10n.ExportLogTitle, "", "VRC_UploadLog", "txt");
            if (!string.IsNullOrEmpty(p)) { _ctrl.Logger.ExportToFile(p); EditorUtility.RevealInFinder(p); }
        }

        private static async Task TestWebhookAsync(string url)
        {
            try
            {
                await WebhookNotifier.SendAsync(url, L10n.WebhookTestMsg);
                Debug.Log(L10n.LogWebhookTestOk);
            }
            catch (Exception ex)
            {
                Debug.LogWarning(L10n.LogWebhookTestFailed(ex.Message));
            }
        }

        private Color StatusColor(UploadItemStatus s) => s switch
        {
            UploadItemStatus.Success   => ColGreen,
            UploadItemStatus.Building  => ColAmber,
            UploadItemStatus.Uploading => ColAmber,
            UploadItemStatus.Failed    => ColRed,
            UploadItemStatus.Skipped   => ColGrey,
            _                          => Color.white
        };

        private Texture2D Placeholder()
        {
            if (_thumbPlaceholder) return _thumbPlaceholder;
            _thumbPlaceholder = new Texture2D(40, 40);
            var px = new Color[40 * 40];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.20f, 0.20f, 0.20f);
            _thumbPlaceholder.SetPixels(px);
            _thumbPlaceholder.Apply();
            return _thumbPlaceholder;
        }

        private void BuildStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _styleHeader = new GUIStyle(EditorStyles.boldLabel)
                { fontSize = 14, normal = { textColor = Color.white } };

            _styleRow = new GUIStyle("box")
                { margin = new RectOffset(4, 4, 2, 2), padding = new RectOffset(4, 4, 4, 4) };

            _styleRowActive = new GUIStyle(_styleRow);
            _styleRowActive.normal.background = MakeTex(new Color(0.16f, 0.24f, 0.16f));

            _styleRowDone = new GUIStyle(_styleRow);
            _styleRowDone.normal.background = MakeTex(new Color(0.14f, 0.20f, 0.14f));

            _styleRowFailed = new GUIStyle(_styleRow);
            _styleRowFailed.normal.background = MakeTex(new Color(0.24f, 0.14f, 0.14f));

            _styleSmallBtn = new GUIStyle(EditorStyles.miniButton)
                { padding = new RectOffset(1, 1, 0, 0), fontSize = 10 };
        }

        private static Texture2D MakeTex(Color col)
        {
            var t = new Texture2D(2, 2);
            t.SetPixels(new[] { col, col, col, col });
            t.Apply();
            return t;
        }
    }
}
// VRCBatchUploadQueue.cs
// Data models and persistence for VRC Batch Upload Tool
// Compatible with VRChat SDK 3.x and Unity 2022.3 LTS+
// v1.6.0 — Sort by Hierarchy, Detach IDs, Missing Script check

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using Object = UnityEngine.Object;

namespace VRCBatchUploader
{
    // ─── Enums ────────────────────────────────────────────────────────────────

    public enum UploadItemStatus
    {
        Pending,    // Waiting in queue
        Building,   // Currently compiling
        Uploading,  // Currently uploading to VRChat
        Success,    // Finished successfully
        Failed,     // Encountered an error (with retry logic)
        Skipped     // Manually skipped by user
    }

    public enum ItemPriority
    {
        Normal,
        Urgent   // Inserted at front of queue
    }

    // ─── UploadQueueItem ──────────────────────────────────────────────────────

    [Serializable]
    public class UploadQueueItem
    {
        // Identity
        public string guid;                    // Unique item ID (internal)
        public string avatarObjectPath;        // Scene hierarchy path to the avatar GameObject
        public string avatarId;                // VRChat Blueprint ID (avtr_xxxx)
        public string displayName;             // Avatar name pulled from PipelineManager
        public string thumbnailPath;           // Absolute path to thumbnail PNG

        // State
        public UploadItemStatus status = UploadItemStatus.Pending;
        public ItemPriority priority = ItemPriority.Normal;
        public int retryCount = 0;
        public const int MaxRetries = 3;

        // Platforms to upload for, in order, and per-platform progress
        public List<BuildTarget> platforms = new List<BuildTarget>();
        public int platformsUploaded;
        public List<BuildTarget> uploadedPlatforms = new List<BuildTarget>();
        public List<BuildTarget> failedPlatforms   = new List<BuildTarget>();

        // What the avatar looked like when its upload began, and whether it was skipped for being the same as last time
        public string fingerprint;
        public bool isUnchanged;

        // Metrics
        public string startedAt;
        public string finishedAt;
        public float uploadProgress;           // 0–1
        public string lastError;

        // Non-serialized runtime reference
        [NonSerialized] public GameObject avatarGameObject;
        [NonSerialized] public Texture2D thumbnailPreview;
        [NonSerialized] public BuildTarget? activePlatform;
        [NonSerialized] public Dictionary<BuildTarget, bool> platformWillUpload = new Dictionary<BuildTarget, bool>();

        // Persisted across domain reloads (e.g. Android <-> Windows switch) so "Live: Win, Quest" never vanishes
        public List<string> onlinePlatforms = new List<string>();

        // Whether Start would skip it, shown in the list. Null when it isn't known.
        [NonSerialized] public bool? willSkip;
        [NonSerialized] public bool  needsCheck = true;

        /// <summary>Start decides by its changes whether this one is uploaded.</summary>
        public bool IsCheckedForChanges
            => status == UploadItemStatus.Pending || status == UploadItemStatus.Success || isUnchanged;

        /// <summary>Works out per-platform change status and willSkip without changing the queue.</summary>
        public void CheckForChanges(BuildTarget singlePlatform)
        {
            needsCheck = false;
            willSkip   = null;
            if (!TryResolveGameObject()) return;
            EnsurePlatformList(singlePlatform);

            if (platformWillUpload == null) platformWillUpload = new Dictionary<BuildTarget, bool>();
            platformWillUpload.Clear();

            bool anyChanged = false;
            foreach (var p in platforms)
            {
                string fp = AvatarFingerprint.ComputeForPlatform(this, p, out bool hasUnsaved);
                bool unchanged = !IsFirstUpload && !hasUnsaved && UploadRecords.IsPlatformUnchanged(this, p, fp);
                bool needsUp = !unchanged;
                platformWillUpload[p] = needsUp;
                if (needsUp) anyChanged = true;
            }
            if (IsCheckedForChanges)
                willSkip = !anyChanged;
        }

        // ── Online data fetch state (v1.6.0) ─────────────────────────────
        public bool   isOnlineDataFetched;                     // persisted across platform-switch reloads
        [NonSerialized] public bool isFetchingOnlineData;      // true while async fetch in progress
        public string onlineDisplayName;                       // real name from VRChat API

        public UploadQueueItem() { }

        public UploadQueueItem(GameObject avatarGO, string blueprintId, string name, string thumbPath)
        {
            guid             = Guid.NewGuid().ToString("N");
            avatarGameObject = avatarGO;
            avatarObjectPath = GetHierarchyPath(avatarGO);
            avatarId         = blueprintId ?? string.Empty;
            displayName      = name ?? avatarGO.name;
            thumbnailPath    = thumbPath ?? string.Empty;
            status           = UploadItemStatus.Pending;
        }

        /// <summary>Returns full scene hierarchy path for the GameObject.</summary>
        public static string GetHierarchyPath(GameObject go)
        {
            if (go == null) return string.Empty;
            var path = go.name;
            var t = go.transform.parent;
            while (t != null) { path = t.name + "/" + path; t = t.parent; }
            return path;
        }

        /// <summary>Try to re-resolve the GameObject from scene path after domain reload.</summary>
        public bool TryResolveGameObject()
        {
            if (avatarGameObject != null) return true;
            if (string.IsNullOrEmpty(avatarObjectPath)) return false;

            var parts = avatarObjectPath.Split('/');
            GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            GameObject current = null;
            foreach (var root in roots)
                if (root.name == parts[0]) { current = root; break; }

            if (current == null) return false;
            for (int i = 1; i < parts.Length; i++)
            {
                var child = current.transform.Find(parts[i]);
                if (child == null) return false;
                current = child.gameObject;
            }
            avatarGameObject = current;
            return true;
        }

        public bool IsMultiPlatform => platforms.Count > 1;

        public void SyncUploadedPlatformsFromLegacy()
        {
            if (uploadedPlatforms == null) uploadedPlatforms = new List<BuildTarget>();
            if (failedPlatforms == null)   failedPlatforms   = new List<BuildTarget>();
            if (uploadedPlatforms.Count == 0 && platformsUploaded > 0 && platforms != null)
            {
                for (int i = 0; i < Math.Min(platformsUploaded, platforms.Count); i++)
                    if (!uploadedPlatforms.Contains(platforms[i]))
                        uploadedPlatforms.Add(platforms[i]);
            }
        }

        public List<BuildTarget> GetRemainingPlatforms()
        {
            SyncUploadedPlatformsFromLegacy();
            var remaining = new List<BuildTarget>();
            if (platforms == null) return remaining;
            foreach (var p in platforms)
                if (!uploadedPlatforms.Contains(p))
                    remaining.Add(p);
            return remaining;
        }

        public bool HasRemainingPlatform(BuildTarget target)
        {
            var remaining = GetRemainingPlatforms();
            if (!remaining.Contains(target)) return false;
            // First upload creates the avatar record on Windows first (matches VRCSDK)
            if (IsFirstUpload && target != BuildTarget.StandaloneWindows64 && remaining.Contains(BuildTarget.StandaloneWindows64))
                return false;
            return true;
        }

        public BuildTarget NextPlatform
        {
            get
            {
                var remaining = GetRemainingPlatforms();
                if (remaining.Count == 0)
                    return platforms != null && platforms.Count > 0 ? platforms[0] : EditorUserBuildSettings.activeBuildTarget;
                if (IsFirstUpload && remaining.Contains(BuildTarget.StandaloneWindows64))
                    return BuildTarget.StandaloneWindows64;
                var active = EditorUserBuildSettings.activeBuildTarget;
                if (remaining.Contains(active))
                    return active;
                return remaining[0];
            }
        }

        /// <summary>
        /// Refreshes the configured platform list (Windows + any PerPlatformOverrides) while preserving
        /// per-platform progress on a partially uploaded item.
        /// </summary>
        public void EnsurePlatformList(BuildTarget singlePlatform)
        {
            SyncUploadedPlatformsFromLegacy();
            var discovered = new List<BuildTarget> { singlePlatform };
#if VRC_SDK_VRCSDK3
            if (TryResolveGameObject())
            {
                var overrides = VRC.SDK3A.Editor.PerPlatformOverrides.GetPlatformOverrides(avatarGameObject);
                if (overrides != null && overrides.Exists(o => o.avatar != null))
                {
                    discovered = new List<BuildTarget> { BuildTarget.StandaloneWindows64 };
                    foreach (var platformOverride in overrides)
                        if (platformOverride.avatar != null && !discovered.Contains(platformOverride.platform))
                            discovered.Add(platformOverride.platform);
                }
            }
#endif
            platforms = discovered;
            uploadedPlatforms.RemoveAll(p => !platforms.Contains(p));
            failedPlatforms.RemoveAll(p => !platforms.Contains(p));
            platformsUploaded = uploadedPlatforms.Count;
        }

        /// <summary>
        /// An avatar with other versions set under the SDK's platform overrides is uploaded for Windows and for each of
        /// those platforms, any other avatar only for singlePlatform. Always refreshes discovered overrides so newly
        /// linked Android/Quest versions are never missed, while preserving partial progress on an in-flight upload.
        /// </summary>
        public void SetUpPlatforms(BuildTarget singlePlatform)
        {
            SyncUploadedPlatformsFromLegacy();
            bool hadCompletedAll = platforms != null && platforms.Count > 0 && uploadedPlatforms.Count >= platforms.Count;
            if (hadCompletedAll)
            {
                uploadedPlatforms.Clear();
                failedPlatforms.Clear();
                platformsUploaded = 0;
            }
            // Always refresh PerPlatformOverrides (EnsurePlatformList preserves any remaining partial uploadedPlatforms)
            EnsurePlatformList(singlePlatform);
        }

        public static string PlatformName(BuildTarget platform)
            => platform == BuildTarget.StandaloneWindows64 ? "Windows" : platform.ToString();

        public static string ShortPlatformName(BuildTarget platform) => platform switch
        {
            BuildTarget.StandaloneWindows64 => "Win",
            BuildTarget.Android             => "Quest",
            BuildTarget.iOS                 => "iOS",
            _                               => platform.ToString()
        };

        /// <summary>True when the avatar has no Blueprint ID yet, so uploading it creates a new avatar.</summary>
        public bool IsFirstUpload => string.IsNullOrEmpty(avatarId);

#if VRC_SDK_VRCSDK3
        /// <summary>Takes over a Blueprint ID the avatar got outside this tool. Returns true if there was one.</summary>
        public bool PickUpBlueprintId()
        {
            if (!IsFirstUpload || !TryResolveGameObject()) return false;
            var pipeline = avatarGameObject.GetComponent<VRC.Core.PipelineManager>();
            if (pipeline == null || string.IsNullOrEmpty(pipeline.blueprintId)) return false;
            avatarId = pipeline.blueprintId;
            return true;
        }

        /// <summary>Takes a new close-up picture of the avatar and shows it in the queue.</summary>
        public void CaptureThumbnail()
        {
            if (!TryResolveGameObject()) return;
            thumbnailPath = VRCAvatarThumbnail.Capture(avatarGameObject, guid);
            if (thumbnailPreview != null) Object.DestroyImmediate(thumbnailPreview);
            thumbnailPreview = null;
            LoadThumbnailPreview();
        }
#endif

        /// <summary>Load thumbnail preview texture for display in the UI.</summary>
        public void LoadThumbnailPreview()
        {
            if (thumbnailPreview != null) return;
            if (!string.IsNullOrEmpty(thumbnailPath) && File.Exists(thumbnailPath))
            {
                var tex = new Texture2D(2, 2);
                tex.LoadImage(File.ReadAllBytes(thumbnailPath));
                thumbnailPreview = tex;
            }
        }

        /// <summary>
        /// True when the item has been marked <see cref="UploadItemStatus.Failed"/>
        /// and still has retry attempts remaining.
        /// The <c>status == Failed</c> guard prevents accidental retry of Pending / Active items
        /// from UI code.  The upload pipeline sets status to Failed first before evaluating this.
        /// </summary>
        public bool CanRetry  => retryCount < MaxRetries && status == UploadItemStatus.Failed;
        public bool IsActive  => status == UploadItemStatus.Building || status == UploadItemStatus.Uploading;
        public bool IsFinished => status == UploadItemStatus.Success  || status == UploadItemStatus.Failed || status == UploadItemStatus.Skipped;

        /// <summary>Checks whether the resolved GameObject (or its children) has any null/missing MonoBehaviour components.</summary>
        public bool HasMissingScripts()
        {
            if (avatarGameObject == null) return false;
            foreach (var comp in avatarGameObject.GetComponentsInChildren<Component>(true))
            {
                if (comp == null) return true;   // null entry = Missing Script
            }
            return false;
        }

        // ── Timer helpers ────────────────────────────────────────────────────

        /// <summary>
        /// Seconds since the upload started.
        /// Live (counts up) while IsActive; frozen once finishedAt is set.
        /// Returns 0 if the item has never started.
        /// </summary>
        public float ElapsedSeconds
        {
            get
            {
                if (string.IsNullOrEmpty(startedAt)) return 0f;
                if (!DateTime.TryParse(startedAt, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.RoundtripKind, out var start)) return 0f;
                DateTime end = DateTime.Now;
                if (!string.IsNullOrEmpty(finishedAt) &&
                    DateTime.TryParse(finishedAt, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.RoundtripKind, out var fin))
                    end = fin;
                return (float)(end - start).TotalSeconds;
            }
        }

        /// <summary>Human-readable elapsed/total time, e.g. "45s" or "2m 03s".</summary>
        public string DurationLabel
        {
            get
            {
                if (string.IsNullOrEmpty(startedAt)) return string.Empty;
                float s = ElapsedSeconds;
                if (s < 0) s = 0;
                int totalSec = (int)s;
                if (totalSec < 60) return $"{totalSec}s";
                return $"{totalSec / 60}m {totalSec % 60:D2}s";
            }
        }

        /// <summary>Localized status label — reflects the current language setting.</summary>
        public string StatusLabel => status switch
        {
            UploadItemStatus.Pending   => L10n.StatusPending,
            UploadItemStatus.Building  => L10n.StatusBuilding,
            UploadItemStatus.Uploading => L10n.StatusUploading,
            UploadItemStatus.Success   => L10n.StatusSuccess,
            UploadItemStatus.Failed    => L10n.StatusFailed(retryCount, MaxRetries),
            UploadItemStatus.Skipped   => isUnchanged ? L10n.StatusUnchanged : L10n.StatusSkipped,
            _                          => L10n.StatusUnknown
        };
    }

    // ─── UploadQueue ──────────────────────────────────────────────────────────

    [Serializable]
    public class UploadQueue
    {
        public List<UploadQueueItem> items = new List<UploadQueueItem>();

        public bool IsPaused { get; set; }
        public bool IsRunning { get; set; }

        // ── Pending items (in order, Urgent first) ──────────────────────────
        public List<UploadQueueItem> PendingItems()
        {
            var urgent = items.FindAll(i => i.priority == ItemPriority.Urgent  && i.status == UploadItemStatus.Pending);
            var normal = items.FindAll(i => i.priority == ItemPriority.Normal  && i.status == UploadItemStatus.Pending);
            urgent.AddRange(normal);
            return urgent;
        }

        public UploadQueueItem ActiveItem => items.Find(i => i.IsActive);
        public bool HasPending            => PendingItems().Count > 0;

        // ── Mutations ───────────────────────────────────────────────────────
        public void Add(UploadQueueItem item)  => items.Add(item);
        public void Remove(UploadQueueItem item) => items.Remove(item);
        public void Clear() => items.Clear();

        public void MoveUp(UploadQueueItem item)
        {
            int idx = items.IndexOf(item);
            if (idx > 0) { items.RemoveAt(idx); items.Insert(idx - 1, item); }
        }

        public void MoveDown(UploadQueueItem item)
        {
            int idx = items.IndexOf(item);
            if (idx >= 0 && idx < items.Count - 1) { items.RemoveAt(idx); items.Insert(idx + 1, item); }
        }

        public void MarkUrgent(UploadQueueItem item) => item.priority = ItemPriority.Urgent;

        public void ResetFailed()
        {
            foreach (var i in items)
                if (i.status == UploadItemStatus.Failed)
                {
                    i.status = UploadItemStatus.Pending;
                    i.retryCount = 0;
                    i.lastError = null;
                    i.failedPlatforms?.Clear();
                    // Keep uploadedPlatforms so already-succeeded platforms don't re-upload!
                }
        }

        public void ResetAll()
        {
            foreach (var i in items)
                if (i.IsFinished) Requeue(i);
        }

        private static void Requeue(UploadQueueItem i)
        {
            i.status = UploadItemStatus.Pending;
            i.retryCount = 0;
            i.lastError = null;
            i.uploadProgress = 0;
            i.platformsUploaded = 0;
            i.uploadedPlatforms?.Clear();
            i.failedPlatforms?.Clear();
            i.isUnchanged = false;
        }

        /// <summary>
        /// Skips avatars (and individual platforms!) that are unchanged since their last upload,
        /// and requeues only the platforms that actually changed.
        /// </summary>
        public void SelectChanged(BuildTarget singlePlatform)
        {
            var candidates = items.FindAll(i => i.IsCheckedForChanges);
            // edits that are only in memory don't show in the files yet
            AssetDatabase.SaveAssets();
            try
            {
                for (int index = 0; index < candidates.Count; index++)
                {
                    var item = candidates[index];
                    EditorUtility.DisplayProgressBar(L10n.WindowTitle, L10n.LblCheckingChanges(item.displayName), (float)index / candidates.Count);
                    if (!item.TryResolveGameObject()) continue;

                    item.EnsurePlatformList(singlePlatform);
                    var unchangedPlatforms = new List<BuildTarget>();
                    var changedPlatforms   = new List<BuildTarget>();
                    foreach (var p in item.platforms)
                    {
                        string fp = AvatarFingerprint.ComputeForPlatform(item, p, out bool hasUnsaved);
                        if (!item.IsFirstUpload && !hasUnsaved && UploadRecords.IsPlatformUnchanged(item, p, fp))
                            unchangedPlatforms.Add(p);
                        else
                            changedPlatforms.Add(p);
                    }

                    if (changedPlatforms.Count > 0)
                    {
                        if (item.status != UploadItemStatus.Pending) Requeue(item);
                        // Pre-mark already-unchanged platforms as done so we don't needlessly re-upload or switch platforms!
                        item.uploadedPlatforms = new List<BuildTarget>(unchangedPlatforms);
                        item.platformsUploaded = item.uploadedPlatforms.Count;
                        item.isUnchanged = false;
                        if (item.platformWillUpload == null) item.platformWillUpload = new Dictionary<BuildTarget, bool>();
                        foreach (var p in unchangedPlatforms) item.platformWillUpload[p] = false;
                        foreach (var p in changedPlatforms)   item.platformWillUpload[p] = true;
                        item.willSkip = false;
                    }
                    else if (item.status == UploadItemStatus.Pending)
                    {
                        item.status      = UploadItemStatus.Skipped;
                        item.isUnchanged = true;
                        item.uploadedPlatforms = new List<BuildTarget>(item.platforms);
                        item.platformsUploaded = item.uploadedPlatforms.Count;
                        if (item.platformWillUpload == null) item.platformWillUpload = new Dictionary<BuildTarget, bool>();
                        foreach (var p in item.platforms) item.platformWillUpload[p] = false;
                        item.willSkip = true;
                    }
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // Statistics
        public int TotalCount   => items.Count;
        public int PendingCount => items.FindAll(i => i.status == UploadItemStatus.Pending).Count;
        public int SuccessCount => items.FindAll(i => i.status == UploadItemStatus.Success).Count;
        public int FailedCount  => items.FindAll(i => i.status == UploadItemStatus.Failed).Count;

        // ── Duplicate Blueprint ID detection ────────────────────────────────

        /// <summary>
        /// Returns the list of Blueprint IDs that appear more than once in the queue
        /// among Pending items only (non-empty IDs only).
        /// </summary>
        public List<string> GetDuplicateBlueprintIds()
        {
            var seen     = new System.Collections.Generic.HashSet<string>();
            var dupes    = new List<string>();
            foreach (var item in items)
            {
                if (item.status != UploadItemStatus.Pending) continue;
                if (string.IsNullOrEmpty(item.avatarId))     continue;
                if (!seen.Add(item.avatarId) && !dupes.Contains(item.avatarId))
                    dupes.Add(item.avatarId);
            }
            return dupes;
        }

        /// <summary>
        /// Returns Pending items that have no Blueprint ID assigned.
        /// </summary>
        public List<UploadQueueItem> GetNoBlueprintPendingItems()
            => items.FindAll(i => i.status == UploadItemStatus.Pending
                               && string.IsNullOrEmpty(i.avatarId));

        // ── v1.6.0: Sort by Hierarchy order ──────────────────────────────

        /// <summary>
        /// Sorts the queue by each item's transform sibling index (root-level)
        /// and then by the full hierarchy path for deeper objects.
        /// Items that cannot be resolved stay at the end.
        /// </summary>
        public void SortByHierarchy()
        {
            items.Sort((a, b) =>
            {
                // Resolve GameObjects
                a.TryResolveGameObject();
                b.TryResolveGameObject();

                // Items without a GameObject sink to the bottom
                if (a.avatarGameObject == null && b.avatarGameObject == null) return 0;
                if (a.avatarGameObject == null) return 1;
                if (b.avatarGameObject == null) return -1;

                // Compare by full hierarchy depth path using sibling indices
                return CompareHierarchyDepth(a.avatarGameObject.transform, b.avatarGameObject.transform);
            });
        }

        private static int CompareHierarchyDepth(Transform a, Transform b)
        {
            var pathA = GetSiblingPath(a);
            var pathB = GetSiblingPath(b);
            int len = System.Math.Min(pathA.Count, pathB.Count);
            for (int i = 0; i < len; i++)
            {
                int cmp = pathA[i].CompareTo(pathB[i]);
                if (cmp != 0) return cmp;
            }
            return pathA.Count.CompareTo(pathB.Count);
        }

        private static List<int> GetSiblingPath(Transform t)
        {
            var path = new List<int>();
            var cur = t;
            while (cur != null)
            {
                path.Add(cur.GetSiblingIndex());
                cur = cur.parent;
            }
            path.Reverse();
            return path;
        }

        // ── v1.6.0: Detach duplicate Blueprint IDs ──────────────────────

        /// <summary>
        /// For every Pending item whose Blueprint ID appears more than once,
        /// keep the first occurrence intact and clear the ID on all subsequent duplicates.
        /// Returns the number of items whose ID was cleared.
        /// </summary>
        public int DetachDuplicateBlueprintIds()
        {
            var dupeIds = GetDuplicateBlueprintIds();
            if (dupeIds.Count == 0) return 0;

            int detached = 0;
            var seen = new System.Collections.Generic.HashSet<string>();

            foreach (var item in items)
            {
                if (item.status != UploadItemStatus.Pending) continue;
                if (string.IsNullOrEmpty(item.avatarId))     continue;
                if (!dupeIds.Contains(item.avatarId))         continue;

                if (!seen.Add(item.avatarId))
                {
                    // Second or later occurrence — detach
                    DetachSingleItem(item);
                    detached++;
                }
            }
            return detached;
        }

        /// <summary>
        /// Clears the Blueprint ID on a single queue item and its scene PipelineManager.
        /// </summary>
        public static void DetachSingleItem(UploadQueueItem item)
        {
            item.avatarId = string.Empty;

#if VRC_SDK_VRCSDK3
            if (item.avatarGameObject != null)
            {
                var pipeline = item.avatarGameObject.GetComponent<VRC.Core.PipelineManager>();
                if (pipeline != null) pipeline.blueprintId = string.Empty;
            }
#endif

            // Clear online data so the UI doesn't show stale info
            item.isOnlineDataFetched = false;
            item.onlineDisplayName   = null;
        }
    }

    // ─── Persistence (EditorPrefs JSON) ───────────────────────────────────────

    public static class QueuePersistence
    {
        private const string PrefsKey = "VRCBatchUploader_Queue_v2";

        [Serializable]
        private class QueueWrapper { public List<UploadQueueItem> items = new List<UploadQueueItem>(); }

        public static void Save(UploadQueue queue)
        {
            try
            {
                var wrapper = new QueueWrapper { items = queue.items };
                EditorPrefs.SetString(PrefsKey, JsonUtility.ToJson(wrapper));
            }
            catch (Exception ex) { Debug.LogWarning($"[VRCBatchUploader] 无法保存队列: {ex.Message}"); }
        }

        public static UploadQueue Load()
        {
            var q = new UploadQueue();
            if (!EditorPrefs.HasKey(PrefsKey)) return q;
            try
            {
                var wrapper = JsonUtility.FromJson<QueueWrapper>(EditorPrefs.GetString(PrefsKey));
                if (wrapper?.items != null) q.items = wrapper.items;

                // Reset any "in-progress" states from last session (they failed on close)
                foreach (var item in q.items)
                {
                    if (item.IsActive)
                    { item.status = UploadItemStatus.Failed; item.lastError = L10n.LogInterrupted; }
                    item.TryResolveGameObject();
                    item.LoadThumbnailPreview();
                }
            }
            catch (Exception ex) { Debug.LogWarning($"[VRCBatchUploader] 无法加载队列: {ex.Message}"); }
            return q;
        }

        public static void Clear() => EditorPrefs.DeleteKey(PrefsKey);
    }

    // ─── Upload Log ───────────────────────────────────────────────────────────

    [Serializable]
    public class UploadLogEntry
    {
        public string timestamp;
        public string avatarId;
        public string displayName;
        public string status;       // "Success" | "Failed" | "Skipped"
        public string message;
        public float  durationSeconds;
    }

    public class UploadLogger
    {
        private readonly List<UploadLogEntry> _entries = new List<UploadLogEntry>();
        public IReadOnlyList<UploadLogEntry> Entries => _entries;

        public void Log(UploadQueueItem item, string message, string statusOverride = null)
        {
            float dur = 0f;
            if (!string.IsNullOrEmpty(item.startedAt))
            {
                if (DateTime.TryParse(item.startedAt, System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.RoundtripKind, out var s))
                {
                    DateTime end = DateTime.Now;
                    if (!string.IsNullOrEmpty(item.finishedAt) &&
                        DateTime.TryParse(item.finishedAt, System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.RoundtripKind, out var f))
                        end = f;
                    dur = Mathf.Max(0f, (float)(end - s).TotalSeconds);
                }
            }
            _entries.Add(new UploadLogEntry
            {
                timestamp       = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                avatarId        = item.avatarId,
                displayName     = item.displayName,
                status          = string.IsNullOrEmpty(statusOverride) ? item.status.ToString() : statusOverride,
                message         = message,
                durationSeconds = dur
            });
        }

        public void ExportToFile(string path)
        {
            var lines = new System.Text.StringBuilder();
            lines.AppendLine("VRC Batch Uploader — Upload Log");
            lines.AppendLine($"Exported: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            lines.AppendLine(new string('─', 80));
            lines.AppendLine();
            foreach (var e in _entries)
            {
                lines.AppendLine($"[{e.timestamp}] [{e.status}] {e.displayName}  ({e.avatarId})");
                lines.AppendLine($"  Duration: {e.durationSeconds:F1}s  |  {e.message}");
                lines.AppendLine();
            }
            File.WriteAllText(path, lines.ToString(), System.Text.Encoding.UTF8);
        }

        public void Clear() => _entries.Clear();

        /// <summary>Puts back the entries from before a platform switch reloaded the scripts.</summary>
        public void Restore(List<UploadLogEntry> entries)
        {
            _entries.Clear();
            _entries.AddRange(entries);
        }
    }
}

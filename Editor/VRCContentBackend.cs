// VRCContentBackend.cs
// Abstraction decoupling core batch-upload queue/UI from VRChat Avatars vs Worlds SDK assemblies.
// Editor/Avatars registers VRCAvatarBackend when com.vrchat.avatars is present;
// Editor/Worlds registers VRCWorldBackend when com.vrchat.worlds is present.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace VRCBatchUploader
{
    public struct OnlineContentInfo
    {
        public string DisplayName;
        public List<string> LivePlatforms;
        public string ThumbnailUrl;
        /// <summary>VRChat release status ("public" / "private"), or null if unknown.</summary>
        public string ReleaseStatus;
    }

    public interface IVRCContentBackend
    {
        bool IsWorlds { get; }

        /// <summary>Discovers uploadable items (scene avatars for Avatars SDK; world scenes in Assets/ for Worlds SDK).</summary>
        List<UploadQueueItem> ScanItems(UploadQueue existingQueue);

        /// <summary>Returns true if a dragged Unity Object can be added to the queue.</summary>
        bool CanAcceptDragObject(Object obj);

        /// <summary>Attempts to create a queue item from a dragged/selected Object, or null if skipped/invalid.</summary>
        UploadQueueItem TryCreateItemFromObject(Object obj, UploadQueue existingQueue);

        /// <summary>Removes queued sub-items that belong to another item (e.g. avatar PerPlatformOverrides).</summary>
        void CleanupRedundantItems(UploadQueue queue);

        /// <summary>Resolves the platform list for an item (e.g. avatar PerPlatformOverrides or world PC/Quest targets).</summary>
        List<BuildTarget> DiscoverPlatforms(UploadQueueItem item, BuildTarget singlePlatform);

        /// <summary>For avatars: returns the override GameObject for a platform (or main avatar). Null for worlds.</summary>
        GameObject GetPlatformTargetObject(UploadQueueItem item, BuildTarget platform);

        /// <summary>For avatars: returns all platform override pairs. Empty for worlds.</summary>
        List<(BuildTarget platform, GameObject target)> GetAllPlatformOverrides(UploadQueueItem item);

        /// <summary>Picks up a Blueprint ID assigned outside this tool. Returns true if updated.</summary>
        bool PickUpBlueprintId(UploadQueueItem item);

        /// <summary>Clears the Blueprint ID on the underlying avatar or world scene.</summary>
        void DetachBlueprintId(UploadQueueItem item);

        /// <summary>Captures a thumbnail PNG for a first-time upload and assigns item.thumbnailPath.</summary>
        void CaptureThumbnail(UploadQueueItem item);

        /// <summary>Pings the underlying scene object (avatar) or scene asset (world) in Unity.</summary>
        void PingItem(UploadQueueItem item);

        /// <summary>Executes build + upload for the item on the currently active BuildTarget.</summary>
        Task<bool> ExecuteUploadAsync(UploadQueueItem item, CancellationToken ct);

        /// <summary>Fetches live online metadata (display name, live platforms, thumbnail URL) from VRChat API.</summary>
        Task<OnlineContentInfo?> FetchOnlineInfoAsync(string blueprintId, bool forceRefresh);

        /// <summary>True if this backend can switch content between public and private (avatars only;
        /// worlds go public through the SDK's Community Labs publish flow instead).</summary>
        bool CanChangeReleaseStatus { get; }

        /// <summary>Sets the release status ("public" / "private") on VRChat and returns the status the API reports back.</summary>
        Task<string> SetReleaseStatusAsync(string blueprintId, string releaseStatus, CancellationToken ct);

        /// <summary>Opens the item in the VRChat SDK Control Panel Builder tab.</summary>
        Task OpenInVrcSdkAsync(UploadQueueItem item);

        /// <summary>Checks whether a touched root Transform affects this queue item (for targeted change re-checks).</summary>
        bool IsAffectedByRootTransform(UploadQueueItem item, HashSet<Transform> touchedRoots);

        /// <summary>Computes a fingerprint for a world scene on a specific platform (avatars use AvatarFingerprint directly).</summary>
        string ComputeWorldFingerprint(UploadQueueItem item, BuildTarget platform, out bool hasUnsavedFiles);
    }

    public static class VRCContentBackend
    {
        public static IVRCContentBackend Current { get; private set; }

        public static bool IsWorlds => Current != null && Current.IsWorlds;
        public static bool IsAvatars => Current != null && !Current.IsWorlds;

        public static void Register(IVRCContentBackend backend)
        {
            Current = backend;
        }

        // Shared preference keys for World target platforms (persisted via EditorPrefs)
        private const string PrefsKey_WorldPC    = "VRCBatchUploader_WorldTargetPC";
        private const string PrefsKey_WorldQuest = "VRCBatchUploader_WorldTargetQuest";

        public static bool WorldUploadWindows
        {
            get => EditorPrefs.GetBool(PrefsKey_WorldPC, true);
            set => EditorPrefs.SetBool(PrefsKey_WorldPC, value);
        }

        public static bool WorldUploadQuest
        {
            get => EditorPrefs.GetBool(PrefsKey_WorldQuest,
                BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android));
            set => EditorPrefs.SetBool(PrefsKey_WorldQuest, value);
        }
    }
}

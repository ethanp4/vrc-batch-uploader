// VRCUploadRecords.cs
// Remembers what each avatar looked like when it was last uploaded, so unchanged ones can be skipped

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;

namespace VRCBatchUploader
{
    /// <summary>The fingerprint of every uploaded avatar by Blueprint ID, kept in UserSettings.</summary>
    public static class UploadRecords
    {
        private const string FilePath = "UserSettings/VRCBatchUploads.json";

        [Serializable]
        public class PlatformRecord
        {
            public string platform;
            public string fingerprint;
            public string uploadedAt;
        }

        [Serializable]
        private class Record
        {
            public string avatarId;
            public string name;
            public string fingerprint;
            public List<PlatformRecord> platforms = new List<PlatformRecord>();
        }

        [Serializable]
        private class RecordFile { public List<Record> avatars = new List<Record>(); }

        private static RecordFile _cachedFile;
        private static DateTime   _cachedMtimeUtc;

        private static RecordFile Load()
        {
            if (!File.Exists(FilePath))
            {
                _cachedFile = new RecordFile();
                _cachedMtimeUtc = DateTime.MinValue;
                return _cachedFile;
            }
            var mtime = File.GetLastWriteTimeUtc(FilePath);
            if (_cachedFile != null && mtime == _cachedMtimeUtc)
                return _cachedFile;
            var file = JsonUtility.FromJson<RecordFile>(File.ReadAllText(FilePath));
            _cachedFile = file ?? new RecordFile();
            _cachedMtimeUtc = mtime;
            return _cachedFile;
        }

        private static void Write(RecordFile file)
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(FilePath, JsonUtility.ToJson(file, true));
            _cachedFile = file;
            _cachedMtimeUtc = File.GetLastWriteTimeUtc(FilePath);
        }

        public static bool IsUnchanged(UploadQueueItem item, string fingerprint)
            => !item.IsFirstUpload && Load().avatars.Exists(r => r.avatarId == item.avatarId && r.fingerprint == fingerprint);

        public static bool IsPlatformUnchanged(UploadQueueItem item, BuildTarget platform, string platformFingerprint)
        {
            if (item.IsFirstUpload) return false;
            var rec = Load().avatars.Find(r => r.avatarId == item.avatarId);
            if (rec == null) return false;
            var pKey = platform.ToString();
            if (rec.platforms != null && rec.platforms.Count > 0)
                return rec.platforms.Exists(p => p.platform == pKey && p.fingerprint == platformFingerprint);
            // Backward compatibility with legacy single-fingerprint records before per-platform tracking existed
            return !string.IsNullOrEmpty(rec.fingerprint) && rec.fingerprint == AvatarFingerprint.Compute(item);
        }

        public static List<BuildTarget> GetRecordedPlatforms(string avatarId)
        {
            var result = new List<BuildTarget>();
            if (string.IsNullOrEmpty(avatarId)) return result;
            var rec = Load().avatars.Find(r => r.avatarId == avatarId);
            if (rec?.platforms == null) return result;
            foreach (var p in rec.platforms)
                if (Enum.TryParse<BuildTarget>(p.platform, out var bt) && !result.Contains(bt))
                    result.Add(bt);
            return result;
        }

        public static void SavePlatform(UploadQueueItem item, BuildTarget platform, string platformFingerprint)
        {
            if (string.IsNullOrEmpty(item.avatarId)) return;
            var file = Load();
            var rec = file.avatars.Find(r => r.avatarId == item.avatarId);
            if (rec == null)
            {
                rec = new Record { avatarId = item.avatarId, name = item.avatarObjectPath };
                file.avatars.Add(rec);
            }
            rec.name = item.avatarObjectPath;
            if (rec.platforms == null) rec.platforms = new List<PlatformRecord>();
            var pKey = platform.ToString();
            rec.platforms.RemoveAll(p => p.platform == pKey);
            rec.platforms.Add(new PlatformRecord
            {
                platform    = pKey,
                fingerprint = platformFingerprint,
                uploadedAt  = DateTime.Now.ToString("o")
            });
            Write(file);
        }

        public static void Save(UploadQueueItem item, string fingerprint)
        {
            if (string.IsNullOrEmpty(item.avatarId)) return;
            var file = Load();
            var rec = file.avatars.Find(r => r.avatarId == item.avatarId);
            if (rec == null)
            {
                rec = new Record { avatarId = item.avatarId };
                file.avatars.Add(rec);
            }
            rec.name = item.avatarObjectPath;
            rec.fingerprint = fingerprint;
            Write(file);
        }
    }

    /// <summary>
    /// A hash of everything that ends up in an avatar's upload: its objects and components as they are in the scene, and
    /// the files of all assets they use. The place in the scene, the name and the Blueprint ID don't count.
    /// </summary>
    public static class AvatarFingerprint
    {
        private static readonly HashSet<string> IgnoredProperties = new HashSet<string>
        {
            "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject",
            "m_EditorHideFlags", "m_EditorClassIdentifier", "m_Script", "m_Father", "m_Children", "m_RootOrder",
            "m_LocalEulerAnglesHint",
            "unityVersion",     // the SDK writes this on the avatar when it builds
            "animationHashSet"  // the SDK mutates this internal cache on build / avatar selection
        };
        private static readonly HashSet<string> IgnoredRootProperties = new HashSet<string> { "m_LocalPosition", "m_LocalRotation" };
        // the SDK and other tools, their updates don't change an avatar
        private static readonly HashSet<string> IgnoredFiles = new HashSet<string> { ".cs", ".dll", ".asmdef" };

        // path -> its hash, with the size and date it had then
        private static Dictionary<string, (long size, DateTime date, string hash)> _fileHashes;
        private static bool _hasNewHashes;
        private const string CachePath = "Library/VRCBatchUploaderHashes.txt";

        // Fast two-level cache: (targetPath|platform) -> (fastPrefabDepKey, computedFullFingerprint)
        // Uses Unity's native C++ AssetDatabase.GetAssetDependencyHash + PrefabUtility overrides (~1ms/avatar instead of ~110ms)
        private static Dictionary<string, (string fastKey, string fingerprint)> _fastCache;
        private static bool _hasNewFastCache;
        private const string FastCachePath = "Library/VRCBatchUploaderFastCache.txt";
        private const string FastCacheVersion = "v3";

        public static string Compute(UploadQueueItem item) => Compute(item, out _);

        /// <summary>Computes the fingerprint for one specific platform (PC main avatar, platform override, or World scene).</summary>
        public static string ComputeForPlatform(UploadQueueItem item, BuildTarget platform, out bool hasUnsavedFiles)
        {
            hasUnsavedFiles = false;
            if (item != null && item.isWorld)
            {
                return VRCContentBackend.Current != null
                    ? VRCContentBackend.Current.ComputeWorldFingerprint(item, platform, out hasUnsavedFiles)
                    : string.Empty;
            }

            GameObject target = VRCContentBackend.Current != null
                ? VRCContentBackend.Current.GetPlatformTargetObject(item, platform)
                : item?.avatarGameObject;
            if (target != null && TryComputeFastKey(target, platform, out string cacheId, out string fastKey))
            {
                if (_fastCache == null) LoadFastCache();
                if (_fastCache.TryGetValue(cacheId, out var cached) && cached.fastKey == fastKey)
                    return cached.fingerprint;

                string full = ComputeForTargetFull(target, platform, out hasUnsavedFiles);
                if (!hasUnsavedFiles)
                {
                    _fastCache[cacheId] = (fastKey, full);
                    _hasNewFastCache = true;
                }
                return full;
            }

            return ComputeForTargetFull(target, platform, out hasUnsavedFiles);
        }

        private static string ComputeForTargetFull(GameObject target, BuildTarget platform, out bool hasUnsavedFiles)
        {
            hasUnsavedFiles = false;
            var hash = new Hash128();
            var assets = new HashSet<string>();
            hash.Append(platform.ToString());
            if (target != null)
                AddAvatar(target, ref hash, assets);
            AppendAssetHashes(assets, ref hash, ref hasUnsavedFiles);
            return hash.ToString();
        }

        /// <summary>
        /// Builds a fast (~1ms) key for a Prefab Instance using Unity's native C++ AssetDependencyHash + prefab overrides.
        /// Returns false if the object is not a prefab instance or has added/removed components/objects (falls back to full scan).
        /// </summary>
        private static bool TryComputeFastKey(GameObject target, BuildTarget platform, out string cacheId, out string fastKey)
        {
            cacheId = null;
            fastKey = null;
            if (target == null) return false;
            // Use GetCorrespondingObjectFromSource (not OriginalSource) so Prefab Variants include their own asset hash
            // and mod.target in GetPropertyModifications matches src / src.transform directly.
            var src = PrefabUtility.GetCorrespondingObjectFromSource(target);
            if (src == null) return false;
            string prefabPath = AssetDatabase.GetAssetPath(src);
            if (string.IsNullOrEmpty(prefabPath)) return false;

            // Fall back to full scan if the prefab instance has structural scene overrides or unsaved prefab asset edits
            if (PrefabUtility.GetAddedComponents(target).Count > 0 ||
                PrefabUtility.GetAddedGameObjects(target).Count > 0 ||
                PrefabUtility.GetRemovedComponents(target).Count > 0)
                return false;
            if (AssetDatabase.IsMainAssetAtPathLoaded(prefabPath))
            {
                var mainAsset = AssetDatabase.LoadMainAssetAtPath(prefabPath);
                if (mainAsset != null && EditorUtility.IsDirty(mainAsset))
                    return false;
            }

            var depHash = AssetDatabase.GetAssetDependencyHash(prefabPath);
            if (!depHash.isValid) return false;

            var h = new Hash128();
            h.Append(FastCacheVersion);
            h.Append(platform.ToString());
            h.Append(prefabPath);
            h.Append(depHash.ToString());

            var mods = PrefabUtility.GetPropertyModifications(target);
            if (mods != null)
            {
                for (int i = 0; i < mods.Length; i++)
                {
                    var mod = mods[i];
                    if (mod.target == null) continue;
#if VRC_SDK_VRCSDK3
                    if (mod.target is VRC.Core.PipelineManager) continue;
#endif
                    string prop = mod.propertyPath ?? string.Empty;
                    if ((prop == "m_Name" && mod.target == src) ||
                        (prop == "m_IsActive" && mod.target == src) ||
                        (prop.StartsWith("m_LocalPosition", StringComparison.Ordinal) && mod.target == src.transform) ||
                        (prop.StartsWith("m_LocalRotation", StringComparison.Ordinal) && mod.target == src.transform) ||
                        prop.StartsWith("m_LocalEulerAnglesHint", StringComparison.Ordinal) ||
                        prop == "unityVersion" ||
                        prop.StartsWith("animationHashSet", StringComparison.Ordinal))
                        continue;

                    if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mod.target, out string tGuid, out long tLocalId))
                    {
                        h.Append(tGuid);
                        h.Append(tLocalId.ToString(CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        h.Append(mod.target.name);
                        h.Append(mod.target.GetType().Name);
                    }
                    h.Append(prop);
                    h.Append(mod.value ?? string.Empty);
                    if (mod.objectReference != null)
                    {
                        if (EditorUtility.IsPersistent(mod.objectReference))
                        {
                            string refPath = AssetDatabase.GetAssetPath(mod.objectReference);
                            h.Append(refPath);
                            h.Append(AssetDatabase.GetAssetDependencyHash(refPath).ToString());
                            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mod.objectReference, out string rGuid, out long rLocalId))
                            {
                                h.Append(rGuid);
                                h.Append(rLocalId.ToString(CultureInfo.InvariantCulture));
                            }
                        }
                        else
                        {
                            var tr = mod.objectReference is GameObject go ? go.transform : (mod.objectReference as Component)?.transform;
                            h.Append(tr != null ? UploadQueueItem.GetHierarchyPath(tr.gameObject) : mod.objectReference.GetInstanceID().ToString(CultureInfo.InvariantCulture));
                            h.Append(mod.objectReference.GetType().FullName);
                        }
                    }
                }
            }

            cacheId = $"{prefabPath}|{platform}|{UploadQueueItem.GetHierarchyPath(target)}";
            fastKey = h.ToString();
            return true;
        }

        private static bool TryComputeCombinedFastKey(UploadQueueItem item, out string cacheId, out string fastKey)
        {
            cacheId = null;
            fastKey = null;
            if (item?.avatarGameObject == null) return false;
            if (!TryComputeFastKey(item.avatarGameObject, BuildTarget.NoTarget, out _, out string mainKey))
                return false;

            var h = new Hash128();
            h.Append(FastCacheVersion);
            h.Append("COMBINED");
            foreach (var p in item.platforms) h.Append(p.ToString());
            h.Append(mainKey);
            if (VRCContentBackend.Current != null)
            {
                foreach (var (plat, ovTarget) in VRCContentBackend.Current.GetAllPlatformOverrides(item))
                {
                    if (ovTarget == null) continue;
                    if (!TryComputeFastKey(ovTarget, plat, out _, out string ovKey))
                        return false;
                    h.Append(plat.ToString());
                    h.Append(ovKey);
                }
            }
            cacheId = $"COMBINED|{UploadQueueItem.GetHierarchyPath(item.avatarGameObject)}|{string.Join(",", item.platforms)}";
            fastKey = h.ToString();
            return true;
        }

        private static void LoadFastCache()
        {
            _fastCache = new Dictionary<string, (string fastKey, string fingerprint)>();
            if (!File.Exists(FastCachePath)) return;
            foreach (var line in File.ReadAllLines(FastCachePath))
            {
                var parts = line.Split('\t');
                if (parts.Length == 3)
                    _fastCache[parts[0]] = (parts[1], parts[2]);
            }
        }

        /// <param name="hasUnsavedFiles">An asset has edits that aren't in its file, so the fingerprint misses them.</param>
        public static string Compute(UploadQueueItem item, out bool hasUnsavedFiles)
        {
            hasUnsavedFiles = false;
            if (item != null && item.isWorld)
            {
                var h = new Hash128();
                foreach (var p in item.platforms)
                {
                    h.Append(p.ToString());
                    h.Append(ComputeForPlatform(item, p, out bool pDirty));
                    if (pDirty) hasUnsavedFiles = true;
                }
                return h.ToString();
            }

            if (TryComputeCombinedFastKey(item, out string cacheId, out string fastKey))
            {
                if (_fastCache == null) LoadFastCache();
                if (_fastCache.TryGetValue(cacheId, out var cached) && cached.fastKey == fastKey)
                    return cached.fingerprint;

                string full = ComputeFull(item, out hasUnsavedFiles);
                if (!hasUnsavedFiles)
                {
                    _fastCache[cacheId] = (fastKey, full);
                    _hasNewFastCache = true;
                }
                return full;
            }
            return ComputeFull(item, out hasUnsavedFiles);
        }

        private static string ComputeFull(UploadQueueItem item, out bool hasUnsavedFiles)
        {
            hasUnsavedFiles = false;
            var hash = new Hash128();
            var assets = new HashSet<string>();
            foreach (var platform in item.platforms) hash.Append(platform.ToString());
            AddAvatar(item.avatarGameObject, ref hash, assets);
            if (VRCContentBackend.Current != null)
            {
                foreach (var (plat, ovTarget) in VRCContentBackend.Current.GetAllPlatformOverrides(item))
                {
                    if (ovTarget == null) continue;
                    hash.Append(plat.ToString());
                    AddAvatar(ovTarget, ref hash, assets);
                }
            }
            AppendAssetHashes(assets, ref hash, ref hasUnsavedFiles);
            return hash.ToString();
        }

        private static void AppendAssetHashes(HashSet<string> assets, ref Hash128 hash, ref bool hasUnsavedFiles)
        {
            foreach (var path in AssetDatabase.GetDependencies(assets.ToArray(), true).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (IgnoredFiles.Contains(Path.GetExtension(path).ToLowerInvariant())) continue;
                hash.Append(path);
                // lilToon rewrites its shader files in every build, so for packages only the version counts
                if (path.StartsWith("Packages/"))
                {
                    hash.Append(HashFile(string.Join("/", path.Split('/').Take(2)) + "/package.json"));
                    continue;
                }
                hash.Append(HashFile(path));
                hash.Append(HashFile(path + ".meta"));
                if (!hasUnsavedFiles && AssetDatabase.IsMainAssetAtPathLoaded(path))
                {
                    // Unity marks shaders and other imported files too, but edits are only saved into its own kind
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    hasUnsavedFiles = AssetDatabase.IsNativeAsset(asset) && EditorUtility.IsDirty(asset);
                }
            }
        }

        private static void AddAvatar(GameObject avatar, ref Hash128 hash, HashSet<string> assets)
        {
            var root = avatar.transform;
            var paths = new Dictionary<Transform, string>();
            foreach (var transform in avatar.GetComponentsInChildren<Transform>(true))
                paths[transform] = AnimationUtility.CalculateTransformPath(transform, root);

            foreach (var component in avatar.GetComponentsInChildren<Component>(true))
            {
                if (component == null) continue;
#if VRC_SDK_VRCSDK3
                if (component is VRC.Core.PipelineManager) continue;
#endif
                hash.Append(paths[component.transform]);
                hash.Append(component.GetType().FullName);
                // the queue switches the avatar itself on and off
                if (component is Transform && component != root) hash.Append(component.gameObject.activeSelf ? 1 : 0);
                AddProperties(component, component == root, paths, ref hash, assets);
            }
        }

        private static void AddProperties(Component component, bool isRoot, Dictionary<Transform, string> paths,
            ref Hash128 hash, HashSet<string> assets)
        {
            using var serialized = new SerializedObject(component);
            var property = serialized.GetIterator();
            bool enterChildren = true;
            while (property.Next(enterChildren))
            {
                if (property.depth == 0 && (IgnoredProperties.Contains(property.name) || (isRoot && IgnoredRootProperties.Contains(property.name))))
                {
                    enterChildren = false;
                    continue;
                }
                string value = null;
                switch (property.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        value = DescribeReference(property.objectReferenceValue, paths, assets);
                        break;
                    case SerializedPropertyType.String:
                        value = property.stringValue;
                        break;
                    case SerializedPropertyType.Boolean:
                        value = property.boolValue ? "1" : "0";
                        break;
                    case SerializedPropertyType.Float:
                        value = property.doubleValue.ToString("R", CultureInfo.InvariantCulture);
                        break;
                    case SerializedPropertyType.Integer:
                    case SerializedPropertyType.Enum:
                    case SerializedPropertyType.LayerMask:
                    case SerializedPropertyType.Character:
                    case SerializedPropertyType.ArraySize:
                        value = property.longValue.ToString(CultureInfo.InvariantCulture);
                        break;
                }
                // vectors, curves, lists and so on are made of the kinds above
                enterChildren = value == null;
                if (value == null) continue;
                hash.Append(property.propertyPath);
                hash.Append(value);
            }
        }

        private static string DescribeReference(UnityEngine.Object target, Dictionary<Transform, string> paths, HashSet<string> assets)
        {
            if (target == null) return "none";
            if (EditorUtility.IsPersistent(target))
            {
                assets.Add(AssetDatabase.GetAssetPath(target));
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string guid, out long localId);
                return $"{guid} {localId}";
            }
            var transform = target is GameObject go ? go.transform : (target as Component)?.transform;
            if (transform == null) return target.GetType().FullName;
            string path = paths.TryGetValue(transform, out string inside) ? inside : UploadQueueItem.GetHierarchyPath(transform.gameObject);
            return $"{path} {target.GetType().FullName}";
        }

        private static void LoadCache()
        {
            _fileHashes = new Dictionary<string, (long size, DateTime date, string hash)>();
            if (!File.Exists(CachePath)) return;
            foreach (var line in File.ReadAllLines(CachePath))
            {
                var parts = line.Split('|');
                if (parts.Length == 4 && long.TryParse(parts[0], out long size) && long.TryParse(parts[1], out long ticks))
                    _fileHashes[parts[3]] = (size, new DateTime(ticks, DateTimeKind.Utc), parts[2]);
            }
        }

        /// <summary>Keeps the file and fast-key caches, so they don't have to be made again after a script reload.</summary>
        public static void SaveCache()
        {
            if (_hasNewHashes && _fileHashes != null)
            {
                File.WriteAllLines(CachePath, _fileHashes.Select(f => $"{f.Value.size}|{f.Value.date.Ticks}|{f.Value.hash}|{f.Key}"));
                _hasNewHashes = false;
            }
            if (_hasNewFastCache && _fastCache != null)
            {
                File.WriteAllLines(FastCachePath, _fastCache.Select(kv => $"{kv.Key}\t{kv.Value.fastKey}\t{kv.Value.fingerprint}"));
                _hasNewFastCache = false;
            }
        }

        public static string HashFilePublic(string assetPath) => HashFile(assetPath);

        private static string HashFile(string assetPath)
        {
            if (_fileHashes == null) LoadCache();
            var file = new FileInfo(FileUtil.GetPhysicalPath(assetPath));
            if (!file.Exists) return string.Empty;   // built into Unity
            if (_fileHashes.TryGetValue(assetPath, out var known) && known.size == file.Length && known.date == file.LastWriteTimeUtc)
                return known.hash;
            using var md5 = MD5.Create();
            using var stream = file.OpenRead();
            string hash = BitConverter.ToString(md5.ComputeHash(stream));
            _fileHashes[assetPath] = (file.Length, file.LastWriteTimeUtc, hash);
            _hasNewHashes = true;
            return hash;
        }
    }
}

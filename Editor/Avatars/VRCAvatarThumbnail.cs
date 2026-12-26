// VRCAvatarThumbnail.cs
// Takes the close-up picture a new avatar needs for its first upload

using System.IO;
using UnityEngine;
#if VRC_SDK_VRCSDK3
using VRC.SDK3.Avatars.Components;
#endif

namespace VRCBatchUploader
{
    public static class VRCAvatarThumbnail
    {
        // VRChat crops thumbnails to 800x600, the picture is taken larger so it stays sharp
        private const int   Width         = 1600;
        private const int   Height        = 1200;
        private const float FieldOfView   = 25f;
        // height of the picture compared to the avatar's eye height, enough for the head and the top of the shoulders
        private const float FramedHeight  = 0.245f;
        private const int   ThumbnailLayer = 31;
        private static readonly Color Background = Color.black;

#if VRC_SDK_VRCSDK3
        /// <summary>
        /// Photographs the avatar's face from the front on a filled background and returns the PNG's path.
        /// Uses the scene's lights. A copy on its own layer is photographed, so nothing else gets in the picture.
        /// </summary>
        public static string Capture(GameObject avatar, string fileName)
        {
            GameObject    copy         = null;
            GameObject    cameraObject = null;
            Texture2D     picture      = null;
            RenderTexture target       = null;
            RenderTexture previous     = RenderTexture.active;
            try
            {
                copy = Object.Instantiate(avatar, avatar.transform.position, avatar.transform.rotation);
                copy.hideFlags = HideFlags.HideAndDontSave;
                copy.SetActive(true);
                foreach (var child in copy.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = ThumbnailLayer;

                // The view position is not affected by the avatar's scale
                Vector3 viewPosition = copy.GetComponent<VRCAvatarDescriptor>().ViewPosition;
                Vector3 eyes         = copy.transform.position + copy.transform.rotation * viewPosition;
                float   framedHeight = viewPosition.y * FramedHeight;
                float   distance     = framedHeight * 0.5f / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);

                cameraObject = new GameObject("Thumbnail Camera") { hideFlags = HideFlags.HideAndDontSave };
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled         = false;
                camera.clearFlags      = CameraClearFlags.SolidColor;
                camera.backgroundColor = Background;
                camera.cullingMask     = 1 << ThumbnailLayer;
                camera.fieldOfView     = FieldOfView;
                camera.nearClipPlane   = 0.01f;
                camera.farClipPlane    = distance + 10f;
                camera.allowHDR        = false;
                camera.transform.SetPositionAndRotation(
                    eyes + copy.transform.forward * distance,
                    Quaternion.LookRotation(-copy.transform.forward, copy.transform.up));

                target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB, 8);
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = null;

                RenderTexture.active = target;
                picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                picture.Apply();

                // Library keeps the picture for a retry after a restart, without importing it as an asset
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "VRCBatchUploader"));
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, fileName + ".png");
                File.WriteAllBytes(path, picture.EncodeToPNG());
                return path;
            }
            finally
            {
                RenderTexture.active = previous;
                if (target != null)       RenderTexture.ReleaseTemporary(target);
                if (picture != null)      Object.DestroyImmediate(picture);
                if (cameraObject != null) Object.DestroyImmediate(cameraObject);
                if (copy != null)         Object.DestroyImmediate(copy);
            }
        }
#endif
    }
}

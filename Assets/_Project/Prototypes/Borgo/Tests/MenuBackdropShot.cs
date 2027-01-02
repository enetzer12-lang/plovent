#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Game.Core;
using Game.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Sandbox.Borgo.Tests
{
    /// <summary>
    /// Takes the picture behind the main menu. Not a check: run it by name after the city or the courier
    /// has changed, and commit the new picture.
    /// </summary>
    public sealed class MenuBackdropShot
    {
        private const string Picture = "Assets/_Project/Modes/Resources/MenuBackdrop.jpg";
        private const int Width = 1920;
        private const int Height = 1080;

        [UnityTest, Explicit("Only makes a picture"), Timeout(600000)]
        public IEnumerator Shoot()
        {
            var stage = new CourierStage();
            yield return stage.Load();
            yield return stage.Begin(stage.Session.SpawnPoint, (_, _) => default, 90);
            Camera camera = stage.Session.ViewCamera.GetComponent<Camera>();
            camera.GetComponent<FollowCamera>().enabled = false;
            camera.enabled = false;

            // The menu covers the left half, so the courier and the bell tower are on the right.
            Quaternion look = Quaternion.Euler(4f, 332f, 0f);
            camera.transform.SetPositionAndRotation(
                stage.View.transform.position + Vector3.up * 1.9f + look * new Vector3(-1.1f, 0f, -5f), look);
            camera.fieldOfView = 50f;
            var target = new RenderTexture(Width, Height, 24) { antiAliasing = 8 };
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = null;
            camera.targetTexture = null;

            Directory.CreateDirectory(Path.GetDirectoryName(Picture));
            File.WriteAllBytes(Picture, image.EncodeToJPG(92));
            AssetDatabase.ImportAsset(Picture);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Picture);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            yield return stage.Unload();
        }
    }
}
#endif

using System.IO;
using MiniKingdom.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    /// <summary>화면을 그림 파일로 저장한다. 그래픽 장치가 필요하므로 -nographics 없이 실행한다.</summary>
    public static class Capture
    {
        const string ShotDir = "Builds/shots";

        static readonly Vector2Int[] Sizes =
        {
            new Vector2Int(1920, 1080), new Vector2Int(2400, 1080), new Vector2Int(1280, 720),
        };

        [MenuItem("MiniKingdom/Capture Scene")]
        public static void Scene()
        {
            EditorSceneManager.OpenScene(MeadowSceneBuilder.ScenePath);
            foreach (Vector2Int size in Sizes) Save($"meadow_{size.x}x{size.y}", size);
            Debug.Log("[MK] Capture.Scene 완료");
        }

        static void Save(string name, Vector2Int size)
        {
            Directory.CreateDirectory(ShotDir);
            Camera camera = Camera.main;
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.GetComponent<BattleCamera>().Fit((float)size.x / size.y);
            // 첫 번째 그리기에서는 셰이더와 그림자가 아직 준비되지 않을 수 있어 두 번 그린다.
            camera.Render();
            camera.Render();

            RenderTexture.active = target;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            image.Apply();
            File.WriteAllBytes($"{ShotDir}/{name}.png", image.EncodeToPNG());

            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MiniKingdom.EditorTools
{
    /// <summary>폰에 넣을 APK를 만든다. 서명은 Unity의 디버그 키라 스토어에는 올릴 수 없다. 프로젝트 설정은 ProjectSetup이 정한 그대로 쓴다.</summary>
    public static class BuildAndroid
    {
        const string GamePath = "Builds/minikingdom-stage1.apk", StressPath = "Builds/minikingdom-stress.apk";
        const string SettingsPath = "ProjectSettings/ProjectSettings.asset";

        [MenuItem("MiniKingdom/Build APK")]
        public static void Apk() => Build(GamePath);

        /// <summary>프레임을 재는 부하 버전. 게임과 나란히 설치되게 이름과 앱 ID만 다르며, 끝나면 설정을 되돌린다.</summary>
        [MenuItem("MiniKingdom/Build Stress APK")]
        public static void StressApk()
        {
            string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android), name = PlayerSettings.productName;
            bool timing = PlayerSettings.enableFrameTimingStats;
            byte[] saved = File.ReadAllBytes(SettingsPath);
            try
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id + ".stress");
                PlayerSettings.productName = name + " 부하 시험";
                PlayerSettings.enableFrameTimingStats = true; // 개발용 빌드가 아니어도 CPU와 GPU 시간을 잴 수 있게 한다
                Build(StressPath, "MK_STRESS");
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
                PlayerSettings.productName = name;
                PlayerSettings.enableFrameTimingStats = timing;
                AssetDatabase.SaveAssets();
                if (!File.ReadAllBytes(SettingsPath).SequenceEqual(saved)) File.WriteAllBytes(SettingsPath, saved);
            }
        }

        static void Build(string path, params string[] defines)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) File.Delete(path); // 실패했을 때 예전 파일을 새것으로 착각하지 않게 한다
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                // 장면을 직접 넘기므로 빌드 설정의 장면 목록은 건드리지 않는다.
                scenes = new[] { MeadowSceneBuilder.ScenePath },
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                locationPathName = path,
                options = BuildOptions.CompressWithLz4HC,
                extraScriptingDefines = defines,
            });
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded) throw new BuildFailedException($"[MK] 빌드 실패: {path}, 오류 {summary.totalErrors}개");
            Debug.Log($"[MK] 빌드 완료: {path}, {new FileInfo(path).Length / 1048576f:0.0}MB, {summary.totalTime.TotalSeconds:0}초");
        }
    }
}

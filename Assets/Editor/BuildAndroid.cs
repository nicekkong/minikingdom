using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace MiniKingdom.EditorTools
{
    /// <summary>
    /// 폰에 넣을 APK를 만든다. 서명은 Unity의 디버그 키라 스토어에는 올릴 수 없다.
    /// 프로젝트 설정은 ProjectSetup이 정한 그대로 쓰고, 빌드하는 동안 바뀐 설정 파일은 실패해도 모두 되돌린다.
    /// </summary>
    public static class BuildAndroid
    {
        const string StressPath = "Builds/minikingdom-stress.apk";
        const string TestResources = "Assets/Resources", StressSuffix = ".stress";

        [MenuItem("MiniKingdom/Build APK")]
        public static void Apk() => Build(GamePath(PlayerSettings.bundleVersion), false);

        static string GamePath(string version) => $"Builds/minikingdom-v{version}.apk";

        /// <summary>프레임을 재는 부하 버전. 게임과 나란히 설치되게 이름과 앱 ID가 다르다.</summary>
        [MenuItem("MiniKingdom/Build Stress APK")]
        public static void StressApk() => Build(StressPath, true);

        // 부하 빌드 도중에 Unity가 죽으면 설정을 되돌리지 못한다. 그 설정으로 다음 앱을 만들지 않는다.
        internal static void RefuseLeftover(string id)
        {
            if (id.EndsWith(StressSuffix, StringComparison.Ordinal))
                throw new BuildFailedException($"[MK] 앱 ID가 {id}로 남아 있어 빌드하지 않는다. 지난 부하 빌드가 중간에 끊긴 것이다. ProjectSettings/ProjectSettings.asset을 커밋된 내용으로 되돌린 뒤 다시 실행한다.");
        }

        static void Build(string path, bool stress)
        {
            string id = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            RefuseLeftover(id);
            string name = PlayerSettings.productName, version = PlayerSettings.bundleVersion;
            bool timing = PlayerSettings.enableFrameTimingStats;
            Dictionary<string, byte[]> saved = SettingsFiles().ToDictionary(file => file, File.ReadAllBytes);
            bool hadResources = AssetDatabase.IsValidFolder(TestResources);
            try
            {
                PlayerSettings.bundleVersion = $"{version}-{Commit()}"; // 어느 코드로 만든 앱인지 폰에서 알 수 있게 한다
                if (stress)
                {
                    PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id + StressSuffix);
                    PlayerSettings.productName = name + " 부하 시험";
                    PlayerSettings.enableFrameTimingStats = true; // 개발용 빌드가 아니어도 CPU와 GPU 시간을 잴 수 있게 한다
                }
                Run(path, stress ? new[] { "MK_STRESS" } : new string[0]);
            }
            finally
            {
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, id);
                PlayerSettings.productName = name;
                PlayerSettings.bundleVersion = version;
                PlayerSettings.enableFrameTimingStats = timing;
                // 성능 시험 패키지가 빌드하는 동안 잠깐 만드는 폴더. 빌드가 실패하면 스스로 치우지 못한다.
                if (!hadResources) AssetDatabase.DeleteAsset(TestResources);
                AssetDatabase.SaveAssets();
                foreach (KeyValuePair<string, byte[]> file in saved)
                    if (!File.ReadAllBytes(file.Key).SequenceEqual(file.Value)) File.WriteAllBytes(file.Key, file.Value);
                AssetDatabase.Refresh();
            }
        }

        // URP는 빌드할 때마다 셰이더를 고르려고 자기 설정 파일에 계산 결과를 적는다. 우리가 정한 값은 아니므로 남기지 않는다.
        static IEnumerable<string> SettingsFiles() => Directory.GetFiles("ProjectSettings", "*.asset").Concat(Directory.GetFiles("Assets/Settings", "*.asset"))
            .Concat(new[] { "Assets/DefaultVolumeProfile.asset", "Assets/UniversalRenderPipelineGlobalSettings.asset" });

        // 커밋하지 않은 변경이 있으면 끝에 +를 붙인다.
        static string Commit() => Git("rev-parse --short HEAD") + (Git("status --porcelain") == "" ? "" : "+");

        static string Git(string arguments)
        {
            using (Process git = Process.Start(new ProcessStartInfo("git", arguments) { RedirectStandardOutput = true, UseShellExecute = false }))
            {
                string output = git.StandardOutput.ReadToEnd().Trim();
                git.WaitForExit();
                if (git.ExitCode != 0) throw new BuildFailedException("[MK] git 실행 실패: " + arguments);
                return output;
            }
        }

        static void Run(string path, string[] defines)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) File.Delete(path); // 실패했을 때 예전 파일을 새것으로 착각하지 않게 한다
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                // 장면을 직접 넘기므로 빌드 설정의 장면 목록은 건드리지 않는다.
                scenes = new[] { SceneBuilder.ScenePath },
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

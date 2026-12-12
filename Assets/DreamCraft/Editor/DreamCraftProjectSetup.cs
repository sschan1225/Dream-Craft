using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DreamCraft.EditorTools
{
    /// <summary>
    /// 프로젝트를 처음 열면 자동으로:
    ///  1) Assets/Scenes/Main.unity 씬을 만들고 빌드 목록에 등록
    ///  2) 앱 이름/패키지 이름 등 기본 설정
    /// 메뉴 "Dream Craft > 프로젝트 초기 설정 다시 실행"으로 언제든 다시 할 수 있어요.
    /// </summary>
    [InitializeOnLoad]
    public static class DreamCraftProjectSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string BundleId = "com.dreamcraft.app"; // 출시 전 원하는 이름으로 바꿔도 돼요

        static DreamCraftProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ScenePath)) Run();
            };
        }

        [MenuItem("Dream Craft/프로젝트 초기 설정 다시 실행")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory("Assets/Scenes");
                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.Refresh();
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            PlayerSettings.companyName = "DreamCraft";
            PlayerSettings.productName = "Dream Craft";
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, BundleId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath);

            Debug.Log("[Dream Craft] 초기 설정 완료! 위쪽의 ▶(Play) 버튼을 눌러 실행해보세요.");
        }
    }
}

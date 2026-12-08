using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FeicuiCampus.Editor
{
    public static class CampusProjectSetup
    {
        public const string ScenePath = "Assets/FeicuiCampus/Scenes/FeicuiCampus.unity";

        [MenuItem("Feicui Campus/Open Campus Scene")]
        public static void OpenCampusScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Leave Play Mode before opening the campus scene.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save the currently open scene before opening the campus scene.");

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : CreateCampusScene();
            var first = new EditorBuildSettingsScene(ScenePath, true);
            if (EditorBuildSettings.scenes.Length == 0 || EditorBuildSettings.scenes[0].path != ScenePath || !EditorBuildSettings.scenes[0].enabled)
                EditorBuildSettings.scenes = new[] { first }.Concat(EditorBuildSettings.scenes.Where(s => s.path != ScenePath)).ToArray();
            PlayerSettings.productName = "Feicui Campus";
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = scene.GetRootGameObjects().FirstOrDefault(o => o.GetComponent<CampusGame>());
        }

        private static Scene CreateCampusScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded || SceneManager.GetActiveScene() != scene)
                throw new InvalidOperationException("Could not activate the new campus scene.");
            var root = new GameObject("Feicui Campus · Game");
            var game = root.AddComponent<CampusGame>();
            var cameraObject = new GameObject("Campus · Third-person camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetPositionAndRotation(CampusLayout.PlayerStart + CampusLayout.StartRotation * new Vector3(0, 2.6f, -5.2f), Quaternion.Euler(8, 180, 0));
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 64;
            cameraObject.AddComponent<AudioListener>();
            SerializedObject config = new SerializedObject(game);
            config.FindProperty("sceneCamera").objectReferenceValue = camera;
            config.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save the new campus scene.");
            return scene;
        }
    }
}




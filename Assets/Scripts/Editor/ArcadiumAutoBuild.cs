#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Arcadium.Editor
{
    /// <summary>
    /// After scripts compile, rebuilds Boot + Arena once per BuildVersion so the 3D colosseum, boss rig,
    /// HUD and cutscenes are in the saved scenes without a manual menu click. Skips (and logs) if a scene
    /// has unsaved changes. Menu: Arcadium/Build Boot + Arena Scenes still works any time.
    /// </summary>
    [InitializeOnLoad]
    public static class ArcadiumAutoBuild
    {
        const string BuildVersion = "quaternius-trex-v8";
        const string StampFile = "Library/ArcadiumSceneBuild.txt";

        static ArcadiumAutoBuild()
        {
            EditorApplication.delayCall += Tick;
        }

        static void Tick()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += Tick;
                return;
            }

            try
            {
                if (File.Exists(StampFile) && File.ReadAllText(StampFile).Trim() == BuildVersion) return;
            }
            catch (IOException) { }

            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                if (EditorSceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogWarning("[Arcadium] Scenes need a rebuild but a scene has unsaved changes. " +
                                     "Save it, then run Arcadium > Build Boot + Arena Scenes.");
                    return;
                }
            }

            try
            {
                ArcadiumBootstrap.BuildAll();
                File.WriteAllText(StampFile, BuildVersion);
                EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
            }
            catch (Exception e)
            {
                Debug.LogError("[Arcadium] Auto scene build failed: " + e);
            }
        }
    }
}
#endif




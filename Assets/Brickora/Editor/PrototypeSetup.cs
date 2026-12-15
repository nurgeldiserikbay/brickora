#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Brickora.Editor
{
    public static class PrototypeSetup
    {
        const string ScenePath="Assets/Brickora/Scenes/Brickora.unity";
        [MenuItem("Brickora/Create or open prototype")]
        public static void Create()
        {
            if(EditorApplication.isPlaying) return;
            EnsureMaterial();
            if(File.Exists(ScenePath)){
                if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory("Assets/Brickora/Scenes");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Brickora").AddComponent<BrickoraGame>();
            EditorSceneManager.SaveScene(scene,ScenePath);
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
            PlayerSettings.productName="Brickora";
            PlayerSettings.companyName="The Light Come";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android,"com.thelightcome.brickora");
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft=true;
            PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.allowedAutorotateToPortrait=false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
            AssetDatabase.SaveAssets();
            Debug.Log("Brickora scene ready. Press Play.");
        }
        static void EnsureMaterial()
        {
            const string folder="Assets/Brickora/Resources";
            const string path=folder+"/BrickoraPlastic.mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(path)!=null)return;
            Directory.CreateDirectory(folder);AssetDatabase.Refresh();
            var shader=Shader.Find("Standard");
            if(shader==null)throw new System.InvalidOperationException("Built-in Standard shader not available.");
            var material=new Material(shader){name="BrickoraPlastic",enableInstancing=true};
            AssetDatabase.CreateAsset(material,path);AssetDatabase.SaveAssets();
        }
    }
}
#endif

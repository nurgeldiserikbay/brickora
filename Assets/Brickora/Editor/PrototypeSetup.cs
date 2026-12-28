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
        internal const string ScenePath="Assets/Brickora/Scenes/Brickora.unity";
        [MenuItem("Brickora/Create or open prototype")]
        public static void Create()
        {
            if(EditorApplication.isPlaying) return;
            EnsureMaterial();
            ConfigurePlayer();
            if(File.Exists(ScenePath)){
                if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()){EditorSceneManager.OpenScene(ScenePath);RegisterScene();}
                return;
            }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            CreateScene();
            Debug.Log("Brickora scene ready. Press Play.");
        }
        internal static void PrepareForBuild()
        {
            EnsureMaterial();ConfigurePlayer();
            if(File.Exists(ScenePath))EditorSceneManager.OpenScene(ScenePath);else CreateScene();
            RegisterScene();
            AssetDatabase.SaveAssets();
        }
        static void CreateScene()
        {
            Directory.CreateDirectory("Assets/Brickora/Scenes");
            AssetDatabase.Refresh();
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            new GameObject("Brickora").AddComponent<BrickoraGame>();
            EditorSceneManager.SaveScene(scene,ScenePath);
            RegisterScene();
        }
        static void RegisterScene()=>EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        static void ConfigurePlayer()
        {
            PlayerSettings.productName="Brickora";
            PlayerSettings.companyName="The Light Come";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android,"com.thelightcome.brickora");
            // Free rotation in the manifest, so Play also offers the game to
            // devices that cannot stand upright; at run time phones are held
            // upright and wide devices may turn (BrickoraGame.Orientation).
            PlayerSettings.defaultInterfaceOrientation=UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft=true;
            PlayerSettings.allowedAutorotateToLandscapeRight=true;
            PlayerSettings.allowedAutorotateToPortrait=true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown=false;
            AssetDatabase.SaveAssets();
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

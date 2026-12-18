#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.SceneManagement;
using Brickora.Core;

namespace Brickora.Editor
{
    public static class ProjectVerification
    {
        [MenuItem("Brickora/Verify project")]
        public static void Verify()
        {
            if(EditorApplication.isPlaying)throw new BuildFailedException("Stop Play Mode before verification.");
            if(!Application.isBatchMode&&!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            PrototypeSetup.PrepareForBuild();
            ValidatePreparedProject();
        }

        internal static void ValidatePreparedProject()
        {
            GeometryAudit.Validate();
            SpatialUnityAudit.Validate();
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int count=0;
            void CheckLevel(Puzzle puzzle)
            {
                if(!names.Add(puzzle.Name))throw new BuildFailedException("Duplicate puzzle name: "+puzzle.Name);
                if(puzzle.Spatial!=null)
                {
                    // Staged free-space level: the build guide must reach completion.
                    var spatial=puzzle.Spatial;var build=spatial.CreateBuild();var guide=new SpatialGuide(spatial);
                    for(int i=0;i<spatial.Target.Count;i++)
                        if(!guide.TryHint(build,guide.Evaluate(build.Parts),out var part)||!build.Place(part))
                            throw new BuildFailedException("Unsolvable guided path: "+puzzle.Name);
                    if(!spatial.IsComplete(build))throw new BuildFailedException("Guided path did not complete "+puzzle.Name);
                    count++;return;
                }
                if(!LevelFile.TryCreate(puzzle.Name,puzzle.Target,out _,out var error))
                    throw new BuildFailedException(puzzle.Name+": "+error);
                var game=new Assembly(puzzle);
                for(int i=0;i<puzzle.Target.Count;i++)
                    if(!AssemblyHint.TryNext(game,out var brick)||!game.Place(brick))
                        throw new BuildFailedException("Unsolvable hint path: "+puzzle.Name);
                if(!game.Complete)throw new BuildFailedException("Hint path did not complete "+puzzle.Name);
                count++;
            }
            foreach(var puzzle in Levels.All)CheckLevel(puzzle);
            foreach(var asset in Resources.LoadAll<TextAsset>("BrickoraLevels")){
                if(!LevelFile.TryDecode(asset.text,out var puzzle,out var error))
                    throw new BuildFailedException("Invalid level asset "+asset.name+": "+error);
                CheckLevel(puzzle);
            }
            var scene=SceneManager.GetActiveScene();
            var components=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BrickoraGame>(true)).ToArray();
            if(components.Length!=1||!components[0].isActiveAndEnabled)
                throw new BuildFailedException("The prototype scene must contain one enabled BrickoraGame.");
            var material=Resources.Load<Material>("BrickoraPlastic");
            if(material==null||material.shader==null||!material.shader.isSupported)
                throw new BuildFailedException("The plastic material is missing or unsupported on the active editor graphics device.");
            Debug.Log("BRICKORA_PROJECT_VERIFIED "+count+" puzzles, scene and material. Play Mode and device tests are still required.");
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Brickora.Core;

namespace Brickora.Editor
{
    public sealed class LevelDesigner : EditorWindow
    {
        string levelName="New Model", status="Select a part and click a legal cell.";
        Shape shape=Shape.Square; Ink ink=Ink.Blue;
        int layer,turn;
        readonly LevelDraft draft=new LevelDraft();
        IReadOnlyList<Brick> bricks=>draft.Bricks;
        int selectedIndex=-1;
        bool autoLayer=true;
        Vector2 scroll;
        [MenuItem("Brickora/Level designer")]
        static void Open()=>GetWindow<LevelDesigner>("Brickora Levels");
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Build a new puzzle",EditorStyles.boldLabel);
            levelName=EditorGUILayout.TextField("Level name",levelName);
            shape=(Shape)EditorGUILayout.EnumPopup("Shape",shape);
            ink=(Ink)EditorGUILayout.EnumPopup("Color",ink);
            turn=EditorGUILayout.Popup("Rotation",turn,new[]{"0 degrees","90 degrees"});
            autoLayer=EditorGUILayout.Toggle("Auto landing height",autoLayer);
            using(new EditorGUI.DisabledScope(autoLayer))layer=EditorGUILayout.IntSlider("Base layer",layer,0,Assembly.MaxHeight-1);
            var p=new Part(shape,ink);
            if(!p.IsValid)EditorGUILayout.HelpBox("Tiles, slopes, round parts and the extra colours are free-space only. Author them with Tools/LevelForge.",MessageType.Info);
            EditorGUILayout.LabelField(p.ToString()+" | "+bricks.Count+" bricks");
            var candidates=draft.Candidates(p,turn).ToDictionary(b=>(b.X,b.Z));
            bool changed=false;
            for(int z=Assembly.Size-1;z>=0;z--){
                EditorGUILayout.BeginHorizontal();
                for(int x=0;x<Assembly.Size;x++){
                    bool found=candidates.TryGetValue((x,z),out var b);
                    bool legal=found&&(autoLayer||b.Y==layer)&&!changed;
                    bool existing=bricks.Any(a=>a.X<=x&&x<a.X+a.W&&a.Z<=z&&z<a.Z+a.D&&a.Y<=layer&&layer<a.Top);
                    var old=GUI.backgroundColor;
                    GUI.backgroundColor=legal?new Color(.55f,.87f,.67f):existing?new Color(.65f,.65f,.65f):old;
                    using(new EditorGUI.DisabledScope(!legal)){
                        if(GUILayout.Button(legal?(autoLayer?"+"+b.Y:"+"):existing?"#":"·",GUILayout.Width(36),GUILayout.Height(32))&&draft.TryAdd(b)){
                            selectedIndex=bricks.Count-1;changed=true;status="Brick added.";
                        }
                    }
                    GUI.backgroundColor=old;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField("Green: valid anchor; +number is the landing layer. Grey: occupied at the manual layer.",EditorStyles.wordWrappedLabel);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(!draft.CanUndo))if(GUILayout.Button("Undo")&&draft.Undo()){selectedIndex=-1;status="Action undone.";}
            using(new EditorGUI.DisabledScope(!draft.CanRedo))if(GUILayout.Button("Redo")&&draft.Redo()){selectedIndex=-1;status="Action restored.";}
            using(new EditorGUI.DisabledScope(!draft.CanRemove(selectedIndex)))if(GUILayout.Button("Remove selected")&&draft.TryRemove(selectedIndex)){selectedIndex=-1;status="Brick removed.";}
            using(new EditorGUI.DisabledScope(bricks.Count==0))if(GUILayout.Button("Clear")&&EditorUtility.DisplayDialog("Clear draft?","Remove all bricks?","Clear","Cancel")){draft.Clear();selectedIndex=-1;status="Draft cleared.";}
            if(GUILayout.Button("Import"))Import();
            if(GUILayout.Button("Save level")){
                try{Export();}catch(IOException e){status=e.Message;}catch(UnauthorizedAccessException e){status=e.Message;}
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(status,MessageType.Info);
            EditorGUILayout.LabelField("Assembly order",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Undo/Redo applies to brick geometry, not the level name.",EditorStyles.wordWrappedLabel);
            for(int i=0;i<bricks.Count;i++){
                var b=bricks[i];
                if(GUILayout.Toggle(selectedIndex==i,$"{i+1}. {b.Part} ({b.X}, {b.Y}, {b.Z}) / {b.Turn*90}°","Button"))selectedIndex=i;
            }
            EditorGUILayout.EndScrollView();
        }
        void Import()
        {
            string path=EditorUtility.OpenFilePanel("Import Brickora level","","txt");
            if(string.IsNullOrEmpty(path))return;
            try{
                if(new FileInfo(path).Length>65536){status="Level file too large.";return;}
                if(!LevelFile.TryDecode(File.ReadAllText(path),out var puzzle,out status))return;
                if(puzzle.Spatial!=null){status="Staged 3D levels are authored with Tools/LevelForge, not the board designer.";return;}
                if(!draft.TryImport(puzzle)){status="Invalid draft.";return;}
                levelName=puzzle.Name;selectedIndex=-1;status="Imported valid level.";
            }catch(IOException e){status=e.Message;}catch(UnauthorizedAccessException e){status=e.Message;}
        }
        void Export()
        {
            if(!draft.TryExport(levelName,out var puzzle,out status))return;
            if(Levels.All.Any(p=>string.Equals(p.Name,levelName,StringComparison.OrdinalIgnoreCase))){status="Name already used by a built-in level.";return;}
            const string folder="Assets/Brickora/Resources/BrickoraLevels";
            Directory.CreateDirectory(folder);
            string path=Path.GetFullPath(Path.Combine(folder,levelName.Replace(' ','-')+".txt"));
            foreach(string other in Directory.EnumerateFiles(folder,"*",SearchOption.AllDirectories).Where(f=>string.Equals(Path.GetExtension(f),".txt",StringComparison.OrdinalIgnoreCase)).Select(Path.GetFullPath)){
                if(string.Equals(other,path,StringComparison.OrdinalIgnoreCase)&&other!=path){status="Case-insensitive filename conflict.";return;}
                if(other!=path&&LevelFile.TryDecode(File.ReadAllText(other),out var existing,out _)&&string.Equals(existing.Name,levelName,StringComparison.OrdinalIgnoreCase)){status="Level name already exists.";return;}
            }
            if(File.Exists(path)){
                if(!LevelFile.TryDecode(File.ReadAllText(path),out var existing,out _)||existing.Name!=levelName){status="Filename belongs to another level.";return;}
                if(!existing.Target.SequenceEqual(puzzle.Target)){status="Existing level geometry is immutable. Use a new name for a changed model to preserve saves.";return;}
                status="Identical level already exists.";return;
            }
            File.WriteAllText(path,LevelFile.Encode(puzzle));
            AssetDatabase.Refresh();status="Saved and validated. Available after the next game launch: "+path;
        }
    }
}
#endif

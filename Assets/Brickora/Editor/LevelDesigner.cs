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
        List<Brick> bricks=new List<Brick>();
        Vector2 scroll;
        [MenuItem("Brickora/Level designer")]
        static void Open()=>GetWindow<LevelDesigner>("Brickora Levels");
        bool Legal(Brick b)
        {
            if(bricks.Count>=LevelFile.MaxParts)return false;
            var a=new Assembly(new Puzzle("Draft",bricks.Concat(new[]{b}).ToArray()));
            return a.TryRestore(bricks)&&a.CanPlace(b);
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Build a new puzzle",EditorStyles.boldLabel);
            levelName=EditorGUILayout.TextField("Level name",levelName);
            shape=(Shape)EditorGUILayout.EnumPopup("Shape",shape);
            ink=(Ink)EditorGUILayout.EnumPopup("Color",ink);
            turn=EditorGUILayout.Popup("Rotation",turn,new[]{"0 degrees","90 degrees"});
            layer=EditorGUILayout.IntSlider("Base layer",layer,0,Assembly.MaxHeight-1);
            var p=new Part(shape,ink);
            EditorGUILayout.LabelField(p.ToString()+" | "+bricks.Count+" bricks");
            for(int z=Assembly.Size-1;z>=0;z--){
                EditorGUILayout.BeginHorizontal();
                for(int x=0;x<Assembly.Size;x++){
                    var b=new Brick(p,x,layer,z,turn);
                    var existing=bricks.FindIndex(a=>a.X<=x&&x<a.X+a.W&&a.Z<=z&&z<a.Z+a.D&&a.Y<=layer&&layer<a.Top);
                    bool legal=Legal(b);var old=GUI.backgroundColor;
                    GUI.backgroundColor=existing>=0?new Color(.65f,.65f,.65f):legal?new Color(.55f,.87f,.67f):old;
                    using(new EditorGUI.DisabledScope(!legal)){
                        if(GUILayout.Button(existing>=0?"#":legal?"+":"·",GUILayout.Width(36),GUILayout.Height(32))){
                            bricks.Add(b);status="Brick added.";
                        }
                    }
                    GUI.backgroundColor=old;
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.LabelField("Green: valid placement. Grey: occupied cell. Use Base layer to stack parts.",EditorStyles.wordWrappedLabel);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(bricks.Count==0)){
                if(GUILayout.Button("Undo last")){bricks.RemoveAt(bricks.Count-1);status="Last brick removed.";}
                if(GUILayout.Button("Clear")&&EditorUtility.DisplayDialog("Clear draft?","Remove all bricks?","Clear","Cancel"))bricks.Clear();
            }
            if(GUILayout.Button("Import"))Import();
            if(GUILayout.Button("Save level"))Export();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox(status,MessageType.Info);
            EditorGUILayout.LabelField("Assembly order",EditorStyles.boldLabel);
            for(int i=0;i<bricks.Count;i++){
                var b=bricks[i];EditorGUILayout.LabelField((i+1)+". "+b.Part,$"({b.X}, {b.Y}, {b.Z}) / {b.Turn*90}°");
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
                levelName=puzzle.Name;bricks=puzzle.Target.ToList();status="Imported valid level.";
            }catch(IOException e){status=e.Message;}catch(UnauthorizedAccessException e){status=e.Message;}
        }
        void Export()
        {
            if(!LevelFile.TryCreate(levelName,bricks,out var puzzle,out status))return;
            if(Levels.All.Any(p=>string.Equals(p.Name,levelName,StringComparison.OrdinalIgnoreCase))){status="Name already used by a built-in level.";return;}
            const string folder="Assets/Brickora/Resources/BrickoraLevels";
            Directory.CreateDirectory(folder);
            string path=folder+"/"+levelName.Replace(' ','-')+".txt";
            foreach(string other in Directory.GetFiles(folder,"*.txt")){
                if(string.Equals(other,path,StringComparison.OrdinalIgnoreCase)&&other!=path){status="Case-insensitive filename conflict.";return;}
                if(other!=path&&LevelFile.TryDecode(File.ReadAllText(other),out var existing,out _)&&string.Equals(existing.Name,levelName,StringComparison.OrdinalIgnoreCase)){status="Level name already exists.";return;}
            }
            if(File.Exists(path)){
                if(!LevelFile.TryDecode(File.ReadAllText(path),out var existing,out _)||existing.Name!=levelName){status="Filename belongs to another level.";return;}
                if(!EditorUtility.DisplayDialog("Replace level?","Existing player saves may be invalidated.","Replace","Cancel"))return;
            }
            File.WriteAllText(path,LevelFile.Encode(puzzle));
            AssetDatabase.Refresh();status="Saved and validated. Available after the next game launch: "+path;
        }
    }
}
#endif

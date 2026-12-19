using System;
using System.Collections.Generic;
using Brickora.Core;
using UnityEngine;

namespace Brickora
{
    // Keeps the ordered rendering list aligned with an immutable build
    // snapshot without allocating new GameObjects for unchanged pieces.
    public sealed class SpatialSceneViewCache
    {
        readonly Dictionary<int,(SpatialPart part,GameObject view,Renderer renderer)> views =
            new Dictionary<int,(SpatialPart,GameObject,Renderer)>();
        readonly HashSet<int> live=new HashSet<int>();
        readonly List<int> removed=new List<int>();

        public void Sync(IReadOnlyList<SpatialPart> snapshot,Func<SpatialPart,GameObject> create,
            Func<Ink,Material> material,Action<GameObject> release,List<GameObject> ordered)
        {
            live.Clear();ordered.Clear();
            foreach(var part in snapshot)
            {
                live.Add(part.Id);
                if(!views.TryGetValue(part.Id,out var entry)||entry.view==null||
                    entry.part.Definition!=part.Definition||entry.part.Ink!=part.Ink)
                {
                    if(entry.view!=null)Retire(entry.view,release);
                    var view=create(part);
                    entry=(part,view,view.GetComponentInChildren<Renderer>(true));
                    views[part.Id]=entry;
                }
                entry.view.SetActive(true);
                entry.view.transform.localPosition=SpatialDragProjection.LocalPosition(part.Pose);
                entry.view.transform.localRotation=SpatialDragProjection.LocalRotation(part.Pose);
                if(entry.renderer!=null)
                {
                    var desired=material(part.Ink);
                    if(entry.renderer.sharedMaterial!=desired)entry.renderer.sharedMaterial=desired;
                }
                views[part.Id]=(part,entry.view,entry.renderer);
                ordered.Add(entry.view);
            }
            removed.Clear();
            foreach(int id in views.Keys)if(!live.Contains(id))removed.Add(id);
            foreach(int id in removed)
            {
                var view=views[id].view;
                if(view!=null)Retire(view,release);
                views.Remove(id);
            }
            removed.Clear();
        }

        static void Retire(GameObject view,Action<GameObject> release)
        { view.SetActive(false);release(view); }

        public void RestoreMaterials(Func<Ink,Material> material)
        {
            foreach(var entry in views.Values)if(entry.renderer!=null)
            {
                var desired=material(entry.part.Ink);
                if(entry.renderer.sharedMaterial!=desired)entry.renderer.sharedMaterial=desired;
            }
        }
        public void SetMaterial(int id,Material material)
        { if(views.TryGetValue(id,out var entry)&&entry.renderer!=null)entry.renderer.sharedMaterial=material; }

        public GameObject View(int id)=>views.TryGetValue(id,out var entry)?entry.view:null;

        // Used when the owning scene has independently destroyed every view.
        public void Forget(){views.Clear();live.Clear();removed.Clear();}
    }
}

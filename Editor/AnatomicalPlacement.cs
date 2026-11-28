using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EasyCharacterAnimation
{
    public sealed class AnatomicalPlacement : IDisposable
    {
        readonly List<MeshCollider> colliders=new List<MeshCollider>();
        readonly List<Mesh> meshes=new List<Mesh>();
        Scene scene;
        public AnatomicalPlacement(GameObject model)
        {
            scene=EditorSceneManager.NewPreviewScene();
            foreach(var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if(!(r is MeshRenderer)&&!(r is SkinnedMeshRenderer))continue;
                Mesh mesh;if(r is SkinnedMeshRenderer s){mesh=new Mesh();s.BakeMesh(mesh);meshes.Add(mesh);}else mesh=r.GetComponent<MeshFilter>()?.sharedMesh;
                if(mesh==null)continue;var go=new GameObject("Anatomy Surface"){hideFlags=HideFlags.HideAndDontSave};SceneManager.MoveGameObjectToScene(go,scene);
                go.transform.SetPositionAndRotation(r.transform.position,r.transform.rotation);go.transform.localScale=r.transform.lossyScale;
                var collider=go.AddComponent<MeshCollider>();collider.sharedMesh=mesh;colliders.Add(collider);
            }
            Physics.SyncTransforms();
        }
        public bool Raycast(Ray ray,out RaycastHit best)
        {
            best=default;float distance=float.MaxValue;bool found=false;
            foreach(var c in colliders)if(c.Raycast(ray,out var hit,100000)&&hit.distance<distance){best=hit;distance=hit.distance;found=true;}return found;
        }
        public static void Set(GameObject model,HumanBodyBones role,Vector3 world,bool mirror)
        {
            var data=model.GetComponent<AnatomicalLandmarks>()??Undo.AddComponent<AnatomicalLandmarks>(model);Undo.RecordObject(data,"Отметить анатомическую точку");
            void Put(HumanBodyBones r,Vector3 p){var item=data.points.FirstOrDefault(x=>x.role==r);if(item==null){item=new AnatomicalPoint{role=r};data.points.Add(item);}item.localPosition=model.transform.InverseTransformPoint(p);}
            Put(role,world);
            if(mirror){string s=role.ToString();string other=s.StartsWith("Left")?"Right"+s.Substring(4):s.StartsWith("Right")?"Left"+s.Substring(5):"";if(Enum.TryParse(other,out HumanBodyBones r)){var p=model.transform.InverseTransformPoint(world);p.x=-p.x;Put(r,model.transform.TransformPoint(p));}}
            EditorSceneManager.MarkSceneDirty(model.scene);
        }
        public static int Fit(GameObject model,GameObject rig)
        {
            ManualRigTools.RequireScene(rig);var data=model.GetComponent<AnatomicalLandmarks>();var map=rig.GetComponent<HumanoidBoneMap>();
            if(data==null||map==null)throw new InvalidOperationException("Сначала отметь точки на модели и назначь роли скелета.");
            var all=rig.GetComponentsInChildren<Transform>(true).Where(t=>t!=rig.transform).ToArray();var positions=all.ToDictionary(t=>t,t=>t.position);int count=0;
            foreach(var p in data.points){var b=map.Get(p.role);if(b!=null){positions[b]=model.transform.TransformPoint(p.localPosition);count++;}}
            Undo.RecordObjects(all.Cast<UnityEngine.Object>().ToArray(),"Подогнать по анатомическим точкам");foreach(var t in all)t.position=positions[t];
            AdvancedSkeletonTools.RefreshTwists(rig,true);
            EditorSceneManager.MarkSceneDirty(rig.scene);return count;
        }
        public void Dispose(){if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);foreach(var m in meshes)UnityEngine.Object.DestroyImmediate(m);meshes.Clear();colliders.Clear();scene=default;}
    }
}

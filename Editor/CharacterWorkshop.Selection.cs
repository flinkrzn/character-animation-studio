using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public sealed partial class CharacterWorkshop
    {
        [SerializeField] List<Transform> selectedBones=new List<Transform>();
        [SerializeField] GameObject selectionRoot;
        Transform[] editingTargets=Array.Empty<Transform>(),groupEditOrder=Array.Empty<Transform>();
        UnityEngine.UIElements.Label selectionCount;
        bool syncingSelection;
        bool IsBoneSelected(Transform bone)=>bone!=null&&selectedBones.Contains(bone);
        static int Depth(Transform bone){int depth=0;while(bone.parent!=null){depth++;bone=bone.parent;}return depth;}
        Vector3 SelectionPivot()
        {
            if(selectedBones.Count<2)return Bone!=null?Bone.position:Vector3.zero;
            var sum=Vector3.zero;foreach(var bone in selectedBones)sum+=bone.position;return sum/selectedBones.Count;
        }
        void RefreshSelection()
        {
            var root=EditRig;
            if(selectionRoot!=root){selectedBones.Clear();selectionRoot=root;boneIndex=0;}
            selectedBones.RemoveAll(b=>b==null||!bones.Contains(b));
            if(selectedBones.Count>0&&!selectedBones.Contains(Bone))boneIndex=Array.IndexOf(bones,selectedBones[selectedBones.Count-1]);
            if(selectedBones.Count==0&&Bone!=null)selectedBones.Add(Bone);
        }
        bool SelectViewport(Transform selected,bool additive)
        {
            if(selected==null)return false;
            if(!bones.Contains(selected)){if(!additive){selectedBones.Clear();RefreshBoneControls();}PickViewport(selected);return true;}
            if(additive)
            {
                if(selectedBones.Contains(selected))
                {
                    selectedBones.Remove(selected);boneIndex=selectedBones.Count>0?Array.IndexOf(bones,selectedBones[selectedBones.Count-1]):-1;
                    if(tab==8)poseSelection=Bone;
                    SyncHierarchySelection();RefreshBoneControls();viewport?.RenderNow();SceneView.RepaintAll();return false;
                }
                selectedBones.Add(selected);
            }
            else if(!selectedBones.Contains(selected)){selectedBones.Clear();selectedBones.Add(selected);}
            PickViewport(selected,false);SyncHierarchySelection();RefreshBoneControls();viewport?.RenderNow();return true;
        }
        void SyncHierarchySelection()
        {
            syncingSelection=true;
            try{Selection.objects=selectedBones.OrderByDescending(b=>b==Bone).Select(b=>(UnityEngine.Object)b.gameObject).ToArray();}
            finally{syncingSelection=false;}
        }
        void PrepareGroupEdit(Transform target)
        {
            editingTargets=bones.Contains(target)&&selectedBones.Contains(target)&&selectedBones.Count>1?selectedBones.OrderBy(Depth).ToArray():new[]{target};
            Undo.RegisterCompleteObjectUndo(editingTargets.Cast<UnityEngine.Object>().ToArray(),"Переместить выбранные кости");
            pinned=(tab==0||tab==6||tab==7)&&pinChildren?editingTargets.SelectMany(t=>t.Cast<Transform>()).Distinct().Where(t=>!editingTargets.Contains(t)).ToDictionary(t=>t,t=>(t.position,t.rotation)):null;
            groupEditOrder=editingTargets.Concat(pinned!=null?pinned.Keys:Enumerable.Empty<Transform>()).Distinct().OrderBy(Depth).ToArray();
            if(tab==0||tab==6||tab==7)foreach(var bone in editingTargets)RegisterMirrorUndo(bone);
        }
        void TransformGroup(Vector3 movement,Quaternion rotation)
        {
            var pivot=Vector3.zero;foreach(var bone in editingTargets)pivot+=bone.position;pivot/=editingTargets.Length;
            var desired=editingTargets.ToDictionary(t=>t,t=>(pivot+rotation*(t.position-pivot)+movement,rotation*t.rotation));
            if(pinned!=null)foreach(var item in pinned)desired[item.Key]=item.Value;
            foreach(var bone in groupEditOrder)if(bone!=null){var pose=desired[bone];bone.SetPositionAndRotation(pose.Item1,pose.Item2);}
            if(MirrorEdits&&(tab==0||tab==6||tab==7))foreach(var bone in editingTargets)
            {
                var other=AdvancedSkeletonTools.Opposite(EditRig,bone);if(!editingTargets.Contains(other))AdvancedSkeletonTools.Mirror(EditRig,bone,pinChildren);
            }
            foreach(var bone in editingTargets){var pose=desired[bone];bone.SetPositionAndRotation(pose.Item1,pose.Item2);}
        }
    }
}

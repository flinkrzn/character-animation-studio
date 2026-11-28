using System;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace EasyCharacterAnimation
{
    public sealed class WeightPaintSession : IDisposable
    {
        public SkinnedMeshRenderer skin;
        public Mesh editable;
        public float radius = .08f, strength = .25f, target = 1;
        public int selectedBone;
        public bool enabled, showColors = true;
        Mesh baked;
        public Mesh DisplayMesh => baked;
        public int Revision { get; private set; }
        GameObject colliderObject;
        MeshCollider collider;
        Material material;
        Vector3[] positions;
        BoneWeight[] weights;
        bool stroke;
        int strokeGroup;
        public bool Raycast(Ray ray,out RaycastHit hit) => collider.Raycast(ray,out hit,10000);
        public void BeginStroke()
        {
            if(editable==null)throw new InvalidOperationException("Сначала создай редактируемую копию меша.");
            if(stroke)return;Undo.IncrementCurrentGroup();strokeGroup=Undo.GetCurrentGroup();Undo.RegisterCompleteObjectUndo(editable,"Рисовать веса");stroke=true;
        }
        public void EndStroke()
        {
            if(!stroke)return;Undo.CollapseUndoOperations(strokeGroup);stroke=false;AssetDatabase.SaveAssets();
        }
        public WeightPaintSession(SkinnedMeshRenderer renderer)
        {
            skin = renderer;
            if (skin == null || skin.sharedMesh == null) throw new InvalidOperationException("Выбери SkinnedMeshRenderer.");
            var counts = skin.sharedMesh.GetBonesPerVertex();
            bool tooMany = false; foreach (byte count in counts) if (count > 4) { tooMany = true; break; }
            if (tooMany) throw new InvalidOperationException("Кисть этой версии поддерживает до 4 влияний на вершину. Меши с большим числом влияний не изменяются.");
            baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            colliderObject = new GameObject("ECA Weight Brush Collider") { hideFlags = HideFlags.HideAndDontSave };
            collider = colliderObject.AddComponent<MeshCollider>();
            collider.cookingOptions &= ~MeshColliderCookingOptions.UseFastMidphase;
            material = new Material(Shader.Find("Hidden/ECA/Weights")) { hideFlags = HideFlags.HideAndDontSave };
            try{Refresh();}catch{Dispose();throw;}
        }
        public void MakeEditable()
        {
            MotionBuilder.EnsureFolder();
            editable = UnityEngine.Object.Instantiate(skin.sharedMesh); editable.name = skin.sharedMesh.name + "_Weights";
            AssetDatabase.CreateAsset(editable, AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output + "/EditableWeights.asset"));
            Undo.RecordObject(skin, "Создать копию весов"); skin.sharedMesh = editable;
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin); AssetDatabase.SaveAssets(); Refresh();
        }
        public void Refresh()
        {
            if (skin == null || skin.sharedMesh==null || baked == null) return;
            editable=AssetDatabase.GetAssetPath(skin.sharedMesh).StartsWith(MotionBuilder.Output+"/EditableWeights",StringComparison.Ordinal)?skin.sharedMesh:null;
            if(editable==null)enabled=false;
            skin.BakeMesh(baked); positions = baked.vertices; weights = skin.sharedMesh.boneWeights;
            if(positions.Length==0||weights.Length!=positions.Length)throw new InvalidOperationException("У меша нет полных весов для кисти.");
            colliderObject.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            colliderObject.transform.localScale = skin.transform.lossyScale;
            collider.sharedMesh = null; collider.sharedMesh = baked;
            Colors();
        }
        public void Colors()
        {
            if (baked == null || weights == null) return;
            baked.colors = weights.Select(w => Color.Lerp(new Color(.08f,.2f,1), new Color(1,.15f,.02f), Influence(w, selectedBone))).ToArray();
            Revision++;
            SceneView.RepaintAll();
        }
        public static float Influence(BoneWeight w, int bone)
        {
            return (w.boneIndex0 == bone ? w.weight0 : 0) + (w.boneIndex1 == bone ? w.weight1 : 0) + (w.boneIndex2 == bone ? w.weight2 : 0) + (w.boneIndex3 == bone ? w.weight3 : 0);
        }
        public void SmoothCopy(int passes,float blend)
        {
            if(skin==null||skin.sharedMesh==null)throw new InvalidOperationException("Выбери меш персонажа.");
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Mesh source=skin.sharedMesh;
            BoneWeight[] result;
            try
            {
                result=SkinBindingTools.Smooth(source.vertices,source.triangles,source.boneWeights,skin.bones.Length,new SkinBindingSettings{smoothingPasses=passes,smoothing=blend},(p,message)=>{if(EditorUtility.DisplayCancelableProgressBar("Сглаживание весов",message,p))throw new OperationCanceledException("Сглаживание отменено. Веса не изменены.");});
            }
            finally{EditorUtility.ClearProgressBar();}
            MakeEditable();Undo.RegisterCompleteObjectUndo(editable,"Сгладить веса");editable.boneWeights=result;EditorUtility.SetDirty(editable);AssetDatabase.SaveAssetIfDirty(editable);Refresh();Undo.CollapseUndoOperations(group);
        }
        public static BoneWeight SetInfluence(BoneWeight w, int bone, float value, int fallback)
        {
            var indices = new[] { w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3 };
            var values = new[] { w.weight0, w.weight1, w.weight2, w.weight3 };
            int slot = -1;
            for (int i=0;i<4;i++) if(indices[i]==bone && values[i]>0) { slot=i; break; }
            if (slot < 0) { slot=0; for(int i=1;i<4;i++) if(values[i]<values[slot])slot=i; indices[slot]=bone; }
            float other = 0; for(int i=0;i<4;i++) if(i!=slot) { if(indices[i]==bone)values[i]=0; other+=values[i]; }
            value=Mathf.Clamp01(value);
            if (other < .000001f && value < 1)
            {
                int second=(slot+1)%4; indices[second]=fallback; values[second]=1; other=1;
            }
            for(int i=0;i<4;i++) if(i!=slot)values[i]=values[i]/Mathf.Max(.000001f,other)*(1-value);
            values[slot]=value;
            var order=Enumerable.Range(0,4).OrderByDescending(i=>values[i]).ToArray();
            return new BoneWeight { boneIndex0=indices[order[0]],boneIndex1=indices[order[1]],boneIndex2=indices[order[2]],boneIndex3=indices[order[3]], weight0=values[order[0]],weight1=values[order[1]],weight2=values[order[2]],weight3=values[order[3]] };
        }
        public int Paint(Vector3 worldPoint)
        {
            if (editable == null || skin.sharedMesh != editable) throw new InvalidOperationException("Сначала создай редактируемую копию меша.");
            if (selectedBone < 0 || selectedBone >= skin.bones.Length) throw new InvalidOperationException("У выбранного меша нет этой кости. Выбери другую кость или другой меш.");
            if (skin.bones.Length < 2) throw new InvalidOperationException("Нужно минимум две кости для нормализации весов.");
            int fallback=selectedBone == 0 ? 1 : 0;
            int parent=Array.IndexOf(skin.bones,skin.bones[selectedBone].parent); if(parent>=0 && parent!=selectedBone)fallback=parent;
            int changed=0;
            for(int i=0;i<positions.Length;i++)
            {
                float distance=Vector3.Distance(skin.transform.TransformPoint(positions[i]),worldPoint);
                if(distance>radius)continue;
                float old=Influence(weights[i],selectedBone);
                float value=Mathf.Lerp(old,target,strength * Mathf.Pow(1-distance/Mathf.Max(radius,.0001f),2));
                weights[i]=SetInfluence(weights[i],selectedBone,value,fallback);changed++;
            }
            editable.boneWeights=weights; EditorUtility.SetDirty(editable); Colors(); return changed;
        }
        public void Scene(SceneView view)
        {
            if(skin==null)return;
            if(showColors) Graphics.DrawMesh(baked,skin.transform.localToWorldMatrix,material,0,view.camera);
            if(!enabled || editable==null)return;
            var e=Event.current;
            if(e.alt)return;
            if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
            var ray=HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if(collider.Raycast(ray,out var hit,10000))
            {
                Handles.color=Color.cyan; Handles.DrawWireDisc(hit.point,hit.normal,radius);
                if((e.type==EventType.MouseDown || e.type==EventType.MouseDrag) && e.button==0)
                {
                    BeginStroke();
                    Paint(hit.point);e.Use();view.Repaint();
                }
            }
            if(e.rawType==EventType.MouseUp && stroke)EndStroke();
        }
        public void Dispose()
        {
            if(stroke)Undo.CollapseUndoOperations(strokeGroup);
            if(colliderObject!=null)UnityEngine.Object.DestroyImmediate(colliderObject);
            if(baked!=null)UnityEngine.Object.DestroyImmediate(baked);
            if(material!=null)UnityEngine.Object.DestroyImmediate(material);
        }
    }
}

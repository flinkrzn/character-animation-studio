using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace EasyCharacterAnimation
{
    public static class AutoRigBuilder
    {
        public sealed class Settings
        {
            public bool unreal5;
            public bool fitUnrealToHumanoid;
            public bool fitUnrealToMesh;
            public bool detectArmPose;
            public GameObject reference;
            public GameObject unityTemplate;
            public float armAngle;
            public float shoulderHeight = .78f;
            public float hipHeight = .52f;
            public float shoulderWidth = .12f;
            public bool hideOriginal = true;
            public bool rebindSkinnedCopy;
            public SkinBindingSettings binding=new SkinBindingSettings();
        }
        sealed class Input
        {
            public Renderer renderer;
            public Mesh sharedMesh;
            public Vector3[] bakedNormals;
            public Vector4[] bakedTangents;
            public Transform transform=>renderer.transform;
            public string name=>renderer.name;
        }
        sealed class Joint
        {
            public Transform bone;
            public Vector3 end;
            public bool weighted = true;
        }

        internal static float DetectArmAngle(Bounds bounds,IEnumerable<Vector3[]> geometry,Settings settings)
        {
            float height=bounds.size.y;
            float shoulderX=height*Mathf.Clamp(settings.shoulderWidth,.07f,.2f);
            float shoulderY=bounds.min.y+height*Mathf.Clamp(settings.shoulderHeight,.7f,.86f);
            float reach=bounds.extents.x-shoulderX;
            if(reach<height*.12f)return settings.armAngle;
            // Sample the outer arms on both sides and use the median to reduce the influence of stray vertices.
            var left=new List<float>();var right=new List<float>();
            foreach(var points in geometry)
            foreach(var point in points)
            {
                float dx=point.x-bounds.center.x;
                float span=Mathf.Abs(dx)-shoulderX;
                if(span<reach*.72f||span>reach*.98f||point.y<bounds.min.y+height*.32f||point.y>shoulderY+height*.08f)continue;
                (dx<0?left:right).Add((shoulderY-point.y)/span);
            }
            if(left.Count<3||right.Count<3)return settings.armAngle;
            left.Sort();right.Sort();
            float angle=Mathf.Atan((left[left.Count/2]+right[right.Count/2])*.5f)*Mathf.Rad2Deg;
            return angle<12f?0f:Mathf.Clamp(angle,15f,55f);
        }

        internal static IEnumerable<(string name,string parent,Vector3 position)> EstimateMeshJoints(Bounds bounds,Settings settings,float angle)
        {
            float height=bounds.size.y,cx=bounds.center.x,z=bounds.center.z;
            float hip=Mathf.Clamp(settings.hipHeight,.42f,.6f),shoulder=Mathf.Clamp(settings.shoulderHeight,.7f,.86f);
            float shoulderX=height*Mathf.Clamp(settings.shoulderWidth,.07f,.2f);
            float reach=Mathf.Max(height*.16f,bounds.extents.x-shoulderX);
            float drop=Mathf.Tan(Mathf.Clamp(angle,0,60)*Mathf.Deg2Rad)*reach;
            Vector3 At(float x,float y,float depth=0)=>new Vector3(cx+x,bounds.min.y+height*y,z+depth);
            yield return("Hips",null,At(0,hip));
            yield return("Spine","Hips",At(0,Mathf.Lerp(hip,shoulder,.33f)));
            yield return("Chest","Spine",At(0,Mathf.Lerp(hip,shoulder,.7f)));
            yield return("Neck","Chest",At(0,.87f));
            yield return("Head","Neck",At(0,.93f));
            foreach(string side in new[]{"Left","Right"})
            {
                float sign=side=="Left"?-1:1,hipX=height*.085f*sign;
                yield return(side+"UpperLeg","Hips",At(hipX,hip-.02f));
                yield return(side+"LowerLeg",side+"UpperLeg",At(hipX,(hip-.02f+.055f)*.5f));
                yield return(side+"Foot",side+"LowerLeg",At(hipX,.055f));
                yield return(side+"Toes",side+"Foot",At(hipX,.025f,height*.07f));
                yield return(side+"Shoulder","Chest",At(sign*shoulderX*.6f,shoulder));
                yield return(side+"UpperArm",side+"Shoulder",At(sign*shoulderX,shoulder));
                yield return(side+"LowerArm",side+"UpperArm",At(sign*(shoulderX+reach*.48f),shoulder-drop*.48f/height));
                yield return(side+"Hand",side+"LowerArm",At(sign*(shoulderX+reach*.88f),shoulder-drop*.88f/height));
            }
        }
        public static GameObject Build(GameObject source, Settings settings)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || AnimationMode.InAnimationMode())
                throw new InvalidOperationException("Останови Play и предпросмотр перед созданием скелета.");
            if (source == null) throw new InvalidOperationException("Выбери модель в сцене или prefab/FBX в Project.");
            if (settings.unreal5) UnrealRigTemplate.Validate(settings.reference);
            bool fit=settings.unreal5&&settings.fitUnrealToHumanoid;
            var humanoid=fit?UnrealRigTemplate.FindHumanoid(source):null;
            if(humanoid==null||!EditorUtility.IsPersistent(source))return BuildCopy(source,settings,humanoid,true);

            var sample=UnityEngine.Object.Instantiate(source);
            sample.name=source.name;
            try{return BuildCopy(sample,settings,UnrealRigTemplate.FindHumanoid(sample),false);}
            finally{UnityEngine.Object.DestroyImmediate(sample);}
        }

        internal static GameObject ReplaceNativeMannyMesh(GameObject source,GameObject manny,SkinBindingSettings binding,
            AnimationLibrary retargetLibrary=null,int pose=0)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||AnimationMode.InAnimationMode())
                throw new InvalidOperationException("Останови Play и предпросмотр перед заменой меша.");
            if(source==null||manny==null)throw new InvalidOperationException("Выбери Manny и новый меш.");
            if(RigFittingTools.Pending(source)||RigFittingTools.Pending(manny))
                throw new InvalidOperationException("Сначала заверши текущую подгонку.");
            UnrealRigTemplate.NativeRig(manny);
            var settings=new Settings{rebindSkinnedCopy=true,hideOriginal=false,binding=binding,detectArmPose=pose==0,armAngle=pose==2?35:0};
            var humanoid=retargetLibrary!=null?UnrealRigTemplate.FindHumanoid(source):null;
            return BuildCopy(source,settings,humanoid,false,manny,retargetLibrary);
        }

        static GameObject BuildCopy(GameObject source,Settings settings,Animator fitSource,bool canHideOriginal,GameObject native=null,AnimationLibrary retargetLibrary=null)
        {
            bool fitted=fitSource!=null;
            bool nativeRig=native!=null;
            bool adaptNative=nativeRig&&retargetLibrary!=null;
            var scale = source.transform.lossyScale;
            if (scale.x <= 0 || scale.y <= 0 || scale.z <= 0)
                throw new InvalidOperationException("Сначала примени положительный ненулевой масштаб модели. Отрицательный масштаб для автопривязки не поддерживается.");
            if (!settings.rebindSkinnedCopy && source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.bones.Length > 0))
                throw new InvalidOperationException("У модели уже есть привязка к костям. Не пересоздавай её: перетащи модель в сцену и используй существующий Animator/Avatar. Для Generic назначь CharacterAnimationRig.");
            var inputs=source.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh!=null&&f.GetComponent<MeshRenderer>()!=null).Select(f=>new Input{renderer=f.GetComponent<MeshRenderer>(),sharedMesh=f.sharedMesh}).ToList();
            if(settings.rebindSkinnedCopy)inputs.AddRange(source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.sharedMesh!=null&&(!nativeRig||s.enabled)).Select(s=>new Input{renderer=s,sharedMesh=s.sharedMesh}));
            var filters=inputs.ToArray();
            if (filters.Length == 0) throw new InvalidOperationException("Не найдены MeshFilter + MeshRenderer. Импортируй модель в Unity как меш (например FBX или через импортёр glTF), затем выбери её корень.");
            int totalVertices = filters.Sum(f => f.sharedMesh.vertexCount);
            if (totalVertices > 1000000) throw new InvalidOperationException("Для начальной автопривязки используй модель до 1 000 000 вершин.");
            var heading=nativeRig&&!adaptNative?native.transform.rotation:UnrealRigTemplate.Heading(fitSource??UnrealRigTemplate.FindHumanoid(settings.unityTemplate));
            var origin=nativeRig&&!adaptNative&&!EditorUtility.IsPersistent(native)?native.transform.position:source.transform.position;
            var scaleForRig=nativeRig&&!adaptNative?native.transform.lossyScale:Vector3.one;
            var worldToRig=Matrix4x4.TRS(origin,heading,scaleForRig).inverse;
            // Bake the imported root rotation/scale (FBX often uses Z-up and a 100x root).
            var bounds = new Bounds(); bool hasBounds = false;
            var geometry = new List<Vector3[]>();
            foreach (var filter in filters)
            {
                var matrix = worldToRig * filter.transform.localToWorldMatrix;
                Vector3[] vertices;
                try
                {
                    Mesh baked=null;
                    try
                    {
                        if(filter.renderer is SkinnedMeshRenderer skin)
                        {
                            baked=new Mesh();skin.BakeMesh(baked);
                            if(fitted||nativeRig){filter.bakedNormals=baked.normals;filter.bakedTangents=baked.tangents;}
                        }
                        var positions=(baked!=null?baked:filter.sharedMesh).vertices;
                        vertices=positions.Select(v=>matrix.MultiplyPoint3x4(v)).ToArray();
                    }
                    finally{if(baked!=null)UnityEngine.Object.DestroyImmediate(baked);}
                }
                catch { throw new InvalidOperationException("Нет доступа к вершинам модели. В Import Settings включи Read/Write и повтори."); }
                geometry.Add(vertices);
                foreach (var vertex in vertices)
                {
                    if (!hasBounds) { bounds = new Bounds(vertex, Vector3.zero); hasBounds = true; }
                    else bounds.Encapsulate(vertex);
                }
            }
            float height = bounds.size.y;
            if (height < .0001f) throw new InvalidOperationException("Модель имеет нулевую высоту. Она должна стоять вдоль оси Y.");
            if (!fitted && settings.unityTemplate==null && (bounds.size.x < height * .35f || bounds.size.z > height * .65f))
                throw new InvalidOperationException("Габариты не похожи на стоящего человека в T/A-позе. Проверь ориентацию и выбери только модель без окружения.");
            MotionBuilder.EnsureFolder();
            string folder = AssetDatabase.GenerateUniqueAssetPath(MotionBuilder.Output + "/RiggedCharacter");
            AssetDatabase.CreateFolder(MotionBuilder.Output, System.IO.Path.GetFileName(folder));
            GameObject root = null;
            string generatedControllerFolder=null;
            var temporaryObjects = new List<UnityEngine.Object>();
            bool committed = false;
            try
            {
                root=nativeRig?UnityEngine.Object.Instantiate(native):new GameObject();
                root.name=source.name+(nativeRig?" • Скелет Manny":settings.unreal5?" • Manny / Quinn":" • AutoRig");
                if(nativeRig)
                    foreach(var original in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        original.enabled=false;original.sharedMesh=null;
                        original.bones=Array.Empty<Transform>();original.rootBone=null;
                    }
                root.transform.position = origin;
                root.transform.rotation = heading;
                root.transform.localScale = scaleForRig;
                var joints = new List<Joint>();
                var human = new List<HumanBone>();
                float cx=bounds.center.x;
                Transform hips, head;
                bool standardUnity=!nativeRig&&!settings.unreal5&&settings.unityTemplate==null;
                bool fitMesh=(settings.unreal5&&settings.fitUnrealToMesh||adaptNative)&&!fitted;
                float angle=settings.detectArmPose&&(standardUnity||fitMesh)?DetectArmAngle(bounds,geometry,settings):settings.armAngle;
                if (standardUnity)
                {
                    var standardBones=new Dictionary<string,Transform>();
                    foreach(var joint in EstimateMeshJoints(bounds,settings,angle))
                    {
                        var bone=new GameObject(joint.name).transform;
                        bone.SetParent(joint.parent==null?root.transform:standardBones[joint.parent],false);
                        bone.position=root.transform.TransformPoint(joint.position);
                        standardBones.Add(joint.name,bone);
                        human.Add(new HumanBone{boneName=joint.name,humanName=joint.name,limit=new HumanLimit{useDefaultValues=true}});
                    }
                    var weighted=standardBones.Values.ToArray();var roles=human.ToArray();
                    foreach(var bone in weighted)
                    {
                        Vector3 end;
                        if(bone.name.EndsWith("Hand",StringComparison.Ordinal))end=root.transform.InverseTransformPoint(bone.position+(bone.position-bone.parent.position)*.3f);
                        else if(bone.name=="Head"||bone.name.EndsWith("Toes",StringComparison.Ordinal))end=root.transform.InverseTransformPoint(bone.position)+Vector3.up*height*.04f;
                        else end=SkinBindingTools.BoneEnd(bone,root.transform,weighted,roles,height);
                        joints.Add(new Joint{bone=bone,end=end});
                    }
                    hips=standardBones["Hips"];head=standardBones["Head"];
                }
                else
                {
                    var template = nativeRig?UnrealRigTemplate.NativeRig(root):settings.unreal5
                        ?UnrealRigTemplate.Copy(root,settings.reference,bounds,settings.fitUnrealToHumanoid||fitMesh):HumanoidTemplate.Copy(root,settings.unityTemplate);
                    if(adaptNative)
                    {
                        // Carry Manny's authored facing correction into the skeleton root. The character root remains +Z forward.
                        var baseJoint=template.allBones[0];var correction=native.transform.localRotation;
                        baseJoint.SetLocalPositionAndRotation(correction*baseJoint.localPosition,correction*baseJoint.localRotation);
                    }
                    if(fitted)UnrealRigTemplate.FitToHumanoid(template,fitSource,!adaptNative);
                    else if(fitMesh)UnrealRigTemplate.FitToJoints(template,EstimateMeshJoints(bounds,settings,angle)
                        .ToDictionary(j=>j.name,j=>root.transform.TransformPoint(j.position)),!adaptNative);
                    human = template.human.ToList();
                    foreach (var bone in template.allBones)
                    {
                        var twist = root.GetComponent<SkeletonRigDefinition>()?.twists.FirstOrDefault(t=>t.bone==bone);
                        var end=SkinBindingTools.BoneEnd(bone,root.transform,template.weightedBones,template.human,height);
                        joints.Add(new Joint { bone = bone, end = end, weighted = template.weightedBones.Contains(bone) });
                    }
                    hips = template.weightedBones.First(b => b.name == human.First(h => h.humanName == "Hips").boneName);
                    head = template.weightedBones.First(b => b.name == human.First(h => h.humanName == "Head").boneName);
                }
                Avatar avatar=null;
                if(!nativeRig||adaptNative)
                {
                    var skeleton=root.GetComponentsInChildren<Transform>().Select(t=>new SkeletonBone{name=t.name,position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
                    var exactPose=RigFittingTools.Capture(root);
                    var description=fitted?fitSource.avatar.humanDescription:new HumanDescription
                    {upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f};
                    description.human=human.ToArray();description.skeleton=skeleton;
                    avatar=AvatarBuilder.BuildHumanAvatar(root,description);
                    RigFittingTools.Restore(exactPose);temporaryObjects.Add(avatar);
                    if(!avatar.isValid||!avatar.isHuman)throw new InvalidOperationException("Unity не смог создать Avatar. Проверь пропорции, масштаб и позу модели.");
                    avatar.name="AutoRig Avatar";AssetDatabase.CreateAsset(avatar,folder+"/Avatar.asset");
                }
                var bones = joints.Select(j => j.bone).ToArray();
                var starts = bones.Select(b => root.transform.InverseTransformPoint(b.position)).ToArray();
                var bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
                for (int m = 0; m < filters.Length; m++)
                {
                    var filter = filters[m];
                    var mesh = UnityEngine.Object.Instantiate(filter.sharedMesh);
                    temporaryObjects.Add(mesh);
                    mesh.name = filter.sharedMesh.name + "_Skinned";
                    if(filter.renderer is SkinnedMeshRenderer)mesh.ClearBlendShapes();
                    var matrix = worldToRig * filter.transform.localToWorldMatrix;
                    mesh.vertices = geometry[m];
                    if(filter.bakedNormals?.Length==mesh.vertexCount)
                    {
                        var normalMatrix=matrix.inverse.transpose;
                        mesh.normals=filter.bakedNormals.Select(n=>normalMatrix.MultiplyVector(n).normalized).ToArray();
                    }
                    else mesh.RecalculateNormals();
                    if(filter.bakedTangents?.Length==mesh.vertexCount)
                    {
                        var sign=Mathf.Sign(matrix.determinant);
                        mesh.tangents=filter.bakedTangents.Select(t=>
                        {
                            var direction=matrix.MultiplyVector(new Vector3(t.x,t.y,t.z)).normalized;
                            return new Vector4(direction.x,direction.y,direction.z,t.w*sign);
                        }).ToArray();
                    }
                    else mesh.RecalculateTangents();
                    var options=settings.binding??new SkinBindingSettings();BoneWeight[] weights=null;
                    if(options.preserveExisting&&filter.renderer is SkinnedMeshRenderer oldSkin)
                    {
                        try{weights=SkinBindingTools.Transfer(oldSkin,bones,human.ToArray());}
                        catch(InvalidOperationException) when(adaptNative){/* Unmatched Generic bones require new weights. */}
                    }
                    if(weights==null)
                        weights=SkinBindingTools.Calculate(geometry[m],mesh.triangles,bones,starts,joints.Select(j=>j.end).ToArray(),joints.Select(j=>j.weighted).ToArray(),cx,height,options,(progress,message)=>
                        {
                            if(EditorUtility.DisplayCancelableProgressBar("Привязка по поверхности",filter.name+" · "+message,(m+progress)/filters.Length))throw new OperationCanceledException("Привязка отменена. Исходная модель сохранена.");
                        });
                    mesh.boneWeights = weights; mesh.bindposes = bindposes; mesh.RecalculateBounds();
                    AssetDatabase.CreateAsset(mesh, folder + "/Mesh_" + m + ".asset");
                    string visualName=nativeRig?GameObjectUtility.GetUniqueNameForSibling(root.transform,"Меш Manny "+(m+1)):filter.name;
                    var visual = new GameObject(visualName); visual.transform.SetParent(root.transform, false);
                    var renderer = visual.AddComponent<SkinnedMeshRenderer>();
                    renderer.sharedMesh = mesh; renderer.sharedMaterials = filter.renderer.sharedMaterials;
                    renderer.bones = bones; renderer.rootBone = hips; renderer.quality = SkinQuality.Bone4;
                    renderer.localBounds = new Bounds(bounds.center, bounds.size * 2); renderer.updateWhenOffscreen = true;
                }
                if(!nativeRig)
                {
                    root.AddComponent<Animator>().avatar=avatar;
                    var rig=root.AddComponent<CharacterAnimationRig>();rig.head=head;
                    Transform Bone(string role)=>bones.First(b=>b.name==human.First(h=>h.humanName==role).boneName);
                    rig.leftArm=Bone("LeftUpperArm");rig.rightArm=Bone("RightUpperArm");
                    rig.leftLeg=Bone("LeftUpperLeg");rig.rightLeg=Bone("RightUpperLeg");
                }
                if(adaptNative)
                {
                    var fittedPose=RigFittingTools.Capture(root);
                    root.GetComponent<Animator>().avatar=avatar;
                    var controller=MotionBuilder.Export(root,retargetLibrary,true);
                    RigFittingTools.Restore(fittedPose);
                    generatedControllerFolder=System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(controller)).Replace('\\','/');
                    string moveError=AssetDatabase.MoveAsset(generatedControllerFolder,folder+"/Controller");
                    if(!string.IsNullOrEmpty(moveError))throw new InvalidOperationException(moveError);
                    generatedControllerFolder=null;
                }
                if(PrefabUtility.SaveAsPrefabAssetAndConnect(root,folder+"/Character.prefab",InteractionMode.AutomatedAction)==null)
                    throw new InvalidOperationException("Unity не смог сохранить prefab персонажа.");
                AssetDatabase.SaveAssets();
                Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Создать персонажа со скелетом");
                Undo.RegisterCreatedObjectUndo(root, "Создать персонажа со скелетом");
                if (settings.hideOriginal && canHideOriginal && !EditorUtility.IsPersistent(source))
                {
                    Undo.RecordObject(source, "Скрыть исходную модель"); source.SetActive(false);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(source);
                }
                Undo.CollapseUndoOperations(group); committed = true;
                Selection.activeGameObject = root;
                return root;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!committed)
                {
                    if (root != null) UnityEngine.Object.DestroyImmediate(root);
                    AssetDatabase.DeleteAsset(folder);
                    if(generatedControllerFolder!=null)AssetDatabase.DeleteAsset(generatedControllerFolder);
                }
                foreach (var item in temporaryObjects)
                    if (item != null && !EditorUtility.IsPersistent(item)) UnityEngine.Object.DestroyImmediate(item);
            }
        }
    }
}


namespace EasyCharacterAnimation
{
    [Serializable] public sealed class SkinBindingSettings
    {
        public bool preserveExisting=true;
        public int smoothingPasses=4,maxInfluences=4;
        public float smoothing=.45f,minimumWeight=.001f;
    }
    public static class SkinBindingTools
    {
        public static Vector3 BoneEnd(Transform bone,Transform root,Transform[] bones,HumanBone[] human,float height)
        {
            var twist=root.GetComponent<SkeletonRigDefinition>()?.twists.FirstOrDefault(t=>t.bone==bone);if(twist?.end!=null)return root.InverseTransformPoint(twist.end.position);
            string role=human.FirstOrDefault(h=>h.boneName==bone.name).humanName?.Replace(" ","");string next=null;
            switch(role){case "Hips":next="Spine";break;case "Spine":next=human.Any(h=>h.humanName.Replace(" ","")=="Chest")?"Chest":"Neck";break;case "Chest":next=human.Any(h=>h.humanName.Replace(" ","")=="UpperChest")?"UpperChest":"Neck";break;case "UpperChest":next="Neck";break;case "Neck":next="Head";break;}
            if(next==null&&role!=null)foreach(string side in new[]{"Left","Right"})
            {
                string suffix=role.StartsWith(side,StringComparison.Ordinal)?role.Substring(side.Length):"";
                if(suffix=="Shoulder")next=side+"UpperArm";else if(suffix=="UpperArm")next=side+"LowerArm";else if(suffix=="LowerArm")next=side+"Hand";else if(suffix=="Hand")next=side+"MiddleProximal";else if(suffix=="UpperLeg")next=side+"LowerLeg";else if(suffix=="LowerLeg")next=side+"Foot";else if(suffix=="Foot")next=side+"Toes";else if(suffix.EndsWith("Proximal"))next=role.Replace("Proximal","Intermediate");else if(suffix.EndsWith("Intermediate"))next=role.Replace("Intermediate","Distal");
            }
            var match=next==null?default(HumanBone):human.FirstOrDefault(h=>h.humanName.Replace(" ","")==next);var end=match.boneName==null?null:bones.FirstOrDefault(b=>b.name==match.boneName);
            if(end==null&&role==null)end=bones.Where(b=>b!=bone&&b.parent==bone&&!b.name.Contains("twist",StringComparison.OrdinalIgnoreCase)).OrderBy(b=>Vector3.SqrMagnitude(b.position-bone.position)).FirstOrDefault();
            if(end!=null)return root.InverseTransformPoint(end.position);
            var start=root.InverseTransformPoint(bone.position);var direction=bone.parent!=null?root.InverseTransformVector(bone.position-bone.parent.position):Vector3.up;
            if(direction.sqrMagnitude<.000001f)direction=Vector3.up;return start+direction.normalized*Mathf.Max(height*.025f,direction.magnitude*.4f);
        }
        static int Index(BoneWeight w,int slot)=>slot==0?w.boneIndex0:slot==1?w.boneIndex1:slot==2?w.boneIndex2:w.boneIndex3;
        static float Value(BoneWeight w,int slot)=>slot==0?w.weight0:slot==1?w.weight1:slot==2?w.weight2:w.weight3;
        static BoneWeight Pack(float[] values,int maximum,float minimum)
        {
            int a=0,b=0,c=0,d=0;float x=0,y=0,z=0,t=0;
            for(int i=0;i<values.Length;i++){float v=values[i];if(v>x){d=c;t=z;c=b;z=y;b=a;y=x;a=i;x=v;}else if(v>y){d=c;t=z;c=b;z=y;b=i;y=v;}else if(v>z){d=c;t=z;c=i;z=v;}else if(v>t){d=i;t=v;}}
            maximum=Mathf.Clamp(maximum,1,4);if(maximum<4||t<minimum)t=0;if(maximum<3||z<minimum)z=0;if(maximum<2||y<minimum)y=0;float sum=x+y+z+t;if(sum<.0000001f)return new BoneWeight{boneIndex0=a,weight0=1};
            return new BoneWeight{boneIndex0=a,boneIndex1=b,boneIndex2=c,boneIndex3=d,weight0=x/sum,weight1=y/sum,weight2=z/sum,weight3=t/sum};
        }
        static float Distance(Vector3 p,Vector3 start,Vector3 end){var v=end-start;return (p-start-v*Mathf.Clamp01(Vector3.Dot(p-start,v)/Mathf.Max(.0000001f,v.sqrMagnitude))).sqrMagnitude;}
        static bool Related(Transform a,Transform b)
        {
            if(a==b)return true;var p=a;for(int i=0;i<3&&p!=null;i++,p=p.parent){var q=b;for(int j=0;j<3-i&&q!=null;j++,q=q.parent)if(p==q)return true;}return false;
        }
        public static BoneWeight[] Calculate(Vector3[] vertices,int[] triangles,Transform[] bones,Vector3[] starts,Vector3[] ends,bool[] enabled,float center,float height,SkinBindingSettings settings,Action<float,string> progress=null)
        {
            int count=bones.Length;if(count==0||!enabled.Any(b=>b))throw new InvalidOperationException("Нет костей для распределения весов.");
            var related=new bool[count,count];for(int a=0;a<count;a++)for(int b=0;b<count;b++)related[a,b]=Related(bones[a],bones[b]);
            var distances=new float[count];var values=new float[count];var result=new BoneWeight[vertices.Length];float scale=Mathf.Max(.000001f,height*height);
            for(int i=0;i<vertices.Length;i++)
            {
                if((i&4095)==0)progress?.Invoke(i/(float)Mathf.Max(1,vertices.Length)*.6f,"Распределение по цепочкам костей");var v=vertices[i];int nearest=-1;float best=float.MaxValue;
                for(int b=0;b<count;b++){values[b]=0;float x=starts[b].x-center;bool opposite=(v.x-center)*x<0&&Mathf.Abs(v.x-center)>height*.015f&&Mathf.Abs(x)>height*.015f;distances[b]=!enabled[b]||opposite?float.MaxValue:Distance(v,starts[b],ends[b]);if(distances[b]<best){best=distances[b];nearest=b;}}
                if(nearest<0)for(int b=0;b<count;b++)if(enabled[b]){nearest=b;distances[b]=Distance(v,starts[b],ends[b]);break;}
                for(int b=0;b<count;b++)if(distances[b]<float.MaxValue&&related[nearest,b])values[b]=1/Mathf.Pow(distances[b]/scale+.0004f,2);
                result[i]=Pack(values,settings.maxInfluences,0);
            }
            return settings.smoothingPasses>0&&settings.smoothing>0?Smooth(vertices,triangles,result,count,settings,(v,s)=>progress?.Invoke(.6f+v*.4f,s)):result;
        }
        public static BoneWeight[] Smooth(Vector3[] vertices,int[] triangles,BoneWeight[] weights,int boneCount,SkinBindingSettings settings,Action<float,string> progress=null)
        {
            if(vertices.Length!=weights.Length||boneCount<1)throw new InvalidOperationException("Размер массива весов не соответствует мешу.");if(settings.smoothingPasses<=0||settings.smoothing<=0)return (BoneWeight[])weights.Clone();
            var bounds=new Bounds(vertices.Length>0?vertices[0]:Vector3.zero,Vector3.zero);foreach(var v in vertices)bounds.Encapsulate(v);float weld=Mathf.Max(.0000001f,bounds.size.magnitude*.000001f);
            var nodes=new Dictionary<Vector3Int,int>();var map=new int[vertices.Length];
            for(int i=0;i<vertices.Length;i++){if((i&8191)==0)progress?.Invoke(i/(float)Mathf.Max(1,vertices.Length)*.1f,"Объединение швов поверхности");var key=new Vector3Int(Mathf.RoundToInt(vertices[i].x/weld),Mathf.RoundToInt(vertices[i].y/weld),Mathf.RoundToInt(vertices[i].z/weld));if(!nodes.TryGetValue(key,out int n)){n=nodes.Count;nodes.Add(key,n);}map[i]=n;}
            int count=nodes.Count;var degree=new int[count];var memberCount=new int[count];foreach(int n in map)memberCount[n]++;
            for(int i=0;i<triangles.Length;i+=3){int a=map[triangles[i]],b=map[triangles[i+1]],c=map[triangles[i+2]];if(a==b||b==c||a==c)continue;degree[a]+=2;degree[b]+=2;degree[c]+=2;}
            var offsets=new int[count+1];var memberOffsets=new int[count+1];for(int i=0;i<count;i++){offsets[i+1]=offsets[i]+degree[i];memberOffsets[i+1]=memberOffsets[i]+memberCount[i];}
            var adjacency=new int[offsets[count]];var cursor=(int[])offsets.Clone();var members=new int[vertices.Length];var memberCursor=(int[])memberOffsets.Clone();for(int i=0;i<map.Length;i++)members[memberCursor[map[i]]++]=i;
            for(int i=0;i<triangles.Length;i+=3){int a=map[triangles[i]],b=map[triangles[i+1]],c=map[triangles[i+2]];if(a==b||b==c||a==c)continue;adjacency[cursor[a]++]=b;adjacency[cursor[a]++]=c;adjacency[cursor[b]++]=a;adjacency[cursor[b]++]=c;adjacency[cursor[c]++]=a;adjacency[cursor[c]++]=b;}
            var current=new BoneWeight[count];var next=new BoneWeight[count];var values=new float[boneCount];
            void Add(BoneWeight weight,float amount){for(int k=0;k<4;k++){int b=Index(weight,k);float v=Value(weight,k);if(b>=0&&b<boneCount&&!float.IsNaN(v)&&!float.IsInfinity(v)&&v>0)values[b]+=v*amount;}}
            for(int i=0;i<count;i++){Array.Clear(values,0,values.Length);for(int k=memberOffsets[i];k<memberOffsets[i+1];k++)Add(weights[members[k]],1f/memberCount[i]);current[i]=Pack(values,settings.maxInfluences,settings.minimumWeight);}
            int passes=Mathf.Clamp(settings.smoothingPasses,0,24);float blend=Mathf.Clamp01(settings.smoothing);
            for(int pass=0;pass<passes;pass++)
            {
                for(int i=0;i<count;i++)
                {
                    if((i&8191)==0)progress?.Invoke(.15f+.85f*(pass+i/(float)Mathf.Max(1,count))/passes,"Сглаживание по поверхности: "+(pass+1)+" / "+passes);
                    Array.Clear(values,0,values.Length);Add(current[i],degree[i]>0?1-blend:1);if(degree[i]>0)for(int k=offsets[i];k<offsets[i+1];k++)Add(current[adjacency[k]],blend/degree[i]);next[i]=Pack(values,settings.maxInfluences,settings.minimumWeight);
                }
                var swap=current;current=next;next=swap;
            }
            var result=new BoneWeight[weights.Length];for(int i=0;i<result.Length;i++)result[i]=current[map[i]];return result;
        }
        static string NameKey(string name){int index=name.LastIndexOf(':');if(index>=0)name=name.Substring(index+1);return new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());}
        public static BoneWeight[] Transfer(SkinnedMeshRenderer source,Transform[] destination,HumanBone[] human)
        {
            var oldBones=source.bones;var oldWeights=source.sharedMesh.boneWeights;if(oldBones.Length==0||oldWeights.Length!=source.sharedMesh.vertexCount)return null;
            var names=destination.Select((b,i)=>(name:NameKey(b.name),index:i)).GroupBy(v=>v.name).ToDictionary(g=>g.Key,g=>g.First().index);var mapping=Enumerable.Repeat(-1,oldBones.Length).ToArray();
            for(int i=0;i<oldBones.Length;i++)if(oldBones[i]!=null&&names.TryGetValue(NameKey(oldBones[i].name),out int index))mapping[i]=index;
            var animator=source.GetComponentInParent<Animator>();
            if(animator!=null&&animator.isHuman)for(int role=0;role<(int)HumanBodyBones.LastBone;role++)
            {
                var bone=animator.GetBoneTransform((HumanBodyBones)role);int old=Array.IndexOf(oldBones,bone);if(bone==null||old<0)continue;
                var match=human.FirstOrDefault(h=>NameKey(h.humanName)==NameKey(((HumanBodyBones)role).ToString()));if(match.boneName!=null){int target=Array.FindIndex(destination,b=>b.name==match.boneName);if(target>=0)mapping[old]=target;}
            }
            for(int i=0;i<mapping.Length;i++)if(mapping[i]<0&&oldBones[i]!=null)for(var p=oldBones[i].parent;p!=null;p=p.parent){if(names.TryGetValue(NameKey(p.name),out int match)){mapping[i]=match;break;}int parent=Array.IndexOf(oldBones,p);if(parent>=0&&mapping[parent]>=0){mapping[i]=mapping[parent];break;}}
            var result=new BoneWeight[oldWeights.Length];var values=new float[destination.Length];
            for(int i=0;i<result.Length;i++){Array.Clear(values,0,values.Length);var w=oldWeights[i];for(int k=0;k<4;k++){float v=Value(w,k);if(float.IsNaN(v)||float.IsInfinity(v)||v<0)throw new InvalidOperationException("В исходных весах есть неверные значения. Выбери расчёт новых весов.");if(v<=0)continue;int b=Index(w,k);if(b<0||b>=mapping.Length||mapping[b]<0)throw new InvalidOperationException("Не удалось перенести веса кости. Назначь соответствие или выбери расчёт новых весов.");values[mapping[b]]+=v;}result[i]=Pack(values,4,0);}return result;
        }
        public static string Report(Mesh mesh,int boneCount)
        {
            var weights=mesh.boneWeights;int invalid=0,empty=0,normalization=0,max=0;
            foreach(var w in weights){float sum=0;int used=0;for(int k=0;k<4;k++){float v=Value(w,k);if(float.IsNaN(v)||float.IsInfinity(v)||v<0){invalid++;continue;}if(v>0){used++;if(Index(w,k)<0||Index(w,k)>=boneCount)invalid++;}sum+=v;}if(sum<.000001f)empty++;else if(Mathf.Abs(sum-1)>.0001f)normalization++;max=Mathf.Max(max,used);}
            if(weights.Length!=mesh.vertexCount)empty+=mesh.vertexCount-weights.Length;
            return "Вершин: "+mesh.vertexCount.ToString("N0")+" · влияний до "+max+"\nБез весов: "+empty+" · неверных значений: "+invalid+" · не нормализовано: "+normalization;
        }
        public static void SettingsUI(UnityEngine.UIElements.VisualElement parent,SkinBindingSettings settings)
        {
            var mode=new UnityEngine.UIElements.DropdownField("Привязка",new List<string>{"Сохранить существующие веса","Рассчитать новые веса"},settings.preserveExisting?0:1);parent.Add(mode);mode.RegisterValueChangedCallback(e=>settings.preserveExisting=mode.index==0);
            var passes=new UnityEngine.UIElements.IntegerField("Проходы сглаживания"){value=settings.smoothingPasses};parent.Add(passes);passes.RegisterValueChangedCallback(e=>settings.smoothingPasses=Mathf.Clamp(e.newValue,0,24));
            var blend=new UnityEngine.UIElements.Slider("Плавность переходов",0,1){value=settings.smoothing,showInputField=true};parent.Add(blend);blend.RegisterValueChangedCallback(e=>settings.smoothing=e.newValue);
            var influences=new UnityEngine.UIElements.DropdownField("Влияний на вершину",new List<string>{"1 · жёсткая деталь","2","4 · плавное тело"},settings.maxInfluences==1?0:settings.maxInfluences==2?1:2);parent.Add(influences);influences.RegisterValueChangedCallback(e=>settings.maxInfluences=new[]{1,2,4}[influences.index]);
            parent.Add(new UnityEngine.UIElements.HelpBox("Существующие веса переносятся по ролям Humanoid и именам костей, без сглаживания. Для нового распределения учитываются цепочки суставов и соседство вершин; UV-швы объединяются. Выход — до четырёх влияний на вершину.",UnityEngine.UIElements.HelpBoxMessageType.Info));
        }
    }
}

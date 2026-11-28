using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace EasyCharacterAnimation
{
    public static class AdvancedSkeletonTools
    {
        public static GameObject Create(GameObject model,int spineCount,bool fingers,int twistCount,RigNaming naming)
        {
            ManualRigTools.RequireScene(model);spineCount=Mathf.Clamp(spineCount,1,8);twistCount=Mathf.Clamp(twistCount,0,3);
            var bounds=ManualRigTools.ModelBounds(model);
            var root=new GameObject(model.name+" • Advanced Humanoid");
            Undo.RegisterCreatedObjectUndo(root,"Создать расширенный Humanoid");
            var map=root.AddComponent<HumanoidBoneMap>();var definition=root.AddComponent<SkeletonRigDefinition>();
            Transform Add(Transform parent,string name,Vector3 world,int role=-1)
            {
                var t=new GameObject(name).transform;t.SetParent(parent,false);t.position=world;
                if(role>=0)map.Set((HumanBodyBones)role,t);return t;
            }
            Transform Human(Transform p,HumanBodyBones role,Vector3 position)=>Add(p,Name(role,naming),position,(int)role);
            var hips=Human(root.transform,HumanBodyBones.Hips,new Vector3(0,.94f,0));
            Transform top=hips;
            for(int i=0;i<spineCount;i++)
            {
                HumanBodyBones? role=i==0?HumanBodyBones.Spine:i==spineCount-1?(spineCount==2?HumanBodyBones.Chest:HumanBodyBones.UpperChest):i==(spineCount-1)/2?HumanBodyBones.Chest:(HumanBodyBones?)null;
                var pos=new Vector3(0,Mathf.Lerp(1.08f,1.39f,spineCount==1?1:(float)i/(spineCount-1)),0);
                top=role.HasValue?Human(top,role.Value,pos):Add(top,naming==RigNaming.MannyQuinn?"spine_"+(i+1).ToString("00"):"SpineExtra_"+(i+1),pos);
                if(naming==RigNaming.MannyQuinn)top.name="spine_"+(i+1).ToString("00");
                if(!role.HasValue)definition.extraWeightedBones.Add(top);
            }
            var neck=Human(top,HumanBodyBones.Neck,new Vector3(0,1.57f,0));Human(neck,HumanBodyBones.Head,new Vector3(0,1.70f,0));
            foreach(string side in new[]{"Left","Right"})
            {
                float sign=side=="Left"?-1:1;
                HumanBodyBones Role(string suffix)=>(HumanBodyBones)Enum.Parse(typeof(HumanBodyBones),side+suffix);
                var thigh=Human(hips,Role("UpperLeg"),new Vector3(sign*.14f,.9f,0));
                var calf=Human(thigh,Role("LowerLeg"),new Vector3(sign*.14f,.48f,.015f));
                var foot=Human(calf,Role("Foot"),new Vector3(sign*.14f,.06f,.02f));Human(foot,Role("Toes"),new Vector3(sign*.14f,.04f,.15f));
                var shoulder=Human(top,Role("Shoulder"),new Vector3(sign*.08f,1.47f,0));
                var arm=Human(shoulder,Role("UpperArm"),new Vector3(sign*.18f,1.47f,0));
                var forearm=Human(arm,Role("LowerArm"),new Vector3(sign*.46f,1.47f,-.008f));
                var hand=Human(forearm,Role("Hand"),new Vector3(sign*.71f,1.47f,0));
                definition.bends.Add(new RigBend{role=Role("UpperArm"),direction=Vector3.back});
                definition.bends.Add(new RigBend{role=Role("UpperLeg"),direction=Vector3.forward});
                if(fingers)
                {
                    string[] digits={"Thumb","Index","Middle","Ring","Little"};
                    for(int f=0;f<5;f++)
                    {
                        Transform parent=hand;float length=f==0?.035f:f==4?.026f:.035f;
                        for(int j=0;j<3;j++)
                        {
                            string segment=new[]{"Proximal","Intermediate","Distal"}[j];
                            var p=f==0?new Vector3(sign*(.735f+j*length*.75f),1.46f-j*.006f,.045f+j*.014f):new Vector3(sign*(.775f+j*length),1.47f,(2.5f-f)*.025f);
                            parent=Human(parent,Role(digits[f]+segment),p);
                        }
                    }
                }
                foreach(var segment in new[]{(arm,forearm),(forearm,hand),(thigh,calf),(calf,foot)})
                    for(int i=0;i<twistCount;i++)
                    {
                        float fraction=(i+1f)/(twistCount+1f);
                        var t=Add(segment.Item1,segment.Item1.name+"_twist_"+(i+1).ToString("00"),Vector3.Lerp(segment.Item1.position,segment.Item2.position,fraction));
                        definition.extraWeightedBones.Add(t);definition.twists.Add(new RigTwist{bone=t,driver=segment.Item1,end=segment.Item2,fraction=fraction,restDriver=segment.Item1.localRotation,axis=segment.Item1.InverseTransformDirection(segment.Item2.position-segment.Item1.position).normalized});
                    }
            }
            root.transform.position=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            root.transform.localScale=Vector3.one*(bounds.size.y/1.8f);
            ManualRigTools.Apply(root);Selection.activeGameObject=root;EditorSceneManager.MarkSceneDirty(root.scene);return root;
        }
        static readonly Dictionary<string,string> Manny=new Dictionary<string,string>{
            {"Hips","pelvis"},{"Spine","spine_01"},{"Chest","spine_03"},{"UpperChest","spine_05"},{"Neck","neck_01"},{"Head","head"},
            {"Shoulder","clavicle"},{"UpperArm","upperarm"},{"LowerArm","lowerarm"},{"Hand","hand"},{"UpperLeg","thigh"},{"LowerLeg","calf"},{"Foot","foot"},{"Toes","ball"}};
        public static string Name(HumanBodyBones role,RigNaming naming)
        {
            string s=role.ToString();if(naming==RigNaming.Unity||naming==RigNaming.Custom)return s;
            if(naming==RigNaming.Mixamo)
            {
                if(s=="Chest")s="Spine1";else if(s=="UpperChest")s="Spine2";
                foreach(string side in new[]{"Left","Right"})if(s.StartsWith(side))
                {
                    string p=s.Substring(side.Length);var basic=new Dictionary<string,string>{{"UpperArm","Arm"},{"LowerArm","ForeArm"},{"UpperLeg","UpLeg"},{"LowerLeg","Leg"},{"Toes","ToeBase"}};
                    if(basic.TryGetValue(p,out var mapped))s=side+mapped;
                    foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Little"})
                        foreach(var pair in new[]{("Proximal","1"),("Intermediate","2"),("Distal","3")})
                            if(p==finger+pair.Item1)s=side+"Hand"+(finger=="Little"?"Pinky":finger)+pair.Item2;
                }
                return "mixamorig:"+s;
            }
            if(Manny.TryGetValue(s,out var core))return core;
            string suffix=s.StartsWith("Left")?"_l":"_r";string part=s.Replace("Left","").Replace("Right","");
            if(Manny.TryGetValue(part,out var limb))return limb+suffix;
            foreach(string finger in new[]{"Thumb","Index","Middle","Ring","Little"})
                foreach(var pair in new[]{("Proximal","01"),("Intermediate","02"),("Distal","03")})
                    if(part==finger+pair.Item1)return (finger=="Little"?"pinky":finger.ToLowerInvariant())+"_"+pair.Item2+suffix;
            return s;
        }
        public static Transform Opposite(GameObject root,Transform selected)
        {
            if(root==null||selected==null)return null;var map=root.GetComponent<HumanoidBoneMap>();
            if(map!=null)
            {
                var link=map.bones.FirstOrDefault(b=>b.bone==selected);
                if(link!=null)
                {
                    string role=link.role.ToString();string other=role.StartsWith("Left")?"Right"+role.Substring(4):role.StartsWith("Right")?"Left"+role.Substring(5):"";
                    if(Enum.TryParse(other,out HumanBodyBones value))return map.Get(value);
                }
            }
            string n=selected.name;string counterpart=n.Contains("Left")?n.Replace("Left","Right"):n.Contains("Right")?n.Replace("Right","Left"):n.EndsWith("_l")?n.Substring(0,n.Length-2)+"_r":n.EndsWith("_r")?n.Substring(0,n.Length-2)+"_l":null;
            return counterpart==null?null:root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==counterpart);
        }
        public static void Mirror(GameObject root,Transform selected,bool preserveChildren)
        {
            var other=Opposite(root,selected);if(other==null)return;
            var saved=preserveChildren?other.Cast<Transform>().ToDictionary(t=>t,t=>(t.position,t.rotation)):null;
            var p=root.transform.InverseTransformPoint(selected.position);p.x=-p.x;
            Vector3 Reflect(Vector3 direction){var v=root.transform.InverseTransformDirection(direction);v.x=-v.x;return root.transform.TransformDirection(v);}
            other.SetPositionAndRotation(root.transform.TransformPoint(p),Quaternion.LookRotation(Reflect(selected.forward),Reflect(selected.up)));
            if(saved!=null)foreach(var item in saved)item.Key.SetPositionAndRotation(item.Value.Item1,item.Value.Item2);
        }
        public static void AimAxis(GameObject root,Transform bone,Vector3 axis,float roll)
        {
            ManualRigTools.RequireScene(root);if(bone==null||bone.childCount==0)throw new InvalidOperationException("Выбери кость с дочерним суставом.");
            var child=bone.Cast<Transform>().FirstOrDefault(t=>!t.name.Contains("twist"))??bone.GetChild(0);
            var saved=bone.Cast<Transform>().ToDictionary(t=>t,t=>(t.position,t.rotation));
            Undo.RecordObjects(saved.Keys.Append(bone).Cast<UnityEngine.Object>().ToArray(),"Настроить оси кости");
            var d=child.position-bone.position;if(d.sqrMagnitude<.000001f)return;
            bone.rotation=Quaternion.AngleAxis(roll,d.normalized)*Quaternion.FromToRotation(bone.TransformDirection(axis),d)*bone.rotation;
            foreach(var item in saved)item.Key.SetPositionAndRotation(item.Value.Item1,item.Value.Item2);
            var definition=root.GetComponent<SkeletonRigDefinition>();if(definition!=null){Undo.RecordObject(definition,"Обновить оси twist");foreach(var t in definition.twists.Where(t=>t.driver==bone)){t.restDriver=bone.localRotation;t.restBone=t.bone.localRotation;t.axis=bone.InverseTransformDirection(t.end.position-bone.position).normalized;}}
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
        public static void RefreshTwists(GameObject root,bool undo,ICollection<Transform> excluded=null)
        {
            var data=root!=null?root.GetComponent<SkeletonRigDefinition>():null;if(data==null)return;
            if(undo){Undo.RecordObject(data,"Обновить twist-кости");Undo.RecordObjects(data.twists.Where(t=>t.bone!=null).Select(t=>(UnityEngine.Object)t.bone).ToArray(),"Разместить twist-кости");}
            foreach(var t in data.twists)if(t.bone!=null&&t.driver!=null&&t.end!=null&&(excluded==null||!excluded.Contains(t.bone))){t.bone.position=Vector3.Lerp(t.driver.position,t.end.position,t.fraction);t.bone.localRotation=t.restBone;t.restDriver=t.driver.localRotation;t.axis=t.driver.InverseTransformDirection(t.end.position-t.driver.position).normalized;}
        }
        public static SkeletonRigProfile Capture(GameObject root,RigNaming naming)
        {
            ManualRigTools.RequireScene(root);CaptureTwistRest(root);var transforms=root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root.transform&&t.GetComponent<PoseHandle>()==null).ToArray();
            var map=root.GetComponent<HumanoidBoneMap>();if(map==null){ManualRigTools.FromAvatar(root);map=root.GetComponent<HumanoidBoneMap>();}
            var definition=root.GetComponent<SkeletonRigDefinition>();var profile=ScriptableObject.CreateInstance<SkeletonRigProfile>();profile.naming=naming;
            foreach(var t in transforms)
            {
                var role=map.bones.FirstOrDefault(b=>b.bone==t);
                profile.bones.Add(new RigProfileBone{name=t.name,parent=Array.IndexOf(transforms,t.parent),position=t.localPosition,rotation=t.localRotation,scale=t.localScale,role=role==null?-1:(int)role.role,weighted=definition!=null&&definition.extraWeightedBones.Contains(t)});
            }
            if(definition!=null)
            {
                foreach(var t in definition.twists)profile.twists.Add(new RigProfileTwist{bone=Array.IndexOf(transforms,t.bone),driver=Array.IndexOf(transforms,t.driver),end=Array.IndexOf(transforms,t.end),axis=t.axis,fraction=t.fraction,restDriver=t.restDriver,restBone=t.restBone});
                foreach(var b in definition.bends)profile.bends.Add(new RigBend{role=b.role,direction=b.direction});
            }
            return profile;
        }
        public static GameObject Instantiate(SkeletonRigProfile profile,GameObject model)
        {
            if(profile==null||profile.bones.Count==0)throw new InvalidOperationException("Выбери непустой профиль.");ManualRigTools.RequireScene(model);
            var root=new GameObject(model.name+" • "+profile.name);Undo.RegisterCreatedObjectUndo(root,"Загрузить профиль скелета");
            var map=root.AddComponent<HumanoidBoneMap>();var data=root.AddComponent<SkeletonRigDefinition>();var all=new List<Transform>();
            for(int i=0;i<profile.bones.Count;i++)
            {
                var b=profile.bones[i];if(b.parent>=i||b.parent< -1)throw new InvalidOperationException("Неверная иерархия профиля.");
                var t=new GameObject(b.name).transform;t.SetParent(b.parent<0?root.transform:all[b.parent],false);t.localPosition=b.position;t.localRotation=b.rotation;t.localScale=b.scale;all.Add(t);
                if(b.role>=0)map.Set((HumanBodyBones)b.role,t);if(b.weighted)data.extraWeightedBones.Add(t);
            }
            foreach(var t in profile.twists)if(t.bone>=0&&t.driver>=0&&t.end>=0&&Mathf.Max(t.bone,Mathf.Max(t.driver,t.end))<all.Count)data.twists.Add(new RigTwist{bone=all[t.bone],driver=all[t.driver],end=all[t.end],axis=t.axis,fraction=t.fraction,restDriver=t.restDriver,restBone=t.restBone});
            foreach(var b in profile.bends)data.bends.Add(new RigBend{role=b.role,direction=b.direction});
            var bounds=ManualRigTools.ModelBounds(model);float height=all.Max(t=>t.position.y)-Mathf.Min(0,all.Min(t=>t.position.y));
            root.transform.position=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);root.transform.localScale=Vector3.one*(bounds.size.y/Mathf.Max(.01f,height+.1f));
            ManualRigTools.Apply(root);return root;
        }
        public static void CopyDefinition(GameObject source,GameObject destination,Transform[] all)
        {
            var original=source.GetComponent<SkeletonRigDefinition>();if(original==null)return;var data=destination.AddComponent<SkeletonRigDefinition>();
            Transform Find(Transform t)=>t==null?null:all.FirstOrDefault(b=>b.name==t.name);
            foreach(var t in original.extraWeightedBones){var b=Find(t);if(b!=null)data.extraWeightedBones.Add(b);}
            foreach(var t in original.twists)data.twists.Add(new RigTwist{bone=Find(t.bone),driver=Find(t.driver),end=Find(t.end),fraction=t.fraction,restDriver=t.restDriver,axis=t.axis,restBone=t.restBone});
            foreach(var b in original.bends)data.bends.Add(new RigBend{role=b.role,direction=b.direction});
        }
        public static void CaptureTwistRest(GameObject root)
        {
            var data=root!=null?root.GetComponent<SkeletonRigDefinition>():null;if(data==null)return;
            Undo.RecordObject(data,"Сохранить опорную позу twist");
            foreach(var t in data.twists)if(t.bone!=null&&t.driver!=null&&t.end!=null){t.restBone=t.bone.localRotation;t.restDriver=t.driver.localRotation;t.axis=t.driver.InverseTransformDirection(t.end.position-t.driver.position).normalized;}
        }
    }
}

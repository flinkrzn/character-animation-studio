using System;
using System.Collections.Generic;
using UnityEngine;
namespace EasyCharacterAnimation
{
    [Serializable]public sealed class CorrectiveShape
    {
        [InspectorName("Сустав")] public Transform joint;
        [InspectorName("Меш персонажа")] public SkinnedMeshRenderer skin;
        [InspectorName("Имя формы")] public string blendShape;
        [InspectorName("Опорное вращение")] public Quaternion reference=Quaternion.identity;
        [InspectorName("Угол → вес формы")] public AnimationCurve angleToWeight=AnimationCurve.Linear(0,0,120,100);
        [InspectorName("Пульсация мышц")] public float musclePulse;
    }
    [DefaultExecutionOrder(240)]public sealed class CorrectiveDeformationRig : MonoBehaviour
    {
        [InspectorName("Корректирующие формы")] public List<CorrectiveShape> shapes=new List<CorrectiveShape>();
        [InspectorName("Скорость реакции")] public float response=12;
        readonly Dictionary<CorrectiveShape,float> weights=new Dictionary<CorrectiveShape,float>();
        readonly Dictionary<CorrectiveShape,float> originals=new Dictionary<CorrectiveShape,float>();
        void LateUpdate()
        {
            foreach(var s in shapes)if(s.joint!=null&&s.skin!=null&&s.skin.sharedMesh!=null)
            {
                int index=s.skin.sharedMesh.GetBlendShapeIndex(s.blendShape);if(index<0)continue;
                if(!originals.ContainsKey(s))originals[s]=s.skin.GetBlendShapeWeight(index);
                float angle=Quaternion.Angle(s.reference,s.joint.localRotation),target=s.angleToWeight.Evaluate(angle);
                target+=Mathf.Sin(Time.time*8)*s.musclePulse*Mathf.Clamp01(angle/90);
                float previous=weights.TryGetValue(s,out float w)?w:s.skin.GetBlendShapeWeight(index);
                weights[s]=Mathf.Lerp(previous,target,1-Mathf.Exp(-Mathf.Max(0,response)*Time.deltaTime));s.skin.SetBlendShapeWeight(index,weights[s]);
            }
        }
        void OnDisable(){foreach(var s in shapes)if(originals.TryGetValue(s,out float value)&&s.skin!=null&&s.skin.sharedMesh!=null){int index=s.skin.sharedMesh.GetBlendShapeIndex(s.blendShape);if(index>=0)s.skin.SetBlendShapeWeight(index,value);}weights.Clear();originals.Clear();}
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;
namespace EasyCharacterAnimation
{
    [DefaultExecutionOrder(170),DisallowMultipleComponent]
    public sealed class ShooterAnimationRig : MonoBehaviour
    {
        [Header("Модели и синхронизация"),InspectorName("От третьего лица")] public CharacterAnimationPlayer thirdPerson;
        [InspectorName("От первого лица")] public CharacterAnimationPlayer firstPerson;
        [Header("Прицеливание"),InspectorName("Голова")] public Transform head;
        [InspectorName("Грудь")] public Transform chest;
        [InspectorName("Цель взгляда")] public Transform aimTarget;
        [InspectorName("Влияние прицела"),Range(0,1)] public float aimWeight=1;
        [InspectorName("Поворот головы, °")] public float maxHeadYaw=70;
        [InspectorName("Поворот корпуса, °")] public float maxBodyYaw=40;
        [InspectorName("Наклон взгляда, °")] public float maxPitch=50;
        [InspectorName("Ось взгляда головы")] public Vector3 headForward=Vector3.forward;
        [InspectorName("Ось взгляда корпуса")] public Vector3 chestForward=Vector3.forward;
        [Header("Оружие и отдача"),InspectorName("Родитель оружия")] public Transform weaponPivot;
        [InspectorName("Оружие")] public Transform weapon;
        [InspectorName("Правая кисть")] public Transform rightHand;
        [InspectorName("Левая кисть")] public Transform leftHand;
        [InspectorName("Импульс отдачи")] public Vector3 recoilKick=new Vector3(-3,1,0);
        [InspectorName("Возврат после отдачи")] public float recoilReturn=12;
        [InspectorName("Дыхание")] public float breathing=.003f;
        [InspectorName("Покачивание")] public float sway=.01f;
        [Header("Наклон из укрытия"),InspectorName("Сдвиг при наклоне")] public float leanDistance=.15f;
        [InspectorName("Угол наклона, °")] public float leanAngle=12;
        [InspectorName("Наклон"),Range(-1,1)]public float lean;
        [InspectorName("Движение взгляда")] public Vector2 lookDelta;
        [Header("Перезарядка"),InspectorName("Магазин")] public Transform magazine;
        [InspectorName("Затвор")] public Transform bolt;
        [InspectorName("Патрон")] public Transform cartridge;
        [InspectorName("Профиль перезарядки")] public ShooterReloadSequence reload;
        [Header("Боевые действия"),InspectorName("Действие гранаты")] public string grenadeAction;
        [InspectorName("Действие ближнего боя")] public string meleeAction;
        public bool Reloading {get;private set;}
        public float ReloadTime {get;private set;}
        Vector3 recoil,basePosition;
        Quaternion baseRotation;
        Transform cachedPivot;
        readonly List<ReloadStep> ordered=new List<ReloadStep>();
        ShooterReloadSequence activeReload;
        int stepIndex;
        readonly Dictionary<Transform,(Transform parent,Vector3 position,Quaternion rotation,Vector3 scale,bool visible)> reloadRest=new Dictionary<Transform,(Transform,Vector3,Quaternion,Vector3,bool)>();
        public bool PlayAction(string action)
        {
            bool result=thirdPerson!=null&&thirdPerson.Play(action);if(firstPerson!=null&&firstPerson!=thirdPerson)result=firstPerson.Play(action)||result;return result;
        }
        public void Fire(float strength=1){recoil+=recoilKick*Mathf.Clamp(strength,0,10);}
        public void ThrowGrenade(){if(!string.IsNullOrWhiteSpace(grenadeAction))PlayAction(grenadeAction);}
        public void Melee(){if(!string.IsNullOrWhiteSpace(meleeAction))PlayAction(meleeAction);}
        public void TransferWeapon(Transform destination)
        {
            if(weapon==null||destination==null||destination==weapon||destination.IsChildOf(weapon))return;
            var moving=weaponPivot!=null&&weapon.IsChildOf(weaponPivot)?weaponPivot:weapon;
            if(destination==moving||destination.IsChildOf(moving))return;moving.SetParent(destination,true);
            if(moving==weaponPivot){cachedPivot=weaponPivot;basePosition=weaponPivot.localPosition-ProceduralOffset();baseRotation=weaponPivot.localRotation*Quaternion.Inverse(Quaternion.Euler(recoil+new Vector3(0,0,-lean*leanAngle)));}
        }
        public void BeginReload()
        {
            if(reload==null)return;CancelReload();activeReload=reload;Reloading=true;ReloadTime=0;stepIndex=0;
            ordered.Clear();ordered.AddRange(activeReload.steps);ordered.Sort((a,b)=>a.time.CompareTo(b.time));
            foreach(var t in new[]{magazine,bolt,cartridge})if(t!=null)reloadRest[t]=(t.parent,t.localPosition,t.localRotation,t.localScale,t.gameObject.activeSelf);
            if(!string.IsNullOrWhiteSpace(activeReload.bodyAction))PlayAction(activeReload.bodyAction);EvaluateReload(0);
        }
        Transform Part(ReloadPart part)=>part==ReloadPart.Magazine?magazine:part==ReloadPart.Bolt?bolt:cartridge;
        Transform Anchor(ReloadAnchor anchor)=>anchor==ReloadAnchor.LeftHand?leftHand:anchor==ReloadAnchor.RightHand?rightHand:anchor==ReloadAnchor.Weapon?weapon:null;
        public void EvaluateReload(float time)
        {
            if(!Reloading)return;
            if(activeReload==null){CancelReload();return;}
            if(time<ReloadTime){RestoreReload();stepIndex=0;}
            ReloadTime=Mathf.Clamp(time,0,Mathf.Max(.01f,activeReload.duration));
            while(stepIndex<ordered.Count&&ordered[stepIndex].time<=ReloadTime)
            {
                var step=ordered[stepIndex++];var t=Part(step.part);var parent=Anchor(step.anchor);
                if(t==null||parent==t||(parent==null&&step.anchor!=ReloadAnchor.World)||(parent!=null&&parent.IsChildOf(t)))continue;
                t.SetParent(parent,true);if(!step.preserveWorld){t.localPosition=step.position;t.localRotation=Quaternion.Euler(step.rotation);}t.gameObject.SetActive(step.visible);
            }
        }
        void RestoreReload()
        {
            foreach(var item in reloadRest)if(item.Key!=null)
            {
                var saved=item.Value;item.Key.SetParent(saved.parent,false);
                item.Key.SetLocalPositionAndRotation(saved.position,saved.rotation);item.Key.localScale=saved.scale;
                item.Key.gameObject.SetActive(saved.visible);
            }
        }
        public void CancelReload(){RestoreReload();reloadRest.Clear();activeReload=null;Reloading=false;ReloadTime=0;}
        void LateUpdate()
        {
            var physics=GetComponent<CharacterPhysicsRig>();if(physics!=null&&physics.Mode!=CharacterPhysicsMode.Animated)return;
            Aim(chest,chestForward,maxBodyYaw);Aim(head,headForward,maxHeadYaw);
            if(weaponPivot!=null)
            {
                if(cachedPivot!=weaponPivot){cachedPivot=weaponPivot;basePosition=weaponPivot.localPosition;baseRotation=weaponPivot.localRotation;}
                recoil=Vector3.Lerp(recoil,Vector3.zero,1-Mathf.Exp(-Mathf.Max(0,recoilReturn)*Time.deltaTime));
                var offset=ProceduralOffset();
                weaponPivot.localPosition=basePosition+offset;weaponPivot.localRotation=baseRotation*Quaternion.Euler(recoil+new Vector3(0,0,-lean*leanAngle));
            }
            if(Reloading){EvaluateReload(ReloadTime+Time.deltaTime);if(activeReload!=null&&ReloadTime>=activeReload.duration)CancelReload();}
        }
        Vector3 ProceduralOffset()=>new Vector3(-lookDelta.x*sway+lean*leanDistance,Mathf.Sin(Time.time*1.7f)*breathing-lookDelta.y*sway,0);
        void Aim(Transform bone,Vector3 axis,float yawLimit)
        {
            if(bone==null||aimTarget==null||axis.sqrMagnitude<.00001f)return;var direction=transform.InverseTransformDirection(aimTarget.position-bone.position);if(direction.sqrMagnitude<.00001f)return;
            float yaw=Mathf.Clamp(Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg,-yawLimit,yawLimit);float pitch=Mathf.Clamp(-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg,-maxPitch,maxPitch);
            var desired=transform.rotation*Quaternion.Euler(pitch,yaw,0)*Vector3.forward;bone.rotation=Quaternion.Slerp(bone.rotation,Quaternion.FromToRotation(bone.TransformDirection(axis),desired)*bone.rotation,aimWeight);
        }
        void OnDisable(){CancelReload();if(cachedPivot!=null){cachedPivot.localPosition=basePosition;cachedPivot.localRotation=baseRotation;}cachedPivot=null;}
    }
}

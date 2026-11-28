using System;
using System.Collections.Generic;
using UnityEngine;
namespace EasyCharacterAnimation
{
    public enum ReloadPart { [InspectorName("Магазин")] Magazine, [InspectorName("Затвор")] Bolt, [InspectorName("Патрон")] Cartridge }
    public enum ReloadAnchor { [InspectorName("Оружие")] Weapon, [InspectorName("Левая кисть")] LeftHand, [InspectorName("Правая кисть")] RightHand, [InspectorName("Мир")] World }
    [Serializable]public sealed class ReloadStep
    {
        [InspectorName("Время, с")] public float time;
        [InspectorName("Деталь")] public ReloadPart part;
        [InspectorName("Опора")] public ReloadAnchor anchor;
        [InspectorName("Позиция")] public Vector3 position;
        [InspectorName("Поворот, °")] public Vector3 rotation;
        [InspectorName("Видимость")] public bool visible=true;
        [InspectorName("Сохранить мировую позу")] public bool preserveWorld;
    }
    [CreateAssetMenu(menuName="Character Animation/Shooter Reload")]
    public sealed class ShooterReloadSequence : ScriptableObject
    {
        [InspectorName("Длительность, с")] public float duration=2;
        [InspectorName("Действие тела")] public string bodyAction;
        [InspectorName("События деталей")] public List<ReloadStep> steps=new List<ReloadStep>();
    }
}

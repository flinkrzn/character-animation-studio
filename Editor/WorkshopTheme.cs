using UnityEditor;
using UnityEngine.UIElements;
namespace EasyCharacterAnimation
{
    internal static class WorkshopTheme
    {
        internal static void Apply(VisualElement root)
        {
            foreach(var name in new[]{"AnimationWindow.uss","WorkshopShell.uss"})
            {
                var sheet=AssetDatabase.LoadAssetAtPath<StyleSheet>("Packages/com.vibecode.easy-character-animation/Editor/"+name);
                if(sheet==null)continue;while(root.styleSheets.Contains(sheet))root.styleSheets.Remove(sheet);root.styleSheets.Add(sheet);
            }
        }
    }
}

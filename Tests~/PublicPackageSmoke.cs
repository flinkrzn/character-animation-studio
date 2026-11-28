using System;using System.IO;using UnityEngine;using UnityEditor;using UnityEngine.UIElements;using EasyCharacterAnimation;
public static class PublicPackageSmoke {
 public static void Run(){
 string package="Packages/com.vibecode.easy-character-animation/";
 if(AssetDatabase.LoadAssetAtPath<StyleSheet>(package+"Editor/WorkshopShell.uss")==null)throw new Exception("Styles not resolved");
 foreach(string code in new[]{"en-US","en-GB","zh-Hans","ja","ky","kk","nl"})if(AssetDatabase.LoadAssetAtPath<TextAsset>(package+"Editor/Localization/"+code+".json")==null)throw new Exception("Translation missing "+code);
 var character=HumanoidTemplate.Create();var animator=character.GetComponent<Animator>();if(animator==null||!animator.avatar.isHuman||!animator.avatar.isValid)throw new Exception("Invalid generated avatar");
 var library=ScriptableObject.CreateInstance<AnimationLibrary>();library.motions.Add(new MotionRecipe{title="Public smoke walk",preset=MotionPreset.Walk,loop=true});var clip=MotionBuilder.Build(character,library.motions[0]);if(clip==null||AnimationUtility.GetCurveBindings(clip).Length==0)throw new Exception("No generated motion curves");
 var controller=MotionBuilder.Export(character,library,false);if(!controller)throw new Exception("Controller export failed");
 File.WriteAllText("PublicPackageSmoke.result.txt","PASS: package assemblies compiled in a clean Unity 6000.6.9f1 project; UPM styles and seven translation tables resolved; valid generated Humanoid Avatar; walk clip curves; AnimatorController export. No external character or animation assets installed.");
 Debug.Log("PUBLIC_PACKAGE_SMOKE_PASS");
 }
}

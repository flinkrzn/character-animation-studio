using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Formats.Fbx.Exporter;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EasyCharacterAnimation
{
    public static class CharacterFbxExport
    {
        public static string Export(GameObject character)
        {
            if (character == null) throw new InvalidOperationException("Сначала создай риг или выбери готового персонажа в Hierarchy.");
            if (Application.isPlaying || AnimationMode.InAnimationMode()) throw new InvalidOperationException("Останови Play и предпросмотр перед экспортом.");
            if (!character.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s.sharedMesh!=null&&s.bones.Length>0))
                throw new InvalidOperationException("Для экспорта скелета нужен привязанный SkinnedMeshRenderer.");
            MotionBuilder.EnsureFolder();
            const string folder = MotionBuilder.Output + "/FBX";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(MotionBuilder.Output, "FBX");
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/Character.fbx");
            var tempScene=EditorSceneManager.NewPreviewScene();string tempFolder=null;GameObject copy=null;
            try
            {
                copy=UnityEngine.Object.Instantiate(character);copy.name=character.name;SceneManager.MoveGameObjectToScene(copy,tempScene);
                var readablePaths=new Dictionary<string,string>();
                Mesh Readable(Mesh mesh)
                {
                    if(mesh==null||mesh.isReadable)return mesh;
                    string source=AssetDatabase.GetAssetPath(mesh);
                    if(!(AssetImporter.GetAtPath(source) is ModelImporter))
                        throw new InvalidOperationException($"Меш «{mesh.name}» недоступен для чтения. Для FBX нужна версия меша с Read/Write.");
                    if(!readablePaths.TryGetValue(source,out string readable))
                    {
                        if(tempFolder==null)
                        {
                            tempFolder=AssetDatabase.GenerateUniqueAssetPath(folder+"/WorkingMeshes");
                            AssetDatabase.CreateFolder(folder,Path.GetFileName(tempFolder));
                        }
                        string subfolder=AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(tempFolder,(readablePaths.Count+1).ToString()));
                        readable=subfolder+"/"+Path.GetFileName(source);
                        if(!AssetDatabase.CopyAsset(source,readable))throw new InvalidOperationException("Не удалось подготовить читаемую копию модели.");
                        var importer=(ModelImporter)AssetImporter.GetAtPath(readable);
                        importer.isReadable=true;importer.SaveAndReimport();readablePaths.Add(source,readable);
                    }
                    var candidates=AssetDatabase.LoadAllAssetsAtPath(readable).OfType<Mesh>().ToArray();
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string _,out long id);
                    var match=candidates.FirstOrDefault(m=>AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string _,out long candidate)&&candidate==id)
                        ??candidates.Where(m=>m.name==mesh.name).Take(2).ToArray().SingleOrDefault();
                    if(match==null||!match.isReadable)throw new InvalidOperationException($"Меш «{mesh.name}» отсутствует в читаемой копии.");
                    return match;
                }
                foreach(var skin in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(skin.sharedMesh==null)UnityEngine.Object.DestroyImmediate(skin);
                    else skin.sharedMesh=Readable(skin.sharedMesh);
                }
                foreach(var filter in copy.GetComponentsInChildren<MeshFilter>(true))filter.sharedMesh=Readable(filter.sharedMesh);

                string result=ModelExporter.ExportObject(Path.GetFullPath(path),copy,new ExportModelOptions
                {
                    ExportFormat=ExportFormat.Binary,ModelAnimIncludeOption=Include.Model,
                    ExportUnrendered=true,UseMayaCompatibleNames=false,ObjectPosition=ObjectPosition.LocalCentered
                });
                if(string.IsNullOrEmpty(result))throw new InvalidOperationException("FBX Exporter не создал файл. Проверь Console.");
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                var output=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(output==null||!output.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s.sharedMesh!=null&&s.bones.Length>0))
                    throw new InvalidOperationException("FBX сохранился без привязки костей. Проверь настройки меша перед экспортом.");
                EditorGUIUtility.PingObject(output);return path;
            }
            catch
            {
                if(AssetDatabase.AssetPathExists(path))AssetDatabase.DeleteAsset(path);
                throw;
            }
            finally
            {
                if(copy!=null)UnityEngine.Object.DestroyImmediate(copy);
                EditorSceneManager.ClosePreviewScene(tempScene);
                if(tempFolder!=null)AssetDatabase.DeleteAsset(tempFolder);
            }
        }
    }
}

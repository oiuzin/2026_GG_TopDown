using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;
using System.Linq;

public static class PolarBuild {
 const string Folder="Assets/Resources/AnomalyReport/Film/";
 [MenuItem("Report/Build Windows")]
 public static void Build(){
  var sheet=new Texture2D(300,400,TextureFormat.RGBA32,false);
  sheet.LoadImage(File.ReadAllBytes("Assets/Editor/Aligned.png"));sheet.Apply();File.WriteAllBytes(Folder+"Field.png",sheet.EncodeToPNG());
  if(Directory.Exists("../outputs/Anomaly"))File.WriteAllBytes("../outputs/Anomaly/R_Walk.png",sheet.EncodeToPNG());
  File.Copy("Assets/Editor/PolarIcon.png",Folder+"Badge.png",true);
  AssetDatabase.Refresh();
  foreach(var n in new[]{"Field","Badge","Plates","Alarm","Fallen","Pursuit","Roster","Lamp","Module","Key","Pass","Comms","Aid","Notes","Monitor","Panel","Stain","Outpost","Rescue","Remain","Four","Vacant","Steps","Lens","Blind"}){
   var imp=AssetImporter.GetAtPath(Folder+n+".png") as TextureImporter;if(!imp)continue;
   if(n=="Field")imp.spritePixelsPerUnit=100;imp.textureType=TextureImporterType.Default; imp.npotScale=TextureImporterNPOTScale.None;
   imp.filterMode=FilterMode.Point; imp.textureCompression=TextureImporterCompression.Uncompressed;
   imp.mipmapEnabled=false;imp.alphaIsTransparency=true;imp.SaveAndReimport();
  }
  foreach(var path in Directory.GetFiles("Assets/Resources/AnomalyReport/Crew","*.png",SearchOption.AllDirectories)){
    string asset=path.Replace((char)92,'/');
    if(!asset.EndsWith("dialogue.png")&&!asset.EndsWith("walk-128px.png")&&!asset.EndsWith("96x96.png"))continue;
    var t=AssetImporter.GetAtPath(asset) as TextureImporter;
    if(!t)continue;
    t.filterMode=FilterMode.Point;t.npotScale=TextureImporterNPOTScale.None;t.textureCompression=TextureImporterCompression.Uncompressed;t.mipmapEnabled=false;t.alphaIsTransparency=true;
    if(asset.EndsWith("walk-128px.png"))t.spritePixelsPerUnit=100;t.SaveAndReimport();
  }
  PlayerSettings.productName="이상 보고서";PlayerSettings.companyName="PolarLog-2025280109";
  PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;PlayerSettings.runInBackground=true;
  PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown,new[]{AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Badge.png")});
  EditorBuildSettings.scenes=EditorBuildSettings.scenes.Take(9).ToArray();
  AssetDatabase.SaveAssets();
  var result=BuildPipeline.BuildPlayer(EditorBuildSettings.scenes.Select(s=>s.path).ToArray(),"Builds/Windows/AnomalyReport.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
  if(result.summary.result!=BuildResult.Succeeded)throw new System.Exception("Windows build failed");
 }
}


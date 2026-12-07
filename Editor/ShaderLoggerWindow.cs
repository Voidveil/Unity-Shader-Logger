using System.Collections.Generic;using System.IO;using System.Linq;using System.Text;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;
public class ShaderLoggerWindow:EditorWindow{
public enum Mode{PerMaterial,PerShaderName,Combined}
[SerializeField]List<Material> mats=new();[SerializeField]List<GameObject> roots=new();Material diffA,diffB;Mode mode=Mode.Combined;
bool modOnly=false,hideNull=false,disKw=true,globKw=false,showTexPaths=true,autoUnlock=true,hideUiProps=true,relockAfter=false;string outDir,search="",status="";
SerializedObject so;SerializedProperty mp,rp;Vector2 sp;
[MenuItem("Tools/Shader Helper/Shader Logger")]public static void Open()=>GetWindow<ShaderLoggerWindow>("Shader Logger");
void OnEnable(){so=new(this);mp=so.FindProperty("mats");rp=so.FindProperty("roots");outDir=Path.Combine(Application.dataPath,"Shader Helper/Editor/ShaderLogs");}
int tab=0;List<string> vLines=new();bool foldAvs=true,foldMats=true,foldSet=true,foldDiff=false,vWarn=true,vTex=true,vMatcap=true,vSem=true,vKw=false,vOther=false,dirtyView=true;string previewTxt="",cachedRich="";Vector2 vScroll;
void OnGUI(){
so.Update();
EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
tab=GUILayout.Toolbar(tab,new[]{"Scanner & Export","Log Viewer"},EditorStyles.toolbarButton,GUILayout.Width(220));
GUILayout.FlexibleSpace();
if(GUILayout.Button("Preset: Full Scan",EditorStyles.toolbarButton,GUILayout.Width(110))){modOnly=false;hideNull=false;disKw=true;globKw=false;}
if(GUILayout.Button("Preset: Changes Only",EditorStyles.toolbarButton,GUILayout.Width(130))){modOnly=true;hideNull=true;disKw=false;globKw=false;}
EditorGUILayout.EndHorizontal();
if(tab==1){DrawViewerTab();so.ApplyModifiedProperties();return;}

foldMats=EditorGUILayout.Foldout(foldMats,$"Target Materials ({mats.Count})");
if(foldMats){
EditorGUILayout.BeginVertical("box");
foldAvs=EditorGUILayout.Foldout(foldAvs,$"Avatars / Prefabs ({roots.Count})",true);
if(foldAvs){
EditorGUILayout.PropertyField(rp,new GUIContent("Avatars List"),true);
EditorGUILayout.BeginHorizontal();
if(GUILayout.Button("Add Selected Avatars"))foreach(var g in Selection.gameObjects)if(g&&!roots.Contains(g))roots.Add(g);
if(GUILayout.Button("Grab All Mats"))foreach(var g in roots.Where(x=>x))foreach(var r in g.GetComponentsInChildren<Renderer>(true))foreach(var m in r.sharedMaterials)if(m&&!mats.Contains(m))mats.Add(m);
if(GUILayout.Button("Clear Avatars",GUILayout.Width(100)))roots.Clear();
EditorGUILayout.EndHorizontal();
}
EditorGUILayout.BeginHorizontal();
if(GUILayout.Button("Add Selected Mats"))foreach(var o in Selection.objects)if(o is Material m&&!mats.Contains(m))mats.Add(m);
if(GUILayout.Button("Grab Scene Mats"))foreach(var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))foreach(var m in r.sharedMaterials)if(m&&!mats.Contains(m))mats.Add(m);
if(GUILayout.Button("Clear Mats"))mats.Clear();
EditorGUILayout.EndHorizontal();
if(mp.isExpanded){sp=EditorGUILayout.BeginScrollView(sp,GUILayout.MaxHeight(160));EditorGUILayout.PropertyField(mp,true);EditorGUILayout.EndScrollView();}
else EditorGUILayout.PropertyField(mp,true);
EditorGUILayout.EndVertical();
}

foldSet=EditorGUILayout.Foldout(foldSet,"Export & Filter Settings",true,EditorStyles.foldoutHeader);
if(foldSet){
EditorGUILayout.BeginVertical("box");
EditorGUILayout.BeginHorizontal();
mode=(Mode)EditorGUILayout.EnumPopup("Group Output By",mode);
bool comb=EditorGUILayout.ToggleLeft("Combined",mode==Mode.Combined,GUILayout.Width(85));
if(comb)mode=Mode.Combined;else if(mode==Mode.Combined)mode=Mode.PerMaterial;
EditorGUILayout.EndHorizontal();
search=EditorGUILayout.TextField("Search Filter",search);
EditorGUILayout.BeginHorizontal();
modOnly=EditorGUILayout.ToggleLeft("Only Modified Values",modOnly,GUILayout.Width(160));
hideNull=EditorGUILayout.ToggleLeft("Hide Empty Textures",hideNull);
EditorGUILayout.EndHorizontal();
EditorGUILayout.BeginHorizontal();
disKw=EditorGUILayout.ToggleLeft("List ALL Keywords",disKw,GUILayout.Width(160));
showTexPaths=EditorGUILayout.ToggleLeft("Show Texture Paths",showTexPaths);
EditorGUILayout.EndHorizontal();
EditorGUILayout.BeginHorizontal();
globKw=EditorGUILayout.ToggleLeft("Include Global Keywords",globKw,GUILayout.Width(160));
autoUnlock=EditorGUILayout.ToggleLeft("Auto-Unlock Before Scan",autoUnlock);
EditorGUILayout.EndHorizontal();
EditorGUILayout.BeginHorizontal();
hideUiProps=EditorGUILayout.ToggleLeft("Hide UI/Internal Props",hideUiProps,GUILayout.Width(160));
relockAfter=EditorGUILayout.ToggleLeft("Re-Lock After Scan",relockAfter);
EditorGUILayout.EndHorizontal();
EditorGUILayout.BeginHorizontal();outDir=EditorGUILayout.TextField("Output Folder",outDir);
if(GUILayout.Button("...",GUILayout.Width(30))){var s=EditorUtility.OpenFolderPanel("Folder",outDir,"");if(s!="")outDir=s;}
EditorGUILayout.EndHorizontal();
EditorGUILayout.EndVertical();
}

EditorGUILayout.Space(4);
EditorGUILayout.BeginHorizontal();
GUI.backgroundColor=new Color(0.35f,0.85f,0.45f);
if(GUILayout.Button("Export Logs",GUILayout.Height(30)))Export();
GUI.backgroundColor=Color.white;
if(GUILayout.Button("Export CSV Map",GUILayout.Height(30),GUILayout.Width(115)))ExportCSV();if(GUILayout.Button("Open Folder",GUILayout.Height(30),GUILayout.Width(90))){Directory.CreateDirectory(outDir);EditorUtility.RevealInFinder(outDir);}
EditorGUILayout.EndHorizontal();
if(status!="")EditorGUILayout.HelpBox(status,MessageType.Info);
EditorGUILayout.Space(4);

foldDiff=EditorGUILayout.Foldout(foldDiff,"Quick Material Diff (Compare 2)");
if(foldDiff){
EditorGUILayout.BeginVertical("box");
diffA=(Material)EditorGUILayout.ObjectField("Material A",diffA,typeof(Material),false);
diffB=(Material)EditorGUILayout.ObjectField("Material B",diffB,typeof(Material),false);
GUI.enabled=diffA&&diffB;
if(GUILayout.Button("Export Diff Log"))ExportDiff();
GUI.enabled=true;EditorGUILayout.EndVertical();
}
so.ApplyModifiedProperties();
}
void RebuildCache(){
dirtyView=false;vLines.Clear();if(string.IsNullOrEmpty(previewTxt))return;
string sec="",f=search.ToLower();
foreach(var raw in previewTxt.Split('\n')){
string line=raw.TrimEnd('\r');
if(line.StartsWith("[ ")&&line.EndsWith(" ]")){sec=line;vLines.Add($"<color=#8CE99A><b>{line}</b></color>");continue;}
if(line.StartsWith("===")){vLines.Add($"<b><color=#7CC7FF>{line}</color></b>");continue;}
if(line.StartsWith("Material:")||line.StartsWith("Shader:")){vLines.Add($"<b>{line}</b>");continue;}
if(hideUiProps&&(line.Contains("_Hibiki")||line.Contains("_DriveFrom")||line.Contains("_DriveRange")||line.Contains("_Slice (")||line.Contains("_Array (")||System.Text.RegularExpressions.Regex.IsMatch(line,"_(Slot[0-3]|(Alpha)?Key[0-7]|Settings)\\s*\\(")))continue;
if(f!=""&&!line.ToLower().Contains(f))continue;
bool isWarn=sec.Contains("CRITICAL")||sec.Contains("CONFLICT")||line.Contains("[CRITICAL")||line.Contains("[!]");
bool isComp=sec.Contains("COMPATIBLE")||line.Contains("[COMPATIBLE]");
bool isKw=sec.Contains("KEYWORDS");
bool isSem=sec.Contains("SEMANTIC");
bool isTex=line.Contains("[Tex]")||line.Contains("[Mask]")||sec.Contains("TEXTURE")||sec.Contains("NORMAL")||sec.Contains("ALPHA");
bool isMc=sec.Contains("MATCAP")||line.Contains("Hex:#");
if(isWarn){if(vWarn)vLines.Add($"<color=#FF4C4C><b>{line}</b></color>");continue;}
if(isComp){if(vWarn)vLines.Add($"<color=#51CF66><b>{line}</b></color>");continue;}
if(isKw){if(vKw)vLines.Add(line);continue;}
if(isSem){if(vSem)vLines.Add(line);continue;}
if((isTex&&vTex)||(isMc&&vMatcap)||(!isTex&&!isMc&&vOther))vLines.Add(line);
}}
void DrawViewerTab(){
EditorGUILayout.BeginVertical("box");
EditorGUILayout.BeginHorizontal();
if(GUILayout.Button("Generate Preview",GUILayout.Height(24))){var list=mats.Where(m=>m).Distinct().ToList();previewTxt=list.Count>0?Build(list,"Live Diagnostic Preview"):"No materials loaded!";dirtyView=true;}
if(GUILayout.Button("Load Last Log",GUILayout.Height(24))){string f=$"{outDir}/Combined_Log.txt";if(File.Exists(f)){previewTxt=File.ReadAllText(f);dirtyView=true;}}
if(GUILayout.Button("Copy",GUILayout.Height(24),GUILayout.Width(55)))EditorGUIUtility.systemCopyBuffer=previewTxt;
EditorGUILayout.EndHorizontal();
EditorGUI.BeginChangeCheck();
EditorGUILayout.BeginHorizontal();
vWarn=EditorGUILayout.ToggleLeft("Conflicts (Red)",vWarn,GUILayout.Width(115));
vTex=EditorGUILayout.ToggleLeft("Textures/Masks",vTex,GUILayout.Width(115));
vMatcap=EditorGUILayout.ToggleLeft("MatCaps/Colors",vMatcap,GUILayout.Width(115));
vSem=EditorGUILayout.ToggleLeft("Semantic Map",vSem,GUILayout.Width(105));
EditorGUILayout.EndHorizontal();
EditorGUILayout.BeginHorizontal();
vKw=EditorGUILayout.ToggleLeft("Keywords",vKw,GUILayout.Width(115));
vOther=EditorGUILayout.ToggleLeft("Other Props",vOther,GUILayout.Width(115));
hideUiProps=EditorGUILayout.ToggleLeft("Hide Hibiki/UI Slots",hideUiProps);
EditorGUILayout.EndHorizontal();
EditorGUILayout.BeginHorizontal();
GUILayout.Label("Search:",GUILayout.Width(48));search=EditorGUILayout.TextField(search);
if(GUILayout.Button("X",GUILayout.Width(24)))search="";
EditorGUILayout.EndHorizontal();
if(EditorGUI.EndChangeCheck()||dirtyView)RebuildCache();
EditorGUILayout.EndVertical();

var rich=new GUIStyle(EditorStyles.label){richText=true,wordWrap=false,fontSize=11};
float lh=16f;
vScroll=EditorGUILayout.BeginScrollView(vScroll,"box",GUILayout.ExpandHeight(true));
if(vLines.Count==0)EditorGUILayout.HelpBox("Click 'Generate Preview' to inspect loaded materials.",MessageType.Info);
else{
Rect total=GUILayoutUtility.GetRect(10,vLines.Count*lh,GUILayout.ExpandWidth(true));
int first=Mathf.Max(0,Mathf.FloorToInt(vScroll.y/lh)-2);
int last=Mathf.Min(vLines.Count-1,first+Mathf.CeilToInt(position.height/lh)+6);
for(int i=first;i<=last;i++)GUI.Label(new Rect(total.x,total.y+i*lh,total.width,lh),vLines[i],rich);
}
EditorGUILayout.EndScrollView();
}
void ExportCSV(){
var list=mats.Where(m=>m).Distinct().ToList();if(list.Count==0)return;if(autoUnlock)UnlockMaterials(list);Directory.CreateDirectory(outDir);
var rows=new Dictionary<string,Dictionary<string,string>>();
foreach(var m in list){var s=m.shader;
for(int i=0;i<s.GetPropertyCount();i++){
var n=s.GetPropertyName(i);var desc=CleanDesc(s.GetPropertyDescription(i));
if(n.StartsWith("m_")||n.StartsWith("s_")||n.StartsWith("footer_")||n=="_DummyProperty"||n.StartsWith("_ShaderUIWarning"))continue;
var key=$"[{GetCat(n,desc)}] {n} ({desc})";
if(!rows.ContainsKey(key))rows[key]=new();
rows[key][m.name]=Val(m,n,s.GetPropertyType(i)).Replace(",",";");
}}
var sb=new StringBuilder("Category & Property,"+string.Join(",",list.Select(m=>m.name))+"\n");
foreach(var r in rows.OrderBy(x=>x.Key))sb.AppendLine($"\"{r.Key}\","+string.Join(",",list.Select(m=>r.Value.ContainsKey(m.name)?$"\"{r.Value[m.name]}\"":"\"-\"")));
string f=$"{outDir}/CrossShader_Map.csv";File.WriteAllText(f,sb.ToString());AssetDatabase.Refresh();
status=$"Saved CSV Map -> {f}";EditorUtility.RevealInFinder(f);
}
void UnlockMaterials(List<Material> list){
var locked=list.Where(m=>m&&m.shader&&(m.shader.name.StartsWith("Hidden/Locked/")||m.HasProperty("_ShaderOptimizerEnabled")&&m.GetFloat("_ShaderOptimizerEnabled")>0.5f||m.shader.name.Contains("lilToon")&&m.shader.name.StartsWith("Hidden/"))).ToList();
if(locked.Count==0)return;
var poiType=System.AppDomain.CurrentDomain.GetAssemblies().SelectMany(a=>{try{return a.GetTypes();}catch{return new System.Type[0];}}).FirstOrDefault(t=>t.FullName=="Thry.ShaderOptimizer");
var poiMethod=poiType?.GetMethod("UnlockMaterials",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static);
if(poiMethod!=null){try{poiMethod.Invoke(null,new object[]{locked});}catch{}}
var lilType=System.AppDomain.CurrentDomain.GetAssemblies().SelectMany(a=>{try{return a.GetTypes();}catch{return new System.Type[0];}}).FirstOrDefault(t=>t.Name=="lilMaterialUtils"||t.Name=="lilToonInspector");
var lilMethod=lilType?.GetMethod("UnlockMaterial",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
if(lilMethod!=null){foreach(var m in locked)try{lilMethod.Invoke(null,new object[]{m});}catch{}}
AssetDatabase.SaveAssets();AssetDatabase.Refresh();
Debug.Log($"[ShaderLogger] Attempted auto-unlock on {locked.Count} material(s).");
}
void Export(){
var list=mats.Where(m=>m).Distinct().ToList();
if(list.Count==0){status="No materials in list! Click 'Grab All Mats' first.";Debug.LogWarning("[ShaderLogger] "+status);return;}
if(autoUnlock)UnlockMaterials(list);Directory.CreateDirectory(outDir);int files=0;string lastFile="";
if(mode==Mode.PerMaterial){foreach(var m in list){lastFile=$"{outDir}/Mat_{Clean(m.name)}.txt";File.WriteAllText(lastFile,Build(new[]{m},m.name));files++;}}
else if(mode==Mode.PerShaderName){foreach(var g in list.GroupBy(m=>m.shader)){lastFile=$"{outDir}/Shader_{Clean(g.Key.name)}.txt";File.WriteAllText(lastFile,Build(g,g.Key.name));files++;}}
else{var u=list.GroupBy(m=>$"{m.name}_{m.shader.name}_{string.Join(",",m.enabledKeywords.Select(k=>k.name).OrderBy(x=>x))}").Select(g=>g.First()).ToList();lastFile=$"{outDir}/Combined_Log.txt";previewTxt=Build(u,$"Combined ({u.Count} Unique)");dirtyView=true;File.WriteAllText(lastFile,previewTxt);files=1;}
status=$"Saved {files} file(s) at {System.DateTime.Now:HH:mm:ss} -> {(files==1?lastFile:outDir)}";
Debug.Log($"[ShaderLogger] {status}");
AssetDatabase.Refresh();EditorUtility.RevealInFinder(files==1?lastFile:outDir);
}
void ExportDiff(){if(autoUnlock)UnlockMaterials(new List<Material>{diffA,diffB});
Directory.CreateDirectory(outDir);var sb=new StringBuilder($"=== CATEGORIZED DIFF: {diffA.name} vs {diffB.name} ===\nShaders: {diffA.shader.name} | {diffB.shader.name}\nQueue: {diffA.renderQueue} vs {diffB.renderQueue}\n\n[ KEYWORDS ]\n");
var kwA=new HashSet<string>(diffA.enabledKeywords.Select(k=>k.name));var kwB=new HashSet<string>(diffB.enabledKeywords.Select(k=>k.name));
foreach(var k in kwA.Except(kwB))sb.AppendLine($"  [Only in {diffA.name}] {k}");
foreach(var k in kwB.Except(kwA))sb.AppendLine($"  [Only in {diffB.name}] {k}");
var s=diffA.shader;var groups=new Dictionary<string,List<string>>();
for(int i=0;i<s.GetPropertyCount();i++){
var n=s.GetPropertyName(i);if(!diffB.HasProperty(n))continue;var t=s.GetPropertyType(i);
var vA=Val(diffA,n,t);var vB=Val(diffB,n,t);
if(vA!=vB){var cat=GetCat(n,CleanDesc(s.GetPropertyDescription(i)));if(!groups.ContainsKey(cat))groups[cat]=new();groups[cat].Add($"  - {n} ({CleanDesc(s.GetPropertyDescription(i))}):\n      A ({diffA.name}): {vA}\n      B ({diffB.name}): {vB}");}
}
foreach(var g in groups){sb.AppendLine($"\n[ {g.Key} ]");foreach(var line in g.Value)sb.AppendLine(line);}
File.WriteAllText($"{outDir}/Diff_{Clean(diffA.name)}_vs_{Clean(diffB.name)}.txt",sb.ToString());
EditorUtility.RevealInFinder(outDir);
}
string BuildConflictWarnings(Material m){
var crit=new List<string>();var comp=new List<string>();string sh=m.shader.name.ToLower();
bool isPoi=sh.Contains("poiyomi"),isLil=sh.Contains("liltoon"),isHib=sh.Contains("hibiki");
var kws=new HashSet<string>(m.enabledKeywords.Select(k=>k.name));
var allKws=new HashSet<string>(m.shader.keywordSpace.keywords.Select(k=>k.name));
if(isPoi&&m.HasProperty("_Matcap2Enable"))crit.Add("[CRITICAL - Misnamed/Collision] Poiyomi 0-based indexing (_Matcap2 = Layer 2) collides with Hibiki 1-based (_Matcap1 = Layer 1).");
if(isHib&&m.HasProperty("_Matcap1On"))crit.Add("[CRITICAL - Misnamed/Collision] Hibiki 1-based indexing (_Matcap1 / _EmissionOn) collides with Poiyomi 0-based (_Emission1 = Layer 2).");
if(m.HasProperty("_Base1")||m.HasProperty("_BaseColor1")||m.HasProperty("_Main1Tex")||m.HasProperty("_Color1"))crit.Add("[CRITICAL - Misnamed Base] Uses 1-based Base/Main naming (_Base1 / _Main1 / _Color1) instead of standard (_MainTex / _Main2ndTex / _Main3rdTex).");
if((m.HasProperty("_Main2ndTex")||m.HasProperty("_Emission2ndColor"))&&(m.HasProperty("_Matcap1On")||m.HasProperty("_Emission2On")))crit.Add("[CRITICAL - Mixed Naming] Mixes ordinal suffixes (2nd/3rd) with numeric suffixes (1/2/3).");
if(!isLil&&kws.Any(k=>k.StartsWith("LIL_")))crit.Add("[CRITICAL - Leftover Keywords] Active LIL_ keywords found on a non-lilToon shader.");
if(!isPoi&&kws.Any(k=>k.StartsWith("POI_")))crit.Add("[CRITICAL - Leftover Keywords] Active POI_ keywords found on a non-Poiyomi shader.");
if(!isHib&&kws.Any(k=>k.StartsWith("HIBIKI_")))crit.Add("[CRITICAL - Leftover Keywords] Active HIBIKI_ keywords found on a non-Hibiki shader.");
if((isLil||isHib)&&kws.Any(k=>k=="_SUNDISK_SIMPLE"||k=="EFFECT_BUMP"||k=="_SPECGLOSSMAP"))crit.Add("[CRITICAL - Leftover Standard Keywords] Unity Standard/Skybox keywords (_SUNDISK_SIMPLE / EFFECT_BUMP) left on material.");
if(isHib){
(string prop,string kw)[] hibChecks={("_OutlineOn","HIBIKI_LEFT_OUT_OutlineOn"),("_EmissionOn","HIBIKI_LEFT_OUT_EmissionOn"),("_Emission2On","HIBIKI_LEFT_OUT_Emission2On"),("_Matcap1On","HIBIKI_LEFT_OUT_Matcap1On"),("_Matcap2On","HIBIKI_LEFT_OUT_Matcap2On"),("_Rim1On","HIBIKI_LEFT_OUT_Rim1On"),("_ReflectionsOn","HIBIKI_LEFT_OUT_ReflectionsOn"),("_GrabPassOn","HIBIKI_LEFT_OUT_GrabPassOn"),("_DissolveOn","HIBIKI_LEFT_OUT_DissolveOn"),("_SubsurfaceOn","HIBIKI_LEFT_OUT_SubsurfaceOn")};
foreach(var hc in hibChecks)if(m.HasProperty(hc.prop)&&m.GetFloat(hc.prop)>0.5f&&allKws.Contains(hc.kw)&&!kws.Contains(hc.kw))crit.Add($"[CRITICAL - Keyword Left Out] {hc.prop} is ON (1.0), but keyword '{hc.kw}' is disabled!");
}
if(m.HasProperty("_MainTex")&&m.HasProperty("_Color"))comp.Add("[COMPATIBLE] Base Color & Main Texture (_MainTex, _Color) match universal standard.");
if(m.HasProperty("_BumpMap")&&m.HasProperty("_BumpScale"))comp.Add("[COMPATIBLE] Normal Map & Scale (_BumpMap, _BumpScale) use standard cross-shader naming.");
if(m.HasProperty("_EmissionColor")&&m.HasProperty("_EmissionMap"))comp.Add("[COMPATIBLE] Primary Emission Color & Map (_EmissionColor, _EmissionMap) align across Poiyomi/lilToon/Hibiki.");
if(m.HasProperty("_Cull")&&m.HasProperty("_ZWrite")&&m.HasProperty("_ZTest")&&m.HasProperty("_StencilRef"))comp.Add("[COMPATIBLE] Core Rendering & Stencil pipeline (_Cull, _ZWrite, _ZTest, _StencilRef) uses standard Unity naming.");
var sb=new StringBuilder();
if(crit.Count>0){sb.AppendLine("\n[ ! CRITICAL NAMESPACE & KEYWORD WARNINGS ! ]");foreach(var item in crit)sb.AppendLine("  [!] "+item);}
if(comp.Count>0){sb.AppendLine("\n[ COMPATIBLE CROSS-SHADER FEATURES ]");foreach(var item in comp)sb.AppendLine("  [+] "+item);}
return sb.ToString();
}
string BuildSemanticMap(Material m){
var sb=new StringBuilder("\n[ SEMANTIC FEATURE EQUIVALENCE MAP (POIYOMI <-> LILTOON <-> HIBIKI) ]\n");
(string label,string poi,string lil,string hib)[] pairs={
("Base Color Tint","_Color","_Color","_Color"),("Base Texture","_MainTex","_MainTex","_MainTex"),
("Normal Map Toggle","_BumpMap","_UseBumpMap","_BumpMap"),("Normal Texture","_BumpMap","_BumpMap","_BumpMap"),("Normal Strength","_BumpScale","_BumpScale","_BumpScale"),
("Alpha Cutoff","_Cutoff","_Cutoff","_Cutoff"),("Alpha Mask","_AlphaMask","_AlphaMask","_AlphaMap"),
("Shadow Toggle","_ShadingEnabled","_UseShadow","_ShadingStyle"),("Shadow Strength","_ShadowStrength","_ShadowStrength","_ShadeMinimum"),("Shadow Ramp / Tex","_ToonRamp","_ShadowColorTex","_ShadeMap"),
("MatCap 1 Toggle","_MatcapEnable","_UseMatCap","_Matcap1On"),("MatCap 1 Texture","_Matcap","_MatCapTex","_Matcap1Tex"),("MatCap 1 Mask","_MatcapMask","_MatCapBlendMask","_Matcap1MaskTex"),("MatCap 1 Color","_MatcapColor","_MatCapColor","_Matcap1Color"),
("MatCap 2 Toggle","_Matcap2Enable","_UseMatCap2nd","_Matcap2On"),("MatCap 2 Texture","_Matcap2","_MatCap2ndTex","_Matcap2Tex"),("MatCap 2 Mask","_Matcap2Mask","_MatCap2ndBlendMask","_Matcap2MaskTex"),
("Rim Light Toggle","_EnableRimLighting","_UseRim","_Rim1On"),("Rim Light Color","_RimLightColor","_RimColor","_Rim1Color"),("Rim Light Mask","_RimMask","_RimColorTex","_Rim1MaskTex"),("Rim Width / Border","_RimWidth","_RimBorder","_Rim1Width"),
("Emission 1 Toggle","_EnableEmission","_UseEmission","_EmissionOn"),("Emission 1 Color","_EmissionColor","_EmissionColor","_EmissionColor"),("Emission 1 Map","_EmissionMap","_EmissionMap","_EmissionMap"),("Emission 1 Mask","_EmissionMask","_EmissionBlendMask","_EmissionMaskTex"),("Emission 1 Strength","_EmissionStrength","_EmissionBlend","_EmissionStrength"),
("Emission 2 Toggle","_EnableEmission1","_UseEmission2nd","_Emission2On"),("Emission 2 Color","_EmissionColor1","_Emission2ndColor","_Emission2Color"),("Emission 2 Map","_EmissionMap1","_Emission2ndMap","_Emission2Map"),("Emission 2 Mask","_EmissionMask1","_Emission2ndBlendMask","_Emission2MaskTex"),("Emission 2 Strength","_EmissionStrength1","_Emission2ndBlend","_Emission2Strength"),
("AudioLink Toggle","_EnableAudioLink","_UseAudioLink","_AudioLinkAmount"),
("Outline Toggle","_EnableOutlines","_UseOutline","_OutlineOn"),("Outline Width","_LineWidth","_OutlineWidth","_OutlineWidth"),("Outline Color","_LineColor","_OutlineColor","_OutlineColor"),("Outline Mask","_OutlineMask","_OutlineWidthMask","_OutlineMaskTex"),
("GrabPass Toggle","_EnableGrabpass","_TransparentMode","_GrabPassOn"),("Packed Array 0","","","_PackedArray0"),
("Cull Mode","_Cull","_Cull","_Cull"),("ZWrite","_ZWrite","_ZWrite","_ZWrite"),("ZTest","_ZTest","_ZTest","_ZTest"),("Stencil Ref","_StencilRef","_StencilRef","_StencilRef")
};
foreach(var x in pairs){
string prop=m.HasProperty(x.poi)?x.poi:(m.HasProperty(x.lil)?x.lil:(m.HasProperty(x.hib)?x.hib:""));
if(prop=="")continue;
int idx=m.shader.FindPropertyIndex(prop);
string val=idx>=0?Val(m,prop,m.shader.GetPropertyType(idx)):"N/A";
sb.AppendLine($"  - {x.label,-24} | {val,-35} [Poi:{x.poi} | lil:{x.lil} | Hib:{x.hib}]");
}return sb.ToString();
}
string Build(IEnumerable<Material> ms,string title){
var sb=new StringBuilder($"=== {title} ===\n");string f=search.ToLower();
if(globKw){sb.AppendLine("--- GLOBAL KEYWORDS ---");foreach(var k in Shader.globalKeywords)if(Shader.IsKeywordEnabled(k))sb.AppendLine($"  [G] {k.name}");}
foreach(var m in ms){
var s=m.shader;sb.AppendLine($"\n============================================================\nMaterial: {m.name} | Path: {AssetDatabase.GetAssetPath(m)}\nShader: {s.name} | Queue: {m.renderQueue} | GPU Instancing: {m.enableInstancing}\n============================================================");
sb.AppendLine("\n[ ENABLED KEYWORDS ]");
foreach(var k in m.enabledKeywords.OrderBy(x=>x.name))if(f==""||k.name.ToLower().Contains(f))sb.AppendLine($"  [+] {k.name}");
if(disKw){sb.AppendLine("\n[ DISABLED SHADER KEYWORDS ]");var set=new HashSet<string>(m.enabledKeywords.Select(x=>x.name));foreach(var k in s.keywordSpace.keywords.OrderBy(x=>x.name))if(!set.Contains(k.name)&&(f==""||k.name.ToLower().Contains(f)))sb.AppendLine($"  [-] {k.name}");}
var groups=new Dictionary<string,List<string>>();
for(int i=0;i<s.GetPropertyCount();i++){
var n=s.GetPropertyName(i);var desc=CleanDesc(s.GetPropertyDescription(i));var t=s.GetPropertyType(i);
if(hideUiProps&&(n.StartsWith("m_")||n.StartsWith("s_")||n.StartsWith("footer_")||n=="_DummyProperty"||n.StartsWith("_ShaderUIWarning")||n.StartsWith("_Hibiki")||n.EndsWith("_DriveFrom")||n.EndsWith("_DriveRange")||n.EndsWith("_Slice")||n.EndsWith("_Array")||System.Text.RegularExpressions.Regex.IsMatch(n,"_(Slot[0-3]|(Alpha)?Key[0-7]|Settings)$")))continue;if(f!=""&&!n.ToLower().Contains(f)&&!desc.ToLower().Contains(f))continue;
if(t==ShaderPropertyType.Texture){var tx=m.GetTexture(n);if((hideNull||modOnly)&&!tx)continue;}
else if(modOnly){
if((t==ShaderPropertyType.Float||t==ShaderPropertyType.Range)&&Mathf.Approximately(m.GetFloat(n),s.GetPropertyDefaultFloatValue(i)))continue;
if(t==ShaderPropertyType.Int&&m.GetInt(n)==s.GetPropertyDefaultIntValue(i))continue;
if((t==ShaderPropertyType.Color||t==ShaderPropertyType.Vector)&&m.GetVector(n)==s.GetPropertyDefaultVectorValue(i))continue;
}
var cat=GetCat(n,desc);if(!groups.ContainsKey(cat))groups[cat]=new();
string tag=t==ShaderPropertyType.Texture?(n.ToLower().Contains("mask")||desc.ToLower().Contains("mask")?"[Mask] ":"[Tex] "):"";
groups[cat].Add($"  - {tag}{n} ({desc}): {Val(m,n,t)}");
}
sb.Append(BuildConflictWarnings(m));foreach(var g in groups){sb.AppendLine($"\n[ {g.Key} ]");foreach(var line in g.Value)sb.AppendLine(line);}sb.Append(BuildSemanticMap(m));
}return sb.ToString();
}
string CleanDesc(string d)=>d.StartsWith("s")&&d.Length>1&&char.IsUpper(d[1])?d.Substring(1):d;
string GetCat(string n,string d){
string l=n.ToLower();
if(l.Contains("outline")||l.StartsWith("_line"))return "OUTLINE";
if(l.Contains("fur")||l.Contains("tess")||l.Contains("refraction")||l.Contains("gem"))return "FUR / TESSELLATION / GEM / REFRACTION";
if(l.Contains("emission2nd")||l.Contains("emission1")||l.Contains("emissiveblink1")||l.Contains("emissivescroll1"))return "EMISSION 2ND / LAYER 2";
if(l.Contains("emission"))return "EMISSION (LAYER 1)";
if(l.Contains("main3rd")||l.Contains("color3rd"))return "MAIN COLOR 3RD";
if(l.Contains("main2nd")||l.Contains("color2nd"))return "MAIN COLOR 2ND";
if(l.Contains("alphamask"))return "ALPHA MASK";
if(l.Contains("maintex")||l=="_color"||l.Contains("maingradation")||l.Contains("maincoloradjust")||l=="_basemap"||l=="_basecolor"||l=="_basecolormap")return "MAIN COLOR (BASE)";
if(l.Contains("bump2nd"))return "NORMAL MAP 2ND";
if(l.Contains("bump"))return "NORMAL MAP";
if(l.Contains("anisotropy")||l.Contains("backlight"))return "ANISOTROPY & BACKLIGHT";
if(l.Contains("rimshade"))return "RIM SHADE";
if(l.Contains("shadow"))return "SHADOW & AO";
if(l.Contains("matcap2nd")||l.StartsWith("_matcap2")||l.StartsWith("_matcap3")||l.StartsWith("_matcap4"))return "MATCAP 2ND / EXTRA LAYERS";
if(l.Contains("matcap"))return "MATCAP (LAYER 1)";
if(l.Contains("reflection")||l.Contains("metallic")||l.Contains("smoothness")||l.Contains("specular"))return "REFLECTION & METALLIC";
if(l.Contains("rim"))return "RIM LIGHT";
if(l.Contains("glitter"))return "GLITTER";
if(l.Contains("parallax")||l.Contains("distancefade"))return "PARALLAX & DISTANCE FADE";
if(l.Contains("audiolink"))return "AUDIOLINK";
if(l.Contains("dissolve")||l.Contains("idmask")||l.Contains("udim"))return "DISSOLVE, ID MASK & UDIM";
if(l.Contains("stencil")||l.Contains("cull")||l.Contains("blend")||l.Contains("zwrite")||l.Contains("ztest")||l.Contains("colormask")||l.Contains("offsetfactor"))return "STENCIL & RENDERING PIPELINE";
if(l.Contains("cutoff")||l.Contains("light")||l.Contains("unlit")||l.Contains("alphaboost")||l.Contains("backfacecolor")||l.Contains("flipnormal")||l.Contains("precolor"))return "BASE & LIGHTING";
return "OTHER / INTERNAL";
}
string TexDetails(Material m,string n){
var tx=m.GetTexture(n);if(!tx)return "None";
string path=AssetDatabase.GetAssetPath(tx);
var imp=AssetImporter.GetAtPath(path) as TextureImporter;
string cs=imp!=null?(imp.sRGBTexture?"sRGB":"Linear"):(tx.isDataSRGB?"sRGB":"Linear");
string uv=m.HasProperty(n+"_UV")?$"{m.GetFloat(n+"_UV")}":m.HasProperty(n+"_UVMode")?$"{m.GetFloat(n+"_UVMode")}":m.HasProperty(n+"_Slot1")?$"Slot1:{m.GetVector(n+"_Slot1")}":"UV0";
string ch=m.HasProperty(n+"_Channel")?$" | Ch:{m.GetVector(n+"_Channel")}":m.HasProperty(n+"Channel")?$" | Ch:{m.GetFloat(n+"Channel")}":"";
var sc=m.GetTextureScale(n);var of=m.GetTextureOffset(n);
string st=(sc!=Vector2.one||of!=Vector2.zero)?$" | Tiling:{sc} Off:{of}":"";
string pStr=showTexPaths?$" [{path}]":"";
return $"{tx.name} ({tx.width}x{tx.height}, {cs}, UV:{uv}{ch}{st}){pStr}";
}
string Val(Material m,string n,ShaderPropertyType t)=>t==ShaderPropertyType.Texture?TexDetails(m,n):t==ShaderPropertyType.Color?$"{m.GetColor(n).ToString("F3")} (Hex:#{ColorUtility.ToHtmlStringRGBA(m.GetColor(n))})":t==ShaderPropertyType.Vector?m.GetVector(n).ToString("F3"):t==ShaderPropertyType.Int?m.GetInt(n).ToString():m.GetFloat(n).ToString("F4");
string Clean(string s)=>string.Join("_",s.Split(Path.GetInvalidFileNameChars())).Replace('/','_');
}



























using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class ShaderAIStateExporter
{
    [Serializable] public class PropInfo { public string label, activeProp, value, poiyomi, lilToon, hibiki; }
    [Serializable] public class TexInfo { public string prop, name, resolution, colorSpace, uv, vram, path; }
    [Serializable] public class MatState { public string name, path, shader, totalVram; public int renderQueue; public List<string> enabledKeywords, criticalErrors, warnings, compatibleFeatures; public List<TexInfo> textures; public List<PropInfo> semanticMap; }
    [Serializable] public class ToolState { public string tool = "Keegan's Shader Tools", generatedAt; public int materialCount, criticalCount, warningCount; public List<MatState> materials; }

        public static string RegisterAllProviders()
    {
        string py = Path.Combine(Application.dataPath, "Shader Helper/Settings/shader_tools_mcp.py").Replace("\\", "/");
        string root = Directory.GetParent(Application.dataPath).FullName;
        string agentsSrc = Path.Combine(Application.dataPath, "Shader Helper/AGENTS.md");
        string entry = $"{{\"command\":\"python\",\"args\":[\"{py}\"]}}";
        var done = new List<string>();

        void MergeMcpJson(string file, string rootKey, string label)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string txt = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
                if (string.IsNullOrEmpty(txt) || txt == "{}") txt = $"{{\n  \"{rootKey}\": {{\n    \"keegans-shader-tools\": {entry}\n  }}\n}}";
                else if (!txt.Contains("\"keegans-shader-tools\""))
                {
                    int kIdx = txt.IndexOf($"\"{rootKey}\"");
                    if (kIdx >= 0)
                    {
                        int brace = txt.IndexOf('{', kIdx);
                        if (brace >= 0) txt = txt.Insert(brace + 1, $"\n    \"keegans-shader-tools\": {entry},");
                    }
                    else
                    {
                        int lastBrace = txt.LastIndexOf('}');
                        if (lastBrace > 0) txt = txt.Insert(lastBrace, $",\n  \"{rootKey}\": {{\n    \"keegans-shader-tools\": {entry}\n  }}\n");
                    }
                }
                File.WriteAllText(file, txt);
                done.Add(label);
            }
            catch {}
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

                MergeMcpJson(Path.Combine(appData, "Claude/claude_desktop_config.json"), "mcpServers", "Claude Desktop");
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (Directory.Exists(Path.Combine(localApp, "Packages")))
            foreach (var dir in Directory.GetDirectories(Path.Combine(localApp, "Packages"), "*Claude*"))
                MergeMcpJson(Path.Combine(dir, "LocalCache/Roaming/Claude/claude_desktop_config.json"), "mcpServers", "Claude Desktop (Store)");
        MergeMcpJson(Path.Combine(root, ".mcp.json"), "mcpServers", "Claude Code");
        MergeMcpJson(Path.Combine(root, ".cursor/mcp.json"), "mcpServers", "Cursor (Project)");
        MergeMcpJson(Path.Combine(userHome, ".cursor/mcp.json"), "mcpServers", "Cursor (Global)");
        MergeMcpJson(Path.Combine(userHome, ".codeium/windsurf/mcp_config.json"), "mcpServers", "Windsurf");
        MergeMcpJson(Path.Combine(root, ".vscode/mcp.json"), "servers", "VS Code / Copilot");

        if (File.Exists(agentsSrc))
        {
            File.Copy(agentsSrc, Path.Combine(root, "CLAUDE.md"), true);
            File.Copy(agentsSrc, Path.Combine(root, ".cursorrules"), true);
            Directory.CreateDirectory(Path.Combine(root, ".github"));
            File.Copy(agentsSrc, Path.Combine(root, ".github/copilot-instructions.md"), true);
            done.Add("Workspace Rules (CLAUDE.md / .cursorrules / Copilot)");
        }
        return "Auto-Registered: " + string.Join(", ", done);
    }
    public static string WriteState(List<Material> mats, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var state = new ToolState { generatedAt = DateTime.Now.ToString("o"), materialCount = mats.Count, materials = new List<MatState>() };

        foreach (var m in mats)
        {
            if (!m) continue;
            var ms = new MatState
            {
                name = m.name, path = AssetDatabase.GetAssetPath(m), shader = m.shader.name, renderQueue = m.renderQueue,
                enabledKeywords = m.enabledKeywords.Select(k => k.name).OrderBy(x => x).ToList(),
                criticalErrors = new List<string>(), warnings = new List<string>(), compatibleFeatures = new List<string>(),
                textures = new List<TexInfo>(), semanticMap = new List<PropInfo>()
            };

            long totalBytes = 0;
            string sh = m.shader.name.ToLower();
            bool isPoi = sh.Contains("poiyomi"), isLil = sh.Contains("liltoon"), isHib = sh.Contains("hibiki");
            var kws = new HashSet<string>(ms.enabledKeywords);

            if (isHib)
            {
                if (m.HasProperty("_HibikiInitialised") && m.GetFloat("_HibikiInitialised") < 0.5f)
                    ms.criticalErrors.Add("_HibikiInitialised is 0; open material in Hibiki Inspector.");
                for (int i = 0; i < m.shader.GetPropertyCount(); i++)
                {
                    string pn = m.shader.GetPropertyName(i);
                    if (pn.StartsWith("_") && pn.EndsWith("On") && m.shader.GetPropertyType(i) != ShaderPropertyType.Texture && m.GetFloat(pn) > 0.5f)
                    {
                        string lo = "HIBIKI_LEFT_OUT_" + pn.Substring(1);
                        if (kws.Contains(lo)) ms.criticalErrors.Add($"{pn} is ON (1.0) but '{lo}' stripped it from the compiled variant.");
                    }
                }
            }
            if (isPoi && sh.StartsWith("hidden/locked/"))
                ms.warnings.Add("Locked Poiyomi shader; keywords baked into static #defines.");

            for (int i = 0; i < m.shader.GetPropertyCount(); i++)
            {
                if (m.shader.GetPropertyType(i) != ShaderPropertyType.Texture) continue;
                string pn = m.shader.GetPropertyName(i);
                var tx = m.GetTexture(pn);
                if (!tx) continue;
                string tPath = AssetDatabase.GetAssetPath(tx);
                var imp = AssetImporter.GetAtPath(tPath) as TextureImporter;
                string cs = imp != null ? (imp.sRGBTexture ? "sRGB" : "Linear") : (tx.isDataSRGB ? "sRGB" : "Linear");
                string uv = m.HasProperty(pn + "_Slot0") ? $"UV{(int)m.GetVector(pn + "_Slot0").x}" : m.HasProperty(pn + "_UV") ? $"UV{(int)m.GetFloat(pn + "_UV")}" : "UV0";
                long b = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tx);
                totalBytes += b;
                ms.textures.Add(new TexInfo { prop = pn, name = tx.name, resolution = $"{tx.width}x{tx.height}", colorSpace = cs, uv = uv, vram = $"{b / 1048576f:F2} MB", path = tPath });
                if ((pn.ToLower().Contains("mask") || pn.ToLower().Contains("bump") || pn.ToLower().Contains("normal")) && cs == "sRGB")
{
    string prefix = System.Text.RegularExpressions.Regex.Replace(pn, "(MaskTex|Mask|Map|Tex)$", "");
    bool layerOff = (m.HasProperty(prefix + "On") && m.GetFloat(prefix + "On") <= 0.5f) || (m.HasProperty("_Use" + prefix.TrimStart('_')) && m.GetFloat("_Use" + prefix.TrimStart('_')) <= 0.5f) || (m.HasProperty("_Enable" + prefix.TrimStart('_')) && m.GetFloat("_Enable" + prefix.TrimStart('_')) <= 0.5f);
    if (layerOff) ms.warnings.Add($"Untoggled mask '{tx.name}' on {pn} is sRGB (switch to Linear if enabled).");
    else ms.criticalErrors.Add($"Active mask/normal '{tx.name}' on {pn} is sRGB instead of Linear!");
}
            }
            ms.totalVram = $"{totalBytes / 1048576f:F2} MB";

            if (m.HasProperty("_MainTex") && m.HasProperty("_Color")) ms.compatibleFeatures.Add("Base Color & Main Texture (_MainTex, _Color)");
            if (m.HasProperty("_BumpMap") && m.HasProperty("_BumpScale")) ms.compatibleFeatures.Add("Normal Map & Scale (_BumpMap, _BumpScale)");
            if (m.HasProperty("_EmissionColor") && m.HasProperty("_EmissionMap")) ms.compatibleFeatures.Add("Primary Emission (_EmissionColor, _EmissionMap)");

            foreach (var e in ShaderNamespaceRegistry.Map)
            {
                string prop = ShaderNamespaceRegistry.ResolveSource(m, e);
                if (prop == "") continue;
                int idx = m.shader.FindPropertyIndex(prop);
                var t = m.shader.GetPropertyType(idx);
                string val = t == ShaderPropertyType.Texture ? (m.GetTexture(prop) ? m.GetTexture(prop).name : "None") :
                             t == ShaderPropertyType.Color ? m.GetColor(prop).ToString("F3") :
                             t == ShaderPropertyType.Vector ? m.GetVector(prop).ToString("F3") :
                             t == ShaderPropertyType.Int ? m.GetInt(prop).ToString() : m.GetFloat(prop).ToString("F4");
                ms.semanticMap.Add(new PropInfo { label = e.Label, activeProp = prop, value = val, poiyomi = e.Poiyomi, lilToon = e.LilToon, hibiki = e.Hibiki });
            }

            state.criticalCount += ms.criticalErrors.Count;
            state.warningCount += ms.warnings.Count;
            state.materials.Add(ms);
        }

        string file = Path.Combine(outDir, "ShaderTools_State.json");
        File.WriteAllText(file, JsonUtility.ToJson(state, true));
        return file;
    }
}






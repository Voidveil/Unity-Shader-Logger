# Keegan's Shader Tools — Architecture, Usage & AI Ruleset

## 1. Project Overview & File Structure
Location: `Assets/Shader Helper/`
- `Editor/ShaderLoggerWindow.cs`: Main Unity EditorWindow (`Tools > Keegan's Shader Tools > Open Shader Tools`). Contains 4 tabs: **Scanner & Export**, **Log Viewer**, **Material Converter**, and **Namespace Dictionary**.
- `Editor/ShaderNamespaceRegistry.cs`: Static registry & JSON persistence engine mapping equivalent properties across **Poiyomi**, **lilToon**, and **Hibiki**.
- `Editor/ShaderNamespaceDictionary.json`: Auto-generated JSON database storing user-customized 3-way shader mappings.
- `ScanOffline.ps1` & `Run_Offline_Scanner.bat`: Standalone PowerShell YAML parser for inspecting `.mat` files outside Unity.

## 2. Core Features & Tabs
1. **Scanner & Export:**
   - **Avatars / Prefabs & Target Materials:** Extracts unique materials from multiple avatars/prefabs or active scenes.
   - **Project Shader Scanner:** Finds `.shader` files in `Assets/` (or `Packages/`), lets users check specific shader assets, and either **Log Shader Definitions** (appends raw shader property schemas to the log) or **Import Gaps to Dictionary** (adds unmapped properties into `ShaderNamespaceRegistry` under the matching Poiyomi/lilToon/Hibiki column).
   - **Auto-Unlock Before Scan:** Uses reflection (`Thry.ShaderOptimizer` and `lilToon`) to unlock `Hidden/Locked/` materials non-destructively prior to scanning.
2. **Log Viewer:**
   - Virtualized scroll viewport (renders visible lines only to prevent GPU spikes).
   - Color coding: **Bold Red (`#FF4C4C`)** for critical keyword desyncs, leftover foreign keywords, and naming collisions; **Bold Green (`#51CF66`)** for compatible cross-shader features.
3. **Material Converter:**
   - Non-destructive cross-shader converter (`Poiyomi <-> lilToon <-> Hibiki`) that saves duplicates into `Assets/Converted_<TargetFamily>`.
   - **Debug Mode (Audit First):** Performs a dry-run check flagging missing target properties, unmapped masks, locked shaders, and 0-based vs. 1-based layer shifts in red with per-item approval checkboxes.
4. **Namespace Dictionary:**
   - Live 3-way editor with visual health indicators: **`[OK]` (Green)**, **`[GAP]` (Yellow)** for missing shader columns, and **`[CONF]` (Red)** for duplicate property collisions.

## 3. Strict Ruleset for Future AI Modifications
- **Read-Only Diagnostics by Default:** Never auto-modify or strip keywords/properties on user materials during scanning or viewing. File writes are only permitted when explicitly exporting logs/CSVs, saving `ShaderNamespaceDictionary.json`, or executing user-approved conversions in **Material Converter**.
- **Shader Indexing Rules:**
  - **Poiyomi:** Uses 0-based indexing for secondary layers (`_EmissionColor` = Layer 1, `_EmissionColor1` = Layer 2; `_Matcap` = Layer 1, `_Matcap2` = Layer 2).
  - **lilToon:** Uses ordinal suffixes (`_MainTex`, `_Main2ndTex`, `_Main3rdTex`; `_EmissionColor`, `_Emission2ndColor`).
  - **Hibiki:** Uses 1-based indexing (`_Matcap1On` = Layer 1, `_Matcap2On` = Layer 2; `_EmissionOn` = Layer 1, `_Emission2On` = Layer 2) and packs masks into `_PackedArray0..4` with `_Slot0..3` metadata.
- **UI & Performance Rules:**
  - Always use viewport virtualization (`GUILayoutUtility.GetRect` + visible index slicing) for large text logs in `OnGUI` to avoid GPU vertex buffer spikes.
  - Never nest `EditorGUILayout.BeginFoldoutHeaderGroup` around `EditorGUILayout.PropertyField` on lists (use `EditorGUILayout.Foldout` instead).
  - Keep PowerShell patch scripts concise and modular (split into <3KB chunks if needed) using `@' ... '@` here-strings to avoid quote escaping issues.

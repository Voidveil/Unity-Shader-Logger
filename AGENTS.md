# Keegan's Shader Tools — Universal AI Agent Instructions

## Workspace Data Contracts
All diagnostic outputs and shader mappings live in `Assets/Shader Helper/Editor/`:
1. `ShaderLogs/ShaderTools_State.json`: Auto-synced structured report generated on every log export or audit. Contains `materials`, `criticalErrors` (red), `warnings` (yellow), `compatibleFeatures` (green), `vramEstimate`, and `semanticProperties`.
2. `ShaderNamespaceDictionary.json`: Editable 3-way mapping database (`Poiyomi` <-> `LilToon` <-> `Hibiki`).
3. `ShaderLogs/Combined_Log.txt` & `ShaderLogs/CrossShader_Map.csv`: Human-readable and spreadsheet exports.

## Ruleset for AI Agents
- **Read-Only Material Safety:** Never modify `.mat` YAML files directly on disk. Always use `ShaderTools_State.json` for diagnostics and let the user approve changes in Unity's **Material Converter** tab.
- **Dictionary Edits:** You may read or append missing `[GAP]` mappings to `ShaderNamespaceDictionary.json` using the schema `{"Items": [{"Category": "...", "Label": "...", "Poiyomi": "...", "LilToon": "...", "Hibiki": "..."}]}`.
- **Shader Indexing Rules:**
  - **Poiyomi:** 0-based secondary layers (`_EmissionColor` = Layer 1, `_EmissionColor1` = Layer 2; `_Matcap` = Layer 1, `_Matcap2` = Layer 2).
  - **lilToon:** Ordinal suffixes (`_MainTex`, `_Main2ndTex`, `_Main3rdTex`; `_EmissionColor`, `_Emission2ndColor`).
  - **Hibiki:** 1-based layers (`_Matcap1On` = Layer 1, `_Matcap2On` = Layer 2; `_EmissionOn` = Layer 1, `_Emission2On` = Layer 2) and inverted stripping keywords (`HIBIKI_LEFT_OUT_<Feature>` enabled = feature stripped).

- **Never Force-Close Applications:** Never terminate, kill, or restart running user processes (Unity, Claude, IDEs, browsers) via scripts or commands.


- **Never Write to User Desktop:** Always output generated builds, archives, or temporary files inside the project directory or its parent folder—never on the user's Desktop.

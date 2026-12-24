# Keegan's Shader Tools

A comprehensive **Unity Editor Diagnostic, Cross-Shader Material Converter, and Namespace Dictionary Suite** designed for VRChat creators working across **Poiyomi**, **lilToon**, and **Hibiki** shaders.

---

## Key Features

### 1. Scanner & Export (`Scanner & Export` Tab)
- **Batch Target Queue:** Scan individual materials, scene renderers, or entire avatar/prefab hierarchies at once.
- **Project Shader Scanner:** Automatically discovers `.shader` assets across `Assets/` and `Packages/` (VPM), groups variants by shader family, and exports deduplicated schema logs or imports unmapped properties directly into the Namespace Dictionary.
- **Auto-Unlock Support:** Non-destructively unlocks `Hidden/Locked/` Poiyomi and lilToon materials prior to scanning.
- **Multi-Format Exports:** Generates detailed diagnostic `.txt` logs, cross-shader `CrossShader_Map.csv` spreadsheets, and structured `ShaderTools_State.json` reports (including texture resolution, `sRGB` vs. `Linear` color space, UV channel `UV0`–`UV3`, Hibiki `_PackedArray` slices, and runtime VRAM footprint in `MB`).

### 2. Virtualized Diagnostic Log Viewer (`Log Viewer` Tab)
- **High-Performance Viewport Rendering:** Renders visible lines only so multi-avatar logs scroll smoothly with zero GPU spikes.
- **3-Tier Color-Coded Severity:**
  - **Red (`[CRITICAL]`):** Active features with missing/stripped keywords (including Hibiki's inverted `HIBIKI_LEFT_OUT_*` stripping checks), active masks imported as `sRGB`, leftover foreign keywords, and render queue mismatches.
  - **Yellow (`[WARNING]`):** Untoggled/inactive layer advisories, locked shader notices, and 0-based vs. 1-based indexing notes.
  - **Green (`[COMPATIBLE]`):** Verified cross-shader property alignments.
- **Quick Triage:** Includes live keyword filtering, severity toggles, and a **Next Issue** jump button.

### 3. Cross-Shader Material Converter (`Material Converter` Tab)
- **Non-Destructive Conversion (`Poiyomi <-> lilToon <-> Hibiki`):** Duplicates source materials safely into `Assets/Converted_<TargetFamily>` without overwriting originals.
- **Target Avatar & Material List Modes:** Convert an entire avatar's materials in one batch or hand-pick specific materials with `+ / -`.
- **Two-Sided Assistive Mode & Debug Audit:**
  - **Pre-Conversion Audit:** Flags missing target properties, unmapped masks, and layer index shifts before creating assets.
  - **Side-by-Side Split View:** Displays the **ORIGINAL** material on the left and the live editable **TARGET** material on the right.
  - **Struggles Only Filter:** Highlights unmapped masks or misplaced mask textures in **red `[STRUGGLE]` cards** across both panes for fast manual adjustment.

### 4. Live Namespace Dictionary (`Namespace Dictionary` Tab)
- **3-Way Property Registry:** Live editable mapping table (`Poiyomi` <-> `lilToon` <-> `Hibiki`) saved to `Settings/ShaderNamespaceDictionary.json`.
- **Visual Health & Gap Audit:** Highlights complete 3-way rows (`[OK]` in green), missing shader gaps (`[GAP]` in yellow), and duplicate collisions (`[CONF]` in red), with one-click **Purge Noise** and **Scan Log for Mappings** tools.

### 5. Cross-Platform AI & MCP Integration (`Settings/`)
- **Zero-Dependency Local MCP Server (`Settings/shader_tools_mcp.py`):** Exposes `get_shader_diagnostics`, `query_namespace_dictionary`, and `add_dictionary_mapping` via standard `stdio` JSON-RPC.
- **One-Click Setup (`Integration & MCP Settings`):** Generates `Settings/keegans-shader-tools.mcpb`, `Settings/SKILL.md`, and `Settings/mcp_config.json`, or auto-registers workspace configs for **Claude Desktop**, **Claude Code**, **Cursor**, **Windsurf**, and **VS Code / Copilot**.

---

## Installation
1. Download or clone this repository and place the **`Shader Helper`** folder inside your Unity project's **`Assets/`** directory (`Assets/Shader Helper/`).
2. In Unity's top menu bar, open **Tools > Keegan's Shader Tools > Open Shader Tools**.

## Folder Structure
```text
Assets/Shader Helper/
├── AGENTS.md                        # Universal discovery rules for AI coding agents
├── README.md                        # Project documentation
├── Run_Offline_Scanner.bat          # Windows launcher for standalone YAML material scan
├── ScanOffline.ps1                  # PowerShell offline .mat YAML parser
├── Editor/
│   ├── ShaderLoggerWindow.cs        # Main 4-tab Unity EditorWindow UI & converter
│   ├── ShaderNamespaceRegistry.cs   # Cross-shader dictionary & JSON persistence
│   ├── ShaderAIStateExporter.cs     # Structured JSON report & MCP config builder
│   └── ShaderLogs/                  # Generated diagnostic logs, CSVs & JSON state
└── Settings/
    ├── ShaderNamespaceDictionary.json
    ├── shader_tools_mcp.py
    ├── keegans-shader-tools.mcpb
    ├── mcp_config.json
    ├── SKILL.md
    └── RULESET_AND_ARCHITECTURE.md
```





[![M8ven Score](https://m8ven.ai/badge/mcp/voidveil-unity-shader-logger-k6ymv6?v=e8ffeeac9c848250a18e75ba687e4707)](https://m8ven.ai/mcp/voidveil-unity-shader-logger-k6ymv6?s=readme)
[![M8ven Score](https://m8ven.ai/badge/mcp/voidveil/unity-shader-logger)](https://m8ven.ai/mcp/voidveil/unity-shader-logger?s=readme)

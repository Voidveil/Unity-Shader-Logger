# Unity Shader & Material Diagnostic Logger

An Editor diagnostic tool for Unity supporting **Poiyomi**, **lilToon**, and **Hibiki** shaders.

## Features
- **Multi-Avatar & Multi-Material Scanning:** Extract materials from multiple avatars/prefabs or active scenes.
- **Categorized Inspection:** Groups properties into official shader sections (Base Color, Normal Maps, MatCaps, Rim Light, Emission Layers, Outline, Stencil/Rendering).
- **Texture, UV & Color Space Diagnostics:** Logs resolution, sRGB/Linear color space, active UV channels, RGBA channel masks, and Hex color codes.
- **Cross-Shader Equivalence & Conflict Detection:** Highlights keyword desyncs, leftover shader keywords, and naming collisions in red, and compatible cross-shader features in green.
- **Virtualized Log Viewer & CSV Export:** Smooth, low-GPU in-editor log viewer with real-time filters plus side-by-side CSV export.

## Installation
Copy the \Shader Helper\ folder into your Unity project's \Assets/\ directory and open **Tools > Shader Helper > Shader Logger**.

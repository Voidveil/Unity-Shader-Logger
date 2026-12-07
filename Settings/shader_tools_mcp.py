import json, os, sys

BASE_DIR = os.environ.get("SHADER_TOOLS_DIR") or os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
STATE_PATH = os.path.join(BASE_DIR, "Editor", "ShaderLogs", "ShaderTools_State.json")
DICT_PATH = os.path.join(BASE_DIR, "Settings", "ShaderNamespaceDictionary.json")

def read_json(path, fallback):
    if not os.path.exists(path): return fallback
    with open(path, "r", encoding="utf-8") as f: return json.load(f)

def handle_tool(name, args):
    if name == "get_shader_diagnostics":
        data = read_json(STATE_PATH, {"error": "No ShaderTools_State.json found. Click Export Logs in Unity first."})
        mat_filter = (args.get("material") or "").lower()
        if mat_filter and "materials" in data:
            data["materials"] = [m for m in data["materials"] if mat_filter in m.get("name", "").lower()]
        return json.dumps(data, indent=2)
    if name == "query_namespace_dictionary":
        data = read_json(DICT_PATH, {"Items": []})
        q = (args.get("query") or "").lower()
        gaps_only = bool(args.get("gaps_only", False))
        items = data.get("Items", [])
        if q:
            items = [i for i in items if q in json.dumps(i).lower()]
        if gaps_only:
            items = [i for i in items if not i.get("Poiyomi") or not i.get("LilToon") or not i.get("Hibiki")]
        return json.dumps({"count": len(items), "Items": items}, indent=2)
    if name == "add_dictionary_mapping":
        data = read_json(DICT_PATH, {"Items": []})
        entry = {
            "Category": args.get("category", "OTHER / INTERNAL"),
            "Label": args.get("label", "New Feature"),
            "Poiyomi": args.get("poiyomi", ""),
            "LilToon": args.get("liltoon", ""),
            "Hibiki": args.get("hibiki", "")
        }
        data["Items"].append(entry)
        with open(DICT_PATH, "w", encoding="utf-8") as f: json.dump(data, f, indent=2)
        return f"Added mapping '{entry['Label']}' to ShaderNamespaceDictionary.json. Click Reload in Unity Dictionary tab."
    return f"Unknown tool: {name}"

TOOLS = [
    {"name": "get_shader_diagnostics", "description": "Read latest Unity shader diagnostic state (critical errors, warnings, VRAM, semantic properties).", "inputSchema": {"type": "object", "properties": {"material": {"type": "string"}}}},
    {"name": "query_namespace_dictionary", "description": "Search Poiyomi <-> lilToon <-> Hibiki property mappings or find missing gaps.", "inputSchema": {"type": "object", "properties": {"query": {"type": "string"}, "gaps_only": {"type": "boolean"}}}},
    {"name": "add_dictionary_mapping", "description": "Add a new 3-way shader property mapping to ShaderNamespaceDictionary.json.", "inputSchema": {"type": "object", "properties": {"category": {"type": "string"}, "label": {"type": "string"}, "poiyomi": {"type": "string"}, "liltoon": {"type": "string"}, "hibiki": {"type": "string"}}, "required": ["label"]}}
]

for line in sys.stdin:
    line = line.strip()
    if not line: continue
    req = json.loads(line)
    rid, method, params = req.get("id"), req.get("method"), req.get("params", {})
    if method == "initialize":
        res = {"protocolVersion": "2024-11-05", "capabilities": {"tools": {}}, "serverInfo": {"name": "keegans-shader-tools", "version": "1.0.0"}}
    elif method == "tools/list":
        res = {"tools": TOOLS}
    elif method == "tools/call":
        txt = handle_tool(params.get("name"), params.get("arguments", {}))
        res = {"content": [{"type": "text", "text": txt}]}
    else:
        if rid is None: continue
        res = {}
    sys.stdout.write(json.dumps({"jsonrpc": "2.0", "id": rid, "result": res}) + "\n")
    sys.stdout.flush()



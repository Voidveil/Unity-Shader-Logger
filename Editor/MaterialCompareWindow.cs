using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Put this file in Assets/Editor. Open with Tools > Material Compare.
public class MaterialCompareWindow : EditorWindow
{
    const string DictionaryPath = "Assets/Shader Helper/Editor/ShaderNamespaceDictionary.json";

    enum Status { Differs, NoMatch, Matched, Ignored }
    class Row { public string name, dest, label, section; public Status status; }

    [System.Serializable] class Entry { public string Category, Label, Poiyomi, LilToon, Hibiki; }
    [System.Serializable] class Dict { public Entry[] Items; }
    [System.Serializable] class Change { public string property, value; }
    [System.Serializable] class ChangeFile { public Change[] changes; }

    Material original, converted, originalDefaults;
    Renderer target;
    PreviewRenderUtility preview;
    readonly Dictionary<Renderer, Mesh> baked = new Dictionary<Renderer, Mesh>();
    GameObject sourceAvatar, targetAvatar;
    class Pair { public Material from; public Renderer renderer; public int slot; }
    List<Pair> pairs = new List<Pair>();
    int selected = -1;
    bool wholeAvatar = true;
    Vector2 pan;
    Vector2 orbit = new Vector2(180, 0), scroll;
    float zoom = 1f;
    string search = "";
    bool hideMatched, hideUnused, hideDefaults, hideFallbacks, hideIgnored, hideNoMatch, showPreview, showNames;
    float previewHeight;
    List<Row> rows = new List<Row>();
    int[] counts = new int[4];
    readonly HashSet<string> collapsed = new HashSet<string>();
    HashSet<string> ignored = new HashSet<string>();
    Shader ignoredFor;
    readonly Dictionary<string, string> map = new Dictionary<string, string>();
    readonly Dictionary<string, string> overrides = new Dictionary<string, string>();

    [MenuItem("Tools/Material Compare")]
    static void Open() => GetWindow<MaterialCompareWindow>("Material Compare");

    void OnEnable()
    {
        minSize = new Vector2(620, 400);
        hideMatched = Pref("hideMatched", true);
        hideUnused = Pref("hideUnused", true);
        hideDefaults = Pref("hideDefaults", true);
        hideFallbacks = Pref("hideFallbacks", true);
        hideIgnored = Pref("hideIgnored", true);
        hideNoMatch = Pref("hideNoMatch", false);
        showPreview = Pref("showPreview", true);
        showNames = Pref("showNames", false);
        previewHeight = EditorPrefs.GetFloat("MatCompare.previewHeight", 260);
        LoadDictionary();
    }

    static bool Pref(string key, bool fallback) => EditorPrefs.GetBool("MatCompare." + key, fallback);

    void OnDisable()
    {
        EditorPrefs.SetFloat("MatCompare.previewHeight", previewHeight);
        preview?.Cleanup();
        preview = null;
        foreach (var mesh in baked.Values) if (mesh) DestroyImmediate(mesh);
        baked.Clear();
        if (originalDefaults) DestroyImmediate(originalDefaults);
    }

    void LoadDictionary()
    {
        map.Clear();
        // Built-in matches, used even if the dictionary file does not have them yet.
        map["_ShadowColor"] = "_ShadeColor";
        map["_ShadowColorTex"] = "_ShadeMap";
        map["_ShadowBorder"] = "_ShadeBorder";
        map["_ShadowBlur"] = "_ShadeSoftness";
        map["_MonochromeLighting"] = "_LightMonochrome";
        map["_RimBlur"] = "_Rim1Softness";
        map["_Bump2ndMap"] = "_DetailNormalMap";
        map["_Bump2ndScale"] = "_DetailNormalScale";
        map["_Bump2ndScaleMask"] = "_DetailNormalTex";
        map["_MatCapMainStrength"] = "_Matcap1SurfaceColor";
        map["_AlphaMask"] = "_AlphaMap";
        map["_Emission2ndBlend"] = "_Emission2Strength";
        map["_Emission2ndBlendMask"] = "_Emission2MaskTex";
        map["_Emission2ndColor"] = "_Emission2Color";
        map["_Emission2ndMap"] = "_Emission2Map";
        map["_EmissionBlend"] = "_EmissionStrength";
        map["_EmissionBlendMask"] = "_EmissionMaskTex";
        map["_MatCap2ndBlendMask"] = "_Matcap2MaskTex";
        map["_MatCap2ndTex"] = "_Matcap2Tex";
        map["_MatCapBlendMask"] = "_Matcap1MaskTex";
        map["_MatCapColor"] = "_Matcap1Color";
        map["_MatCapTex"] = "_Matcap1Tex";
        map["_OutlineWidthMask"] = "_OutlineMaskTex";
        map["_RimBorder"] = "_Rim1Width";
        map["_RimColor"] = "_Rim1Color";
        map["_RimColorTex"] = "_Rim1MaskTex";
        map["_UseEmission"] = "_EmissionOn";
        map["_UseEmission2nd"] = "_Emission2On";
        map["_UseMatCap"] = "_Matcap1On";
        map["_UseMatCap2nd"] = "_Matcap2On";
        map["_UseRim"] = "_Rim1On";
        if (!File.Exists(DictionaryPath)) return;
        var dict = JsonUtility.FromJson<Dict>(File.ReadAllText(DictionaryPath));
        if (dict?.Items == null) return;
        foreach (var e in dict.Items)
        {
            if (string.IsNullOrEmpty(e.Hibiki)) continue;
            if (!string.IsNullOrEmpty(e.LilToon)) map[e.LilToon] = e.Hibiki;
            if (!string.IsNullOrEmpty(e.Poiyomi)) map[e.Poiyomi] = e.Hibiki;
        }
    }

    void OnGUI()
    {
        DrawAvatars();

        EditorGUIUtility.labelWidth = 110;
        original = (Material)EditorGUILayout.ObjectField("Original", original, typeof(Material), false);
        converted = (Material)EditorGUILayout.ObjectField("Hibiki", converted, typeof(Material), false);
        target = (Renderer)EditorGUILayout.ObjectField("Object in scene", target, typeof(Renderer), true);
        EditorGUIUtility.labelWidth = 0;

        if (!original || !converted)
        {
            EditorGUILayout.HelpBox("Pick both materials. Add the scene object to see them on your mesh.", MessageType.Info);
            return;
        }

        // Rebuild only during Layout so the controls stay in step while drawing.
        if (Event.current.type == EventType.Layout) BuildRows();

        DrawToolbar();
        if (showPreview && (target || WholeAvatar))
        {
            DrawPreviews();
            previewHeight = GUILayout.HorizontalSlider(previewHeight, 120, 600);
            GUILayout.Space(8);
        }
        DrawProperties();
    }

    void DrawToolbar()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            if (GUILayout.Button("Open inspectors", EditorStyles.toolbarButton))
            {
                EditorUtility.OpenPropertyEditor(original);
                EditorUtility.OpenPropertyEditor(converted);
            }
            if (GUILayout.Button("Export for Claude", EditorStyles.toolbarButton)) Export();
            if (GUILayout.Button("Load changes", EditorStyles.toolbarButton)) EditorApplication.delayCall += LoadChanges;
            GUILayout.FlexibleSpace();
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField, GUILayout.MinWidth(120));
            if (EditorGUILayout.DropdownButton(new GUIContent("Options"), FocusType.Passive, EditorStyles.toolbarDropDown))
                ShowOptions();
        }
        EditorGUILayout.LabelField(
            $"{counts[(int)Status.Differs]} differ    {counts[(int)Status.NoMatch]} no match    " +
            $"{counts[(int)Status.Matched]} matched    {counts[(int)Status.Ignored]} ignored    ({rows.Count} shown)",
            EditorStyles.centeredGreyMiniLabel);
    }

    void ShowOptions()
    {
        var menu = new GenericMenu();
        Option(menu, "Hide matched", hideMatched, v => hideMatched = v, "hideMatched");
        Option(menu, "Hide features that are off", hideUnused, v => hideUnused = v, "hideUnused");
        Option(menu, "Hide untouched defaults", hideDefaults, v => hideDefaults = v, "hideDefaults");
        Option(menu, "Hide fallback copies", hideFallbacks, v => hideFallbacks = v, "hideFallbacks");
        Option(menu, "Hide ignored", hideIgnored, v => hideIgnored = v, "hideIgnored");
        Option(menu, "Hide settings with no match", hideNoMatch, v => hideNoMatch = v, "hideNoMatch");
        menu.AddSeparator("");
        Option(menu, "Show preview", showPreview, v => showPreview = v, "showPreview");
        Option(menu, "Show property names", showNames, v => showNames = v, "showNames");
        menu.AddSeparator("");
        menu.AddItem(new GUIContent("Reload dictionary"), false, LoadDictionary);
        menu.AddItem(new GUIContent("Clear ignored list"), false, () => { ignored.Clear(); SaveIgnored(); Repaint(); });
        menu.ShowAsContext();
    }

    void Option(GenericMenu menu, string label, bool current, System.Action<bool> set, string key)
    {
        menu.AddItem(new GUIContent(label), current, () =>
        {
            set(!current);
            EditorPrefs.SetBool("MatCompare." + key, !current);
            Repaint();
        });
    }

    // ---------- Avatars ----------

    static bool IsHibiki(Material m) => m && m.shader.name.StartsWith("Hibiki");

    static Material FindHibiki(Material from)
    {
        var folder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(from));
        Material fallback = null;
        foreach (var guid in AssetDatabase.FindAssets($"{from.name} t:Material"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!IsHibiki(m) || (m.name != from.name && m.name != from.name + "_Toon")) continue;
            // Prefer the one saved next to the original.
            if (Path.GetDirectoryName(path) == folder) return m;
            fallback = m;
        }
        return fallback;
    }

    // The renderer on the target avatar in the same place as one on the source avatar.
    Renderer Counterpart(Renderer source)
    {
        if (!targetAvatar || !source) return null;
        var path = AnimationUtility.CalculateTransformPath(source.transform, sourceAvatar.transform);
        var found = path.Length == 0 ? targetAvatar.transform : targetAvatar.transform.Find(path);
        var renderer = found ? found.GetComponent<Renderer>() : null;
        if (renderer) return renderer;
        return targetAvatar.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == source.name);
    }

    Material OnTarget(Pair pair)
    {
        var renderer = Counterpart(pair.renderer);
        if (!renderer) return null;
        var materials = renderer.sharedMaterials;
        return pair.slot < materials.Length ? materials[pair.slot] : null;
    }

    void BuildPairs()
    {
        pairs = new List<Pair>();
        selected = -1;
        if (!sourceAvatar) return;
        var seen = new HashSet<Material>();
        foreach (var renderer in sourceAvatar.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] && seen.Add(materials[i]))
                    pairs.Add(new Pair { from = materials[i], renderer = renderer, slot = i });
        }
    }

    void Select(int index)
    {
        if (index < 0 || index >= pairs.Count) return;
        selected = index;
        var pair = pairs[index];
        original = pair.from;
        target = pair.renderer;
        var current = OnTarget(pair);
        converted = IsHibiki(current) ? current : FindHibiki(pair.from);
        overrides.Clear();
    }

    void DrawAvatars()
    {
        EditorGUIUtility.labelWidth = 110;
        EditorGUI.BeginChangeCheck();
        sourceAvatar = (GameObject)EditorGUILayout.ObjectField("Source avatar", sourceAvatar, typeof(GameObject), true);
        if (EditorGUI.EndChangeCheck()) EditorApplication.delayCall += () => { BuildPairs(); Select(0); Repaint(); };
        targetAvatar = (GameObject)EditorGUILayout.ObjectField("Target avatar", targetAvatar, typeof(GameObject), true);
        EditorGUIUtility.labelWidth = 0;
        if (!sourceAvatar) return;

        using (new EditorGUILayout.HorizontalScope())
        {
            if (!targetAvatar && GUILayout.Button("Make a test copy as target")) EditorApplication.delayCall += MakeCopy;
            if (targetAvatar && GUILayout.Button("Put Hibiki materials on target")) EditorApplication.delayCall += FillTarget;
            if (GUILayout.Button("Rescan", GUILayout.Width(70))) EditorApplication.delayCall += () => { BuildPairs(); Select(0); Repaint(); };
        }

        if (pairs.Count == 0) return;
        var names = pairs.Select((x, i) =>
            $"{i + 1}. {(x.from ? x.from.name : "missing")}  ({(IsHibiki(OnTarget(x)) ? "on target" : "not on target")})").ToArray();
        EditorGUI.BeginChangeCheck();
        int choice = EditorGUILayout.Popup("Material", selected, names);
        if (EditorGUI.EndChangeCheck()) EditorApplication.delayCall += () => { Select(choice); Repaint(); };
    }

    void MakeCopy()
    {
        if (!sourceAvatar) return;
        targetAvatar = Instantiate(sourceAvatar, sourceAvatar.transform.parent);
        targetAvatar.name = sourceAvatar.name + " (Hibiki test)";
        targetAvatar.transform.position += Vector3.right * 1.5f;
        Undo.RegisterCreatedObjectUndo(targetAvatar, "Create test avatar");
        Repaint();
    }

    void FillTarget()
    {
        if (!sourceAvatar || !targetAvatar || targetAvatar == sourceAvatar)
        {
            EditorUtility.DisplayDialog("Material Compare", "Pick a target avatar that is different from the source.", "OK");
            return;
        }
        // Match by material, not by object path, so avatar variants with
        // different hierarchies still get every slot filled.
        var found = new Dictionary<Material, Material>();
        var missing = new SortedSet<string>();
        int slots = 0, already = 0;
        foreach (var renderer in targetAvatar.GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var current = materials[i];
                if (!current) continue;
                if (IsHibiki(current)) { already++; continue; }
                if (!found.TryGetValue(current, out var hibiki)) found[current] = hibiki = FindHibiki(current);
                if (hibiki) { materials[i] = hibiki; changed = true; slots++; }
                else missing.Add(current.name);
            }
            if (!changed) continue;
            Undo.RecordObject(renderer, "Assign Hibiki materials");
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        var message = $"Assigned {slots} material slots. {already} were already Hibiki.";
        if (missing.Count > 0) message += "\n\nStill need converting:\n" + string.Join("\n", missing);
        EditorUtility.DisplayDialog("Material Compare", message, "OK");
        Repaint();
    }

    // ---------- Visual comparison ----------

    bool WholeAvatar => wholeAvatar && sourceAvatar && targetAvatar;

    Mesh MeshOf(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skinned)
        {
            if (!skinned.sharedMesh) return null;
            if (!baked.TryGetValue(renderer, out var mesh) || !mesh)
                baked[renderer] = mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            skinned.BakeMesh(mesh, true);
            return mesh;
        }
        var filter = renderer.GetComponent<MeshFilter>();
        return filter ? filter.sharedMesh : null;
    }

    static Transform RootOf(GameObject avatar, Renderer single) => avatar ? avatar.transform : single.transform.root;

    // Both sides are framed from the source, so they line up.
    Bounds Frame()
    {
        var list = WholeAvatar
            ? sourceAvatar.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray()
            : new[] { target };
        var root = RootOf(WholeAvatar ? sourceAvatar : null, target);
        var toRoot = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
        var bounds = new Bounds();
        for (int i = 0; i < list.Length; i++)
        {
            var b = new Bounds(toRoot.MultiplyPoint3x4(list[i].bounds.center), list[i].bounds.size);
            if (i == 0) bounds = b; else bounds.Encapsulate(b);
        }
        return bounds;
    }

    void DrawPreviews()
    {
        if (sourceAvatar && targetAvatar && target)
            wholeAvatar = GUILayout.Toggle(wholeAvatar, "Show whole avatar");
        var area = GUILayoutUtility.GetRect(100, previewHeight, GUILayout.ExpandWidth(true));
        if (!target && !WholeAvatar) return;

        var e = Event.current;
        if (area.Contains(e.mousePosition))
        {
            if (e.type == EventType.MouseDrag)
            {
                if (e.button == 0) orbit += e.delta * 0.5f;
                else pan += new Vector2(e.delta.x, -e.delta.y) * 0.003f * zoom;
                e.Use(); Repaint();
            }
            if (e.type == EventType.ScrollWheel) { zoom = Mathf.Clamp(zoom * (1 + e.delta.y * 0.03f), 0.05f, 3f); e.Use(); Repaint(); }
        }
        if (e.type != EventType.Repaint) return;

        var left = new Rect(area.x, area.y, area.width / 2 - 2, area.height);
        var right = new Rect(left.xMax + 4, area.y, left.width, area.height);
        Draw(left, false);
        Draw(right, true);
        GUI.Label(new Rect(left.x + 4, left.y + 4, 200, 20), "Original", EditorStyles.whiteBoldLabel);
        GUI.Label(new Rect(right.x + 4, right.y + 4, 200, 20), "Hibiki", EditorStyles.whiteBoldLabel);
    }

    void Draw(Rect rect, bool useConverted)
    {
        var bounds = Frame();
        Setup(bounds);
        preview.BeginPreview(rect, GUIStyle.none);
        Submit(bounds, useConverted);
        preview.camera.Render();
        GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill, false);
    }

    void Setup(Bounds bounds)
    {
        if (preview == null) preview = new PreviewRenderUtility();
        float size = Mathf.Max(bounds.extents.magnitude, 0.01f);
        var cam = preview.camera;
        cam.fieldOfView = 30;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 1000;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.2f, 0.2f, 0.2f);
        cam.transform.position = new Vector3(-pan.x * size, -pan.y * size, -size * 4 * zoom);
        cam.transform.rotation = Quaternion.identity;
        preview.lights[0].intensity = 1;
        preview.lights[0].transform.rotation = Quaternion.Euler(40, -30, 0);
        preview.lights[1].intensity = 0;
        preview.ambientColor = new Color(0.3f, 0.3f, 0.3f);
    }

    void Submit(Bounds bounds, bool useConverted)
    {
        var avatar = WholeAvatar ? (useConverted ? targetAvatar : sourceAvatar) : null;
        var list = avatar
            ? avatar.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray()
            : new[] { target };
        var root = RootOf(avatar, target);
        var toRoot = Matrix4x4.TRS(root.position, root.rotation, Vector3.one).inverse;
        var turn = Quaternion.Euler(-orbit.y, -orbit.x + 180, 0);
        var view = Matrix4x4.Rotate(turn) * Matrix4x4.Translate(-bounds.center) * toRoot;

        foreach (var renderer in list)
        {
            var mesh = MeshOf(renderer);
            if (!mesh) continue;
            var world = renderer is SkinnedMeshRenderer
                ? Matrix4x4.TRS(renderer.transform.position, renderer.transform.rotation, Vector3.one)
                : renderer.transform.localToWorldMatrix;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
            {
                var m = materials[i];
                // With a single object, swap only the slot being compared.
                if (!avatar && (m == original || m == converted)) m = useConverted ? converted : original;
                if (m) preview.DrawMesh(mesh, view * world, m, i);
            }
        }
    }

    // ---------- Property comparison and copying ----------

    static string Group(ShaderPropertyType t) =>
        t == ShaderPropertyType.Range || t == ShaderPropertyType.Float || t == ShaderPropertyType.Int ? "number"
        : t == ShaderPropertyType.Texture ? "texture" : "vector";

    static ShaderPropertyType TypeOf(Material m, string name) =>
        m.shader.GetPropertyType(m.shader.FindPropertyIndex(name));

    static bool Has(Material m, string name) => !string.IsNullOrEmpty(name) && m.shader.FindPropertyIndex(name) >= 0;

    static string Read(Material m, string name)
    {
        var inv = CultureInfo.InvariantCulture;
        switch (TypeOf(m, name))
        {
            case ShaderPropertyType.Texture:
                var tex = m.GetTexture(name);
                return tex ? AssetDatabase.GetAssetPath(tex) : "None";
            case ShaderPropertyType.Color:
                var c = m.GetColor(name);
                return string.Format(inv, "{0},{1},{2},{3}", c.r, c.g, c.b, c.a);
            case ShaderPropertyType.Vector:
                var v = m.GetVector(name);
                return string.Format(inv, "{0},{1},{2},{3}", v.x, v.y, v.z, v.w);
            case ShaderPropertyType.Int:
                return m.GetInteger(name).ToString(inv);
            default:
                return m.GetFloat(name).ToString(inv);
        }
    }

    static bool Write(Material m, string name, string value)
    {
        var inv = CultureInfo.InvariantCulture;
        var type = TypeOf(m, name);
        if (type == ShaderPropertyType.Texture)
        {
            var tex = value == "None" ? null : AssetDatabase.LoadAssetAtPath<Texture>(value);
            if (value != "None" && !tex) return false;
            m.SetTexture(name, tex);
        }
        else if (Group(type) == "vector")
        {
            var p = value.Split(',');
            if (p.Length != 4) return false;
            var f = new float[4];
            for (int i = 0; i < 4; i++)
                if (!float.TryParse(p[i], NumberStyles.Float, inv, out f[i])) return false;
            if (type == ShaderPropertyType.Color) m.SetColor(name, new Color(f[0], f[1], f[2], f[3]));
            else m.SetVector(name, new Vector4(f[0], f[1], f[2], f[3]));
        }
        else
        {
            if (!float.TryParse(value, NumberStyles.Float, inv, out var number)) return false;
            if (type == ShaderPropertyType.Int) m.SetInteger(name, Mathf.RoundToInt(number));
            else m.SetFloat(name, number);
        }
        return true;
    }

    string TargetName(string source)
    {
        if (overrides.TryGetValue(source, out var chosen)) return chosen;
        if (map.TryGetValue(source, out var mapped)) return mapped;
        return Has(converted, source) ? source : "";
    }

    static string Label(Shader shader, int i)
    {
        // lilToon labels are translation keys such as "sColor".
        var label = shader.GetPropertyDescription(i);
        return label.Length > 1 && label[0] == 's' && char.IsUpper(label[1]) ? label.Substring(1) : label;
    }

    static object ValueField(Material m, string name)
    {
        var type = TypeOf(m, name);
        if (type == ShaderPropertyType.Texture)
            return EditorGUILayout.ObjectField("Value", m.GetTexture(name), typeof(Texture), false, GUILayout.Height(18));
        if (type == ShaderPropertyType.Color)
            return EditorGUILayout.ColorField(new GUIContent("Value"), m.GetColor(name), true, true, true);
        if (type == ShaderPropertyType.Vector)
        {
            Vector4 v = m.GetVector(name);
            return EditorGUILayout.Vector4Field(GUIContent.none, v);
        }
        if (type == ShaderPropertyType.Int)
            return EditorGUILayout.IntField("Value", m.GetInteger(name));
        return EditorGUILayout.FloatField("Value", m.GetFloat(name));
    }

    void EditValue(string dest)
    {
        EditorGUI.BeginChangeCheck();
        var value = ValueField(converted, dest);
        if (!EditorGUI.EndChangeCheck()) return;

        var type = TypeOf(converted, dest);
        Undo.RecordObject(converted, "Edit material setting");
        if (type == ShaderPropertyType.Texture) converted.SetTexture(dest, (Texture)value);
        else if (type == ShaderPropertyType.Color) converted.SetColor(dest, (Color)value);
        else if (type == ShaderPropertyType.Vector) converted.SetVector(dest, (Vector4)value);
        else if (type == ShaderPropertyType.Int) converted.SetInteger(dest, (int)value);
        else converted.SetFloat(dest, (float)value);
        EditorUtility.SetDirty(converted);
    }

    // ---------- Row list ----------

    static string Section(string n)
    {
        if (n.StartsWith("_Outline")) return "Outline";
        if (n.StartsWith("_Shadow")) return "Shadows";
        if (n.StartsWith("_Rim")) return "Rim light";
        if (n.StartsWith("_MatCap")) return "MatCap";
        if (n.StartsWith("_Emission")) return "Emission";
        if (n.StartsWith("_Glitter")) return "Glitter";
        if (n.StartsWith("_Bump")) return "Normal maps";
        if (n.StartsWith("_Main2nd") || n.StartsWith("_Main3rd") || n.StartsWith("_Color2nd") || n.StartsWith("_Color3rd"))
            return "Color layers";
        return "Main and other";
    }

    // True when lilToon has the feature this setting belongs to switched off.
    bool FeatureOff(string n)
    {
        if (n.StartsWith("_Outline"))
            return original.shader.name.Contains("lil") && !original.shader.name.Contains("Outline");

        string[,] features =
        {
            { "_Shadow", "_UseShadow" }, { "_RimShade", "_UseRimShade" }, { "_Rim", "_UseRim" },
            { "_MatCap2nd", "_UseMatCap2nd" }, { "_MatCap", "_UseMatCap" },
            { "_Emission2nd", "_UseEmission2nd" }, { "_Emission", "_UseEmission" },
            { "_Glitter", "_UseGlitter" }, { "_Bump2nd", "_UseBump2ndMap" }, { "_Bump", "_UseBumpMap" },
            { "_Main2nd", "_UseMain2ndTex" }, { "_Color2nd", "_UseMain2ndTex" },
            { "_Main3rd", "_UseMain3rdTex" }, { "_Color3rd", "_UseMain3rdTex" }
        };
        for (int i = 0; i < features.GetLength(0); i++)
            if (n.StartsWith(features[i, 0]))
                return Has(original, features[i, 1]) && original.GetFloat(features[i, 1]) == 0;
        return false;
    }

    static bool Same(string a, string b)
    {
        if (a == b) return true;
        var x = a.Split(',');
        var y = b.Split(',');
        if (x.Length != y.Length) return false;
        for (int i = 0; i < x.Length; i++)
        {
            if (!float.TryParse(x[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) return false;
            if (!float.TryParse(y[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var g)) return false;
            if (Mathf.Abs(f - g) > 0.002f) return false;
        }
        return true;
    }

    Status StatusOf(string name, string dest)
    {
        if (ignored.Contains(name)) return Status.Ignored;
        if (!Has(converted, dest)) return Status.NoMatch;
        if (!Same(Read(original, name), Read(converted, dest))) return Status.Differs;
        if (TypeOf(original, name) == ShaderPropertyType.Texture && original.GetTexture(name) &&
            (original.GetTextureScale(name) != converted.GetTextureScale(dest) ||
             original.GetTextureOffset(name) != converted.GetTextureOffset(dest)))
            return Status.Differs;
        return Status.Matched;
    }

    string IgnoreKey => "MatCompare.ignored." + original.shader.name;

    void SaveIgnored()
    {
        if (original) EditorPrefs.SetString(IgnoreKey, string.Join("|", ignored));
    }

    bool IsDefault(string name)
    {
        if (!originalDefaults || originalDefaults.shader != original.shader)
        {
            if (originalDefaults) DestroyImmediate(originalDefaults);
            originalDefaults = new Material(original.shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        return Read(original, name) == Read(originalDefaults, name);
    }

    void BuildRows()
    {
        var shader = original.shader;
        if (ignoredFor != shader)
        {
            ignoredFor = shader;
            ignored = new HashSet<string>(EditorPrefs.GetString(IgnoreKey, "").Split('|').Where(x => x.Length > 0));
        }

        rows = new List<Row>();
        counts = new int[4];
        for (int i = 0; i < shader.GetPropertyCount(); i++)
        {
            var name = shader.GetPropertyName(i);
            var label = Label(shader, i);
            if (search.Length > 0 && (name + " " + label).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (hideFallbacks && (name == "_BaseColor" || name == "_BaseMap" || name == "_BaseColorMap")) continue;
            if (hideUnused && FeatureOff(name)) continue;
            if (hideDefaults && IsDefault(name)) continue;

            var dest = TargetName(name);
            var status = StatusOf(name, dest);
            counts[(int)status]++;
            if (hideMatched && status == Status.Matched) continue;
            if (hideIgnored && status == Status.Ignored) continue;
            if (hideNoMatch && status == Status.NoMatch) continue;
            rows.Add(new Row { name = name, dest = dest, label = label, section = Section(name), status = status });
        }
    }

    // ---------- Joined inspector ----------

    static Color StatusColor(Status s) =>
        s == Status.Differs ? new Color(1f, 0.65f, 0.1f)
        : s == Status.NoMatch ? new Color(0.9f, 0.3f, 0.3f)
        : s == Status.Matched ? new Color(0.3f, 0.8f, 0.4f)
        : Color.gray;

    void DrawProperties()
    {
        float half = (position.width - 90) / 2;
        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Label($"Original: {original.shader.name}", EditorStyles.boldLabel, GUILayout.Width(half + 50));
            GUILayout.Label($"Converted: {converted.shader.name}", EditorStyles.boldLabel);
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        if (rows.Count == 0)
            EditorGUILayout.HelpBox("Nothing left to show with the current options.", MessageType.Info);

        foreach (var section in rows.GroupBy(r => r.section))
        {
            bool open = !collapsed.Contains(section.Key);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                bool now = EditorGUILayout.Foldout(open, $"{section.Key}  ({section.Count()})", true);
                if (now != open) { if (now) collapsed.Remove(section.Key); else collapsed.Add(section.Key); }
                if (GUILayout.Button("Copy all differing", EditorStyles.toolbarButton, GUILayout.Width(120)))
                {
                    var list = section.Where(r => r.status == Status.Differs).ToList();
                    var title = section.Key;
                    EditorApplication.delayCall += () => CopyMany(title, list);
                }
            }
            if (!open) continue;
            foreach (var row in section) DrawRow(row, half);
        }
        EditorGUILayout.EndScrollView();
    }

    void DrawRow(Row row, float half)
    {
        if (!Has(original, row.name)) return; // material was just swapped
        var dest = TargetName(row.name);
        bool exists = Has(converted, dest);
        EditorGUIUtility.labelWidth = 50;
        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            var strip = GUILayoutUtility.GetRect(4, 38, GUILayout.Width(4));
            EditorGUI.DrawRect(strip, StatusColor(row.status));

            using (new EditorGUILayout.VerticalScope(GUILayout.Width(half)))
            {
                var title = showNames ? $"{row.label}  ({row.name})" : row.label;
                EditorGUILayout.LabelField(new GUIContent(title, row.name), EditorStyles.boldLabel, GUILayout.Width(half));
                using (new EditorGUI.DisabledScope(true)) ValueField(original, row.name);
            }

            using (new EditorGUILayout.VerticalScope(GUILayout.Width(36)))
            {
                using (new EditorGUI.DisabledScope(!Compatible(row.name, dest)))
                    if (GUILayout.Button(new GUIContent("\u2192", "Copy to Hibiki"), GUILayout.Width(36))) Copy(row.name, dest);
                bool isIgnored = ignored.Contains(row.name);
                if (GUILayout.Button(new GUIContent(isIgnored ? "+" : "\u00d7", isIgnored ? "Stop ignoring" : "Ignore this setting"), GUILayout.Width(36)))
                {
                    if (isIgnored) ignored.Remove(row.name); else ignored.Add(row.name);
                    SaveIgnored();
                }
            }

            using (new EditorGUILayout.VerticalScope())
            {
                EditorGUI.BeginChangeCheck();
                var typed = EditorGUILayout.DelayedTextField("Setting", dest);
                if (EditorGUI.EndChangeCheck()) overrides[row.name] = typed.Trim();
                if (exists) EditValue(dest);
                else EditorGUILayout.LabelField("Value", "no matching setting");
            }
        }
        EditorGUIUtility.labelWidth = 0;
    }

    bool Compatible(string source, string dest) =>
        Has(converted, dest) && Group(TypeOf(original, source)) == Group(TypeOf(converted, dest));

    void CopyMany(string title, List<Row> list)
    {
        var usable = list.Where(r => Compatible(r.name, r.dest)).ToList();
        if (usable.Count == 0) return;
        var names = string.Join("\n", usable.Take(30).Select(r => $"{r.label} -> {r.dest}"));
        if (usable.Count > 30) names += $"\n...and {usable.Count - 30} more";
        if (!EditorUtility.DisplayDialog($"Copy {usable.Count} settings in {title}?", names, "Copy", "Cancel")) return;
        foreach (var r in usable) Copy(r.name, r.dest);
        Repaint();
    }

    void Copy(string source, string dest)
    {
        Undo.RecordObject(converted, "Copy material setting");
        Write(converted, dest, Read(original, source));
        if (TypeOf(original, source) == ShaderPropertyType.Texture)
        {
            converted.SetTextureScale(dest, original.GetTextureScale(source));
            converted.SetTextureOffset(dest, original.GetTextureOffset(source));
        }
        EditorUtility.SetDirty(converted);
    }

    // ---------- Exchange with Claude ----------

    void Export()
    {
        var folder = Path.Combine("ShaderCompare", original.name);
        Directory.CreateDirectory(folder);

        var text = new StringBuilder($"Original: {original.name} ({original.shader.name})\nHibiki: {converted.name} ({converted.shader.name})\n");
        var source = original.shader;
        for (int i = 0; i < source.GetPropertyCount(); i++)
        {
            var name = source.GetPropertyName(i);
            if (IsDefault(name)) continue;
            var dest = TargetName(name);
            text.Append($"{name} = {Read(original, name)} -> ");
            text.AppendLine(Has(converted, dest) ? $"{dest} = {Read(converted, dest)}" : "UNMATCHED");
        }

        text.AppendLine("\nAll Hibiki settings:");
        var shader = converted.shader;
        for (int i = 0; i < shader.GetPropertyCount(); i++)
            text.AppendLine($"{shader.GetPropertyName(i)} | {shader.GetPropertyDescription(i)}");
        File.WriteAllText(Path.Combine(folder, "settings.txt"), text.ToString());

        if (target || WholeAvatar)
        {
            SaveImage(false, Path.Combine(folder, "original.png"));
            SaveImage(true, Path.Combine(folder, "hibiki.png"));
        }
        EditorUtility.RevealInFinder(Path.Combine(folder, "settings.txt"));
    }

    void SaveImage(bool useConverted, string path)
    {
        var bounds = Frame();
        Setup(bounds);
        preview.BeginStaticPreview(new Rect(0, 0, 800, 800));
        Submit(bounds, useConverted);
        preview.camera.Render();
        var image = preview.EndStaticPreview();
        File.WriteAllBytes(path, image.EncodeToPNG());
        DestroyImmediate(image);
    }

    void LoadChanges()
    {
        if (!converted) return;
        var path = EditorUtility.OpenFilePanel("Changes for the Hibiki material", "", "json");
        if (string.IsNullOrEmpty(path)) return;
        var file = JsonUtility.FromJson<ChangeFile>(File.ReadAllText(path));
        if (file?.changes == null) return;

        var valid = file.changes.Where(c => Has(converted, c.property)).ToList();
        var summary = string.Join("\n", valid.Take(30).Select(c => $"{c.property}: {Read(converted, c.property)} -> {c.value}"));
        if (valid.Count > 30) summary += $"\n...and {valid.Count - 30} more";
        if (!EditorUtility.DisplayDialog($"Apply {valid.Count} changes to {converted.name}?", summary, "Apply", "Cancel")) return;

        Undo.RecordObject(converted, "Apply material changes");
        foreach (var c in valid)
            if (!Write(converted, c.property, c.value)) Debug.LogWarning($"Could not set {c.property} to {c.value}");
        EditorUtility.SetDirty(converted);
    }
}

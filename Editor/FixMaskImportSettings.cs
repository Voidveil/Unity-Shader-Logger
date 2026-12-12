using UnityEditor;
using UnityEngine;

// Put this file in Assets/Editor, then use the Tools > Roota Masks menu.
public static class FixMaskImportSettings
{
    static readonly string[] Paths =
    {
        "Assets/[torinyan]Roota/textures/bark/T_tree_bark_lit.png",
        "Assets/[torinyan]Roota/textures/body/T_tree_body_lit.png",
        "Assets/[torinyan]Roota/textures/body/T_tree_body_shiny_mask.png",
        "Assets/[torinyan]Roota/textures/clothes/T_tree_cloth_lit.png",
        "Assets/[torinyan]Roota/textures/clothes/T_tree_cloth_mask.png",
        "Assets/[torinyan]Roota/textures/clothes/T_tree_hoodie_lit.png",
        "Assets/[torinyan]Roota/textures/clothes/T_tree_hoodie_mask.png",
        "Assets/[torinyan]Roota/textures/head/T_tree_face_blush.png",
        "Assets/[torinyan]Roota/textures/head/T_tree_face_lit.png",
        "Assets/[torinyan]Roota/textures/head/T_tree_face_mask.png",
        "Assets/[torinyan]Roota/textures/head/T_tree_face_outline.png",
        "Assets/[torinyan]Roota/textures/hairs/T_tree_hair_e.png",
        "Assets/[torinyan]Roota/textures/hairs/T_tree_hair_gradient.png",
        "Assets/[torinyan]Roota/textures/hairs/T_tree_hair_shadowmask.png",
        "Assets/[torinyan]Roota/textures/horns/T_tree_horn_lit.png",
        "Assets/[torinyan]Roota/textures/leafs/T_tree_leafs_lit.png",
        "Assets/[torinyan]Roota/textures/leafs/T_tree_leafs_matcap.png",
        "Assets/[torinyan]Roota/textures/tail/T_tree_tail_lit.png",
    };

    [MenuItem("Tools/Roota Masks/Set to Linear")]
    static void ToLinear() => Apply(false);

    [MenuItem("Tools/Roota Masks/Restore sRGB")]
    static void ToSRGB() => Apply(true);

    static void Apply(bool srgb)
    {
        int changed = 0;
        foreach (var path in Paths)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogWarning("Texture not found: " + path); continue; }
            if (importer.sRGBTexture == srgb) continue;
            importer.sRGBTexture = srgb;
            importer.SaveAndReimport();
            changed++;
        }
        Debug.Log($"Changed {changed} of {Paths.Length} textures (sRGB = {srgb}).");
    }
}

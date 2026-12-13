#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class FixPinkMaterials
{
    private const string SearchFolder = "Assets/3DGamekit";
    private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

    [MenuItem("Tools/Fix Pink Materials")]
    public static void FixMaterials()
    {
        Shader urpLit = Shader.Find(UrpLitShaderName);
        if (urpLit == null)
        {
            Debug.LogError($"Could not find shader '{UrpLitShaderName}'. Ensure URP is installed.");
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { SearchFolder });
        int convertedCount = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || !NeedsConversion(mat.shader))
            {
                continue;
            }

            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Vector2 mainScale = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;
            Vector2 mainOffset = mat.HasProperty("_MainTex") ? mat.GetTextureOffset("_MainTex") : Vector2.zero;
            bool hasColor = mat.HasProperty("_Color");
            Color color = hasColor ? mat.GetColor("_Color") : Color.white;
            Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            Texture metallicGlossMap = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
            bool hasEmission = mat.HasProperty("_EmissionColor");
            Color emissionColor = hasEmission ? mat.GetColor("_EmissionColor") : Color.black;
            bool emissionEnabled = mat.IsKeywordEnabled("_EMISSION") || (hasEmission && emissionColor.maxColorComponent > 0f);

            Undo.RecordObject(mat, "Fix Pink Materials");
            mat.shader = urpLit;

            if (mainTex != null)
            {
                mat.SetTexture("_BaseMap", mainTex);
                mat.SetTextureScale("_BaseMap", mainScale);
                mat.SetTextureOffset("_BaseMap", mainOffset);
            }

            if (hasColor)
            {
                mat.SetColor("_BaseColor", color);
            }

            if (bumpMap != null)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (metallicGlossMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicGlossMap);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            if (hasEmission)
            {
                mat.SetColor("_EmissionColor", emissionColor);
                if (emissionEnabled)
                {
                    mat.EnableKeyword("_EMISSION");
                }
            }

            EditorUtility.SetDirty(mat);
            convertedCount++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"FixPinkMaterials: Converted {convertedCount} material(s) under '{SearchFolder}' to '{UrpLitShaderName}'.");
    }

    private static bool NeedsConversion(Shader shader)
    {
        if (shader == null || !shader.isSupported)
        {
            return true;
        }

        string name = shader.name;
        if (name == "Hidden/InternalErrorShader")
        {
            return true;
        }

        if (name.StartsWith("Universal Render Pipeline/") ||
            name.StartsWith("Shader Graphs/") ||
            name.StartsWith("TextMeshPro/") ||
            name.StartsWith("UI/"))
        {
            return false;
        }

        return true;
    }
}
#endif

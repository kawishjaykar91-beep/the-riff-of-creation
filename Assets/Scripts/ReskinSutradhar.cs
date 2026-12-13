#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ReskinSutradhar
{
    private const string MaterialsFolder = "Assets/Sutradhar_Materials";
    private const string GoldMatPath = MaterialsFolder + "/Sutradhar_Gold.mat";
    private const string WhiteMatPath = MaterialsFolder + "/Sutradhar_White.mat";
    private const string HaloGlowMatPath = MaterialsFolder + "/Sutradhar_HaloGlow.mat";
    private const string UrpLitShaderName = "Universal Render Pipeline/Lit";

    [MenuItem("Tools/Reskin Sutradhar")]
    public static void Reskin()
    {
        Shader urpLit = Shader.Find(UrpLitShaderName);
        if (urpLit == null)
        {
            Debug.LogError($"Could not find shader '{UrpLitShaderName}'.");
            return;
        }

        EnsureFolder(MaterialsFolder);
        Material goldMat = GetOrUpdateGoldMaterial(urpLit);
        Material whiteMat = GetOrCreateWhiteMaterial(urpLit);
        Material haloGlowMat = GetOrUpdateHaloGlowMaterial(urpLit);
        AssetDatabase.SaveAssets();

        GameObject ellen = GameObject.Find("Ellen");
        if (ellen == null)
        {
            Debug.LogError("Could not find 'Ellen' GameObject in the currently open scene.");
            return;
        }

        int replacedCount = ReplaceEllenMaterials(ellen, goldMat, whiteMat);
        BuildMandalaCrown(ellen, haloGlowMat);

        EditorSceneManager.MarkSceneDirty(ellen.scene);
        Debug.Log($"ReskinSutradhar: Updated {replacedCount} material slot(s) on Ellen and rebuilt horizontal halo crown.");
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }

    private static Material LoadOrCreateMaterial(string path, Shader shader)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }
        return mat;
    }

    private static Material GetOrUpdateGoldMaterial(Shader urpLit)
    {
        Material mat = LoadOrCreateMaterial(GoldMatPath, urpLit);
        ColorUtility.TryParseHtmlString("#FFCC33", out Color gold);
        ColorUtility.TryParseHtmlString("#1F1400", out Color warmEmission);

        mat.SetColor("_BaseColor", gold);
        mat.SetFloat("_Metallic", 0.35f);
        mat.SetFloat("_Smoothness", 0.58f);
        mat.SetColor("_EmissionColor", warmEmission);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material GetOrCreateWhiteMaterial(Shader urpLit)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(WhiteMatPath);
        if (mat != null)
        {
            return mat;
        }

        mat = new Material(urpLit);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.55f);
        ColorUtility.TryParseHtmlString("#FFF5D6", out Color warmEmission);
        mat.SetColor("_EmissionColor", warmEmission);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        AssetDatabase.CreateAsset(mat, WhiteMatPath);
        return mat;
    }

    private static Material GetOrUpdateHaloGlowMaterial(Shader urpLit)
    {
        Material mat = LoadOrCreateMaterial(HaloGlowMatPath, urpLit);
        ColorUtility.TryParseHtmlString("#E6B800", out Color baseColor);
        ColorUtility.TryParseHtmlString("#CC9900", out Color emissionColor);

        mat.SetColor("_BaseColor", baseColor);
        mat.SetFloat("_Metallic", 0.25f);
        mat.SetFloat("_Smoothness", 0.65f);
        mat.SetColor("_EmissionColor", emissionColor * 0.65f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static int ReplaceEllenMaterials(GameObject ellen, Material goldMat, Material whiteMat)
    {
        int replacedCount = 0;
        Renderer[] renderers = ellen.GetComponentsInChildren<Renderer>(true);

        foreach (Renderer renderer in renderers)
        {
            if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer))
            {
                continue;
            }

            Material[] mats = renderer.sharedMaterials;
            bool changed = false;

            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null)
                {
                    continue;
                }

                string matName = mats[i].name;
                if (IsUntouchedFaceMaterial(matName))
                {
                    continue;
                }

                if (matName.StartsWith("Ellen_Body_Mat", StringComparison.Ordinal))
                {
                    mats[i] = goldMat;
                    changed = true;
                    replacedCount++;
                }
                else if (matName.StartsWith("Ellen_Hair_Mat", StringComparison.Ordinal) ||
                         matName.IndexOf("poncho", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         matName.IndexOf("cloth", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    mats[i] = whiteMat;
                    changed = true;
                    replacedCount++;
                }
            }

            if (changed)
            {
                Undo.RecordObject(renderer, "Reskin Sutradhar");
                renderer.sharedMaterials = mats;
                EditorUtility.SetDirty(renderer);
            }
        }

        return replacedCount;
    }

    private static bool IsUntouchedFaceMaterial(string matName)
    {
        return matName.StartsWith("Ellen_Head_Mat", StringComparison.Ordinal) ||
               matName.StartsWith("Ellen_Eyes_Mat", StringComparison.Ordinal) ||
               matName.StartsWith("Ellen_Tear_Mat", StringComparison.Ordinal) ||
               matName.StartsWith("Ellen_EyeLash_Mat", StringComparison.Ordinal);
    }

    private static void BuildMandalaCrown(GameObject ellen, Material haloGlowMat)
    {
        Transform existing = FindChildRecursive(ellen.transform, "Sutradhar_Halo");
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        GameObject haloRoot = new GameObject("Sutradhar_Halo");
        Undo.RegisterCreatedObjectUndo(haloRoot, "Create Sutradhar Mandala Crown");

        haloRoot.transform.SetParent(ellen.transform, false);
        haloRoot.transform.localPosition = new Vector3(0f, 2.12f, 0f);
        haloRoot.transform.localRotation = Quaternion.identity;

        Transform inner = CreateRing("Ring_Inner", haloRoot.transform, 0.18f, 0.01f, Vector3.zero, haloGlowMat);
        Transform middle = CreateRing("Ring_Middle", haloRoot.transform, 0.26f, 0.01f, new Vector3(3f, 0f, -2f), haloGlowMat);
        Transform outer = CreateRing("Ring_Outer", haloRoot.transform, 0.34f, 0.01f, new Vector3(-3f, 0f, 3f), haloGlowMat);

        Light pointLight = haloRoot.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.intensity = 0.7f;
        pointLight.range = 2.2f;
        ColorUtility.TryParseHtmlString("#FFD966", out Color lightColor);
        pointLight.color = lightColor;

        CreateHaloParticles(haloRoot.transform);

        DivineHaloAnimator animator = haloRoot.AddComponent<DivineHaloAnimator>();
        animator.SetRings(inner, middle, outer);

        EditorUtility.SetDirty(haloRoot);
    }

    private static Transform CreateRing(
        string name,
        Transform parent,
        float majorRadius,
        float minorRadius,
        Vector3 localEulerAngles,
        Material material)
    {
        GameObject ring = new GameObject(name);
        ring.transform.SetParent(parent, false);
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localEulerAngles = localEulerAngles;

        MeshFilter mf = ring.AddComponent<MeshFilter>();
        mf.sharedMesh = CreateTorusMesh(name + "_Mesh", majorRadius, minorRadius, 48, 12);

        MeshRenderer mr = ring.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        return ring.transform;
    }

    private static void CreateHaloParticles(Transform parent)
    {
        GameObject particlesObj = new GameObject("Halo_Particles");
        particlesObj.transform.SetParent(parent, false);
        particlesObj.transform.localPosition = Vector3.zero;
        particlesObj.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);

        ParticleSystem ps = particlesObj.AddComponent<ParticleSystem>();
        ColorUtility.TryParseHtmlString("#FFD24D", out Color moteColor);

        var main = ps.main;
        main.startSize = 0.025f;
        main.startLifetime = 1.2f;
        main.startSpeed = 0.08f;
        main.startColor = moteColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = 12f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.3f;
        shape.radiusThickness = 0.2f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(moteColor, 0f), new GradientColorKey(moteColor, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLifetime.color = grad;

        ParticleSystemRenderer psRenderer = particlesObj.GetComponent<ParticleSystemRenderer>();
        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null)
        {
            particleShader = Shader.Find("Particles/Standard Unlit");
        }

        if (particleShader != null)
        {
            Material particleMat = new Material(particleShader) { name = "Sutradhar_HaloParticles_Mat" };
            particleMat.SetColor("_BaseColor", moteColor);
            particleMat.SetColor("_Color", moteColor);
            particleMat.SetFloat("_Surface", 1f);
            particleMat.renderQueue = (int)RenderQueue.Transparent;
            psRenderer.sharedMaterial = particleMat;
        }
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        foreach (Transform child in root)
        {
            if (string.Equals(child.name, targetName, StringComparison.OrdinalIgnoreCase))
            {
                return child;
            }

            Transform found = FindChildRecursive(child, targetName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static Mesh CreateTorusMesh(string meshName, float majorRadius, float minorRadius, int majorSegments, int minorSegments)
    {
        Mesh mesh = new Mesh { name = meshName };
        int vertCount = majorSegments * minorSegments;
        Vector3[] vertices = new Vector3[vertCount];
        Vector3[] normals = new Vector3[vertCount];
        int[] triangles = new int[vertCount * 6];

        for (int i = 0; i < majorSegments; i++)
        {
            float u = (float)i / majorSegments * Mathf.PI * 2f;
            float cosU = Mathf.Cos(u);
            float sinU = Mathf.Sin(u);
            Vector3 center = new Vector3(cosU * majorRadius, 0f, sinU * majorRadius);

            for (int j = 0; j < minorSegments; j++)
            {
                float v = (float)j / minorSegments * Mathf.PI * 2f;
                float cosV = Mathf.Cos(v);
                float sinV = Mathf.Sin(v);

                Vector3 normal = new Vector3(cosU * cosV, sinV, sinU * cosV);
                int idx = i * minorSegments + j;
                vertices[idx] = center + normal * minorRadius;
                normals[idx] = normal;

                int nextI = (i + 1) % majorSegments;
                int nextJ = (j + 1) % minorSegments;
                int a = idx;
                int b = nextI * minorSegments + j;
                int c = nextI * minorSegments + nextJ;
                int d = i * minorSegments + nextJ;

                int t = idx * 6;
                triangles[t] = a;
                triangles[t + 1] = b;
                triangles[t + 2] = c;
                triangles[t + 3] = a;
                triangles[t + 4] = c;
                triangles[t + 5] = d;
            }
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        return mesh;
    }
}
#endif

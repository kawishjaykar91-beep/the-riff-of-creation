#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrankToEleven.Editor
{
    public static class SetupRiffMissionAndWeapons
    {
        private const string SourceGlbPath = @"C:\Users\admin\Downloads\riff.glb";
        private const string ModelFolder = "Assets/TheRiff_Model";
        private const string DestGlbAssetPath = ModelFolder + "/riff.glb";
        private const string VisualChildName = "TheRiff_Visual";
        private const float ShrineDistance = 13.5f;
        private const float TargetOrbDiameter = 0.45f;

        [MenuItem("Tools/Setup Riff Mission & Weapon Switch")]
        public static void Setup()
        {
            GameObject ellen = GameObject.Find("Ellen");
            if (ellen == null)
            {
                Debug.LogError("SetupRiffMissionAndWeapons: Could not find 'Ellen' GameObject in the currently open scene.");
                return;
            }

            GameObject glbPrefab = CopyAndImportGlb();
            Vector3 groundPos = FindShrineGroundPosition(ellen.transform);
            Vector3 orbPos = groundPos + Vector3.up * 1.4f;

            GameObject shrineVisuals = CreateOrReplaceShrineVisuals(groundPos);
            GameObject theRiff = SetupTheRiffObject(orbPos, glbPrefab);

            RiffOrbFollower orbFollower = GetOrAddComponent<RiffOrbFollower>(theRiff);
            orbFollower.isUnlocked = false;
            orbFollower.followTarget = ellen.transform;
            orbFollower.SetShrineAnchor(orbPos);
            orbFollower.RefreshRenderers();

            SphereCollider trigger = GetOrAddComponent<SphereCollider>(theRiff);
            trigger.isTrigger = true;
            trigger.radius = 3.5f;

            RiffShrinePickup pickup = GetOrAddComponent<RiffShrinePickup>(theRiff);

            SetupSwarSystem.Setup();

            SwarCombatController combat = ellen.GetComponent<SwarCombatController>();
            CrankHudUI hud = ellen.GetComponent<CrankHudUI>();
            pickup.SetReferences(orbFollower, shrineVisuals, combat, hud, ellen.transform);

            EditorUtility.SetDirty(orbFollower);
            EditorUtility.SetDirty(pickup);
            EditorUtility.SetDirty(theRiff);
            EditorUtility.SetDirty(shrineVisuals);
            EditorSceneManager.MarkSceneDirty(ellen.scene);

            Debug.Log(glbPrefab != null
                ? "SetupRiffMissionAndWeapons: Wired imported riff.glb model on The_Riff and configured mission + weapon switch."
                : "SetupRiffMissionAndWeapons: riff.glb not yet imported as GameObject; let Unity finish importing glTFast packages and re-run.");
        }

        private static GameObject CopyAndImportGlb()
        {
            if (!AssetDatabase.IsValidFolder(ModelFolder))
            {
                AssetDatabase.CreateFolder("Assets", "TheRiff_Model");
            }

            if (File.Exists(SourceGlbPath))
            {
                string destFullPath = Path.GetFullPath(DestGlbAssetPath);
                File.Copy(SourceGlbPath, destFullPath, true);
            }
            else if (!File.Exists(Path.GetFullPath(DestGlbAssetPath)))
            {
                Debug.LogError($"SetupRiffMissionAndWeapons: Source .glb not found at '{SourceGlbPath}'.");
                return null;
            }

            AssetDatabase.ImportAsset(DestGlbAssetPath, ImportAssetOptions.ForceUpdate);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DestGlbAssetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"SetupRiffMissionAndWeapons: '{DestGlbAssetPath}' did not load as a GameObject yet. Ensure com.unity.cloud.gltfast has finished resolving.");
            }
            return prefab;
        }

        private static Vector3 FindShrineGroundPosition(Transform ellen)
        {
            Vector3 forward = ellen.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();

            Vector3 candidate = ellen.position + forward * ShrineDistance;
            if (Physics.Raycast(candidate + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return candidate;
        }

        private static GameObject SetupTheRiffObject(Vector3 position, GameObject glbPrefab)
        {
            GameObject theRiff = GameObject.Find("The_Riff");
            if (theRiff == null)
            {
                theRiff = new GameObject("The_Riff");
                Undo.RegisterCreatedObjectUndo(theRiff, "Create The_Riff");
            }

            theRiff.transform.position = position;
            theRiff.transform.rotation = Quaternion.identity;
            theRiff.transform.localScale = Vector3.one;

            // Remove any fallback primitive sphere mesh/renderer/colliders on The_Riff root
            MeshFilter rootMf = theRiff.GetComponent<MeshFilter>();
            if (rootMf != null) Undo.DestroyObjectImmediate(rootMf);
            MeshRenderer rootMr = theRiff.GetComponent<MeshRenderer>();
            if (rootMr != null) Undo.DestroyObjectImmediate(rootMr);

            Transform oldVisual = theRiff.transform.Find(VisualChildName);
            if (oldVisual != null)
            {
                Undo.DestroyObjectImmediate(oldVisual.gameObject);
            }

            if (glbPrefab != null)
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, theRiff.transform);
                visual.name = VisualChildName;
                Undo.RegisterCreatedObjectUndo(visual, "Instantiate TheRiff Visual");
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                {
                    Undo.DestroyObjectImmediate(c);
                }

                AutoScaleAndCenterVisual(visual, theRiff.transform.position);
            }

            Transform firePoint = theRiff.transform.Find("FirePoint");
            if (firePoint == null)
            {
                GameObject fpObj = new GameObject("FirePoint");
                Undo.RegisterCreatedObjectUndo(fpObj, "Create The_Riff FirePoint");
                fpObj.transform.SetParent(theRiff.transform, false);
                fpObj.transform.localPosition = Vector3.zero;
            }

            return theRiff;
        }

        private static void AutoScaleAndCenterVisual(GameObject visual, Vector3 targetWorldCenter)
        {
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }

            float maxDim = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
            if (maxDim > 0.0001f)
            {
                float scaleFactor = TargetOrbDiameter / maxDim;
                visual.transform.localScale = Vector3.one * scaleFactor;
            }

            // Recompute bounds after scaling and center on The_Riff's world position
            renderers = visual.GetComponentsInChildren<Renderer>(true);
            combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }

            Vector3 offset = targetWorldCenter - combined.center;
            visual.transform.position += offset;
        }

        private static GameObject CreateOrReplaceShrineVisuals(Vector3 groundPos)
        {
            GameObject existing = GameObject.Find("TheRiff_ShrineBeacon");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            GameObject shrine = new GameObject("TheRiff_ShrineBeacon");
            Undo.RegisterCreatedObjectUndo(shrine, "Create Shrine Beacon");
            shrine.transform.position = groundPos;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Color gold = new Color(1f, 0.84f, 0.25f);

            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "Shrine_LightBeam";
            beam.transform.SetParent(shrine.transform, false);
            beam.transform.localPosition = new Vector3(0f, 5f, 0f);
            beam.transform.localScale = new Vector3(0.35f, 5f, 0.35f);
            Object.DestroyImmediate(beam.GetComponent<Collider>());

            Material beamMat = new Material(unlit) { name = "Shrine_Beam_Mat" };
            beamMat.SetColor("_BaseColor", new Color(1f, 0.85f, 0.25f, 0.28f));
            beamMat.SetColor("_Color", new Color(1f, 0.85f, 0.25f, 0.28f));
            beamMat.SetFloat("_Surface", 1f);
            beamMat.renderQueue = (int)RenderQueue.Transparent;
            MeshRenderer beamMr = beam.GetComponent<MeshRenderer>();
            beamMr.sharedMaterial = beamMat;
            beamMr.shadowCastingMode = ShadowCastingMode.Off;

            GameObject baseRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseRing.name = "Shrine_BaseRing";
            baseRing.transform.SetParent(shrine.transform, false);
            baseRing.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            baseRing.transform.localScale = new Vector3(2.2f, 0.03f, 2.2f);
            Object.DestroyImmediate(baseRing.GetComponent<Collider>());

            Material ringMat = new Material(lit) { name = "Shrine_Ring_Mat" };
            ringMat.SetColor("_BaseColor", gold);
            ringMat.EnableKeyword("_EMISSION");
            ringMat.SetColor("_EmissionColor", gold * 1.5f);
            baseRing.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            Light light = shrine.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = gold;
            light.intensity = 2.2f;
            light.range = 6f;

            return shrine;
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            if (comp == null)
            {
                comp = Undo.AddComponent<T>(target);
            }
            return comp;
        }
    }
}
#endif

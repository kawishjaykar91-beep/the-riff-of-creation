#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Gamekit3D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace CrankToEleven.Editor
{
    public static class SetupLevel2Complete
    {
        private const string GlbAssetPath = "Assets/TheRiff_Model/riff.glb";
        private const string VisualChildName = "TheRiff_Visual";

        [MenuItem("Tools/Setup Level 2 & Final Story Polish")]
        public static void SetupAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string originalScenePath = SceneManager.GetActiveScene().path;
            var processedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (EditorBuildSettingsScene buildScene in EditorBuildSettings.scenes)
            {
                if (!buildScene.enabled || string.IsNullOrEmpty(buildScene.path)) continue;
                if (IsGameplayLevel(buildScene.path))
                {
                    ProcessScene(buildScene.path);
                    processedPaths.Add(buildScene.path);
                }
            }

            const string act1Path = "Assets/3DGamekit/Scenes/Act1_SilentShore.unity";
            if (!processedPaths.Contains(act1Path) && System.IO.File.Exists(act1Path))
            {
                ProcessScene(act1Path);
                processedPaths.Add(act1Path);
            }

            if (!string.IsNullOrEmpty(originalScenePath) && System.IO.File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            Debug.Log($"[Level2Setup] Completed story polish & full system setup across {processedPaths.Count} scene(s).");
        }

        private static bool IsGameplayLevel(string path)
        {
            return path.IndexOf("Level1", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("Level01", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("Level2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("Level02", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   path.IndexOf("Act1_SilentShore", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void ProcessScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            StripLegacyTutorialsAndVoiceovers();

            bool isLevel2 = scenePath.IndexOf("Level2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            scenePath.IndexOf("Level02", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isLevel2)
            {
                SetupLevel2Scene();
            }
            else
            {
                SetupLevel1Scene();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void StripLegacyTutorialsAndVoiceovers()
        {
            SutradharHealthController.HideLegacyHeartUI();

            foreach (DialogueCanvasController dlg in UnityEngine.Object.FindObjectsByType<DialogueCanvasController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (dlg == null) continue;
                dlg.enabled = false;
                dlg.gameObject.SetActive(false);
            }

            string[] legacyKeywords = { "InfoZone", "DialogueCanvas", "Tutorial", "VoiceOver", "Monologue", "IntroCutscene" };
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!go.scene.IsValid()) continue;
                foreach (string kw in legacyKeywords)
                {
                    if (go.name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        go.SetActive(false);
                        break;
                    }
                }
            }

            foreach (PlayableDirector director in UnityEngine.Object.FindObjectsByType<PlayableDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (director == null) continue;
                if (director.gameObject.name.IndexOf("Intro", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    director.gameObject.name.IndexOf("Cutscene", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    director.playOnAwake = false;
                    director.enabled = false;
                }
            }

            foreach (AudioSource src in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (src == null || src.clip == null) continue;
                if (src.clip.name.IndexOf("Ellen", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    (src.clip.name.IndexOf("Voice", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     src.clip.name.IndexOf("Monologue", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     src.clip.name.IndexOf("Intro", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    src.playOnAwake = false;
                    src.enabled = false;
                }
            }
        }

        private static void SetupLevel1Scene()
        {
            if (GameObject.Find("Ellen") == null) return;
            SetupSwarSystem.Setup();
            SetupVikritBoss.Setup();
            SetupCheckpoints.Setup();
        }

        private static void SetupLevel2Scene()
        {
            GameObject ellen = GameObject.Find("Ellen");
            if (ellen == null)
            {
                PlayerController pc = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
                if (pc != null) ellen = pc.gameObject;
            }
            if (ellen == null)
            {
                Debug.LogWarning("[Level2Setup] 'Ellen' not found in Level 2.");
                return;
            }

            SutradharHealthController health = GetOrAddComponent<SutradharHealthController>(ellen);
            Damageable ellenDmg = ellen.GetComponent<Damageable>();
            if (ellenDmg != null)
            {
                ellenDmg.maxHitPoints = 1000;
                EditorUtility.SetDirty(ellenDmg);
            }

            CrankDialController dial = GetOrAddComponent<CrankDialController>(ellen);
            SerializedObject dialSo = new SerializedObject(dial);
            SerializedProperty overloadProp = dialSo.FindProperty("overloadDamage");
            if (overloadProp != null)
            {
                overloadProp.intValue = 120;
                dialSo.ApplyModifiedProperties();
            }

            CrankHudUI hud = GetOrAddComponent<CrankHudUI>(ellen);

            GameObject theRiff = EnsureUnlockedRiffInLevel2(ellen.transform);
            RiffOrbFollower orbFollower = theRiff.GetComponent<RiffOrbFollower>();

            SetupSwarSystem.Setup();
            SwarCombatController combat = ellen.GetComponent<SwarCombatController>();

            // Upgrade BOTH Grenadier bosses in Level 2 (never delete either!)
            var bosses = new List<GrenadierBehaviour>(
                UnityEngine.Object.FindObjectsByType<GrenadierBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            bosses.Sort((a, b) =>
                Vector3.Distance(ellen.transform.position, a.transform.position)
                .CompareTo(Vector3.Distance(ellen.transform.position, b.transform.position)));

            string[] titles =
            {
                "MAHAVIKRIT \u2014 HERALD OF DISCORD",
                "ATIVIKRIT \u2014 SOVEREIGN OF SILENCE"
            };
            string[] names = { "Mahavikrit_HeraldOfDiscord", "Ativikrit_SovereignOfSilence" };

            var vikritList = new List<VikritBossController>();
            for (int i = 0; i < bosses.Count; i++)
            {
                GameObject bossGo = bosses[i].gameObject;
                bossGo.name = i < names.Length ? names[i] : $"Vikrit_Boss_{i + 1}";

                Damageable bossDmg = bossGo.GetComponent<Damageable>();
                if (bossDmg != null)
                {
                    bossDmg.maxHitPoints = 3000;
                    bossDmg.isInvulnerable = false;
                }

                VikritBossController vikrit = GetOrAddComponent<VikritBossController>(bossGo);
                string title = i < titles.Length ? titles[i] : $"VIKRIT LORD {i + 1}";
                vikrit.ConfigureBoss(title, 3000f, 16f, 24f);

                SerializedObject vSo = new SerializedObject(vikrit);
                vSo.FindProperty("bossTitle").stringValue = title;
                vSo.FindProperty("maxHP").floatValue = 3000f;
                vSo.FindProperty("bossAggroRange").floatValue = 16f;
                vSo.FindProperty("bossHideRange").floatValue = 24f;
                vSo.ApplyModifiedProperties();

                if (bossDmg != null)
                {
                    if (bossDmg.onDamageMessageReceivers == null) bossDmg.onDamageMessageReceivers = new List<MonoBehaviour>();
                    if (!bossDmg.onDamageMessageReceivers.Contains(vikrit)) bossDmg.onDamageMessageReceivers.Add(vikrit);
                    EditorUtility.SetDirty(bossDmg);
                }

                vikrit.SetPlayerReferences(ellen.transform, health, combat, hud, orbFollower);
                EditorUtility.SetDirty(vikrit);
                vikritList.Add(vikrit);
            }

            PlaceLevel2Checkpoints(ellen.transform, health, hud, vikritList);
            Debug.Log($"[Level2Setup] Configured Level 2 with unlocked The_Riff, 1000 HP, and {vikritList.Count} x 3000 HP bosses.");
        }

        private static GameObject EnsureUnlockedRiffInLevel2(Transform ellen)
        {
            GameObject theRiff = GameObject.Find("The_Riff");
            if (theRiff == null)
            {
                theRiff = new GameObject("The_Riff");
            }

            Vector3 shoulderPos = ellen.TransformPoint(new Vector3(0.55f, 1.55f, 0.25f));
            theRiff.transform.position = shoulderPos;
            theRiff.transform.localScale = Vector3.one;

            MeshFilter rootMf = theRiff.GetComponent<MeshFilter>();
            if (rootMf != null) UnityEngine.Object.DestroyImmediate(rootMf);
            MeshRenderer rootMr = theRiff.GetComponent<MeshRenderer>();
            if (rootMr != null) UnityEngine.Object.DestroyImmediate(rootMr);

            Transform oldVisual = theRiff.transform.Find(VisualChildName);
            if (oldVisual != null) UnityEngine.Object.DestroyImmediate(oldVisual.gameObject);

            GameObject glbPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GlbAssetPath);
            if (glbPrefab != null)
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(glbPrefab, theRiff.transform);
                visual.name = VisualChildName;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }

                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    Bounds combined = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) combined.Encapsulate(renderers[i].bounds);
                    float maxDim = Mathf.Max(combined.size.x, Mathf.Max(combined.size.y, combined.size.z));
                    if (maxDim > 0.0001f) visual.transform.localScale = Vector3.one * (0.45f / maxDim);

                    renderers = visual.GetComponentsInChildren<Renderer>(true);
                    combined = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++) combined.Encapsulate(renderers[i].bounds);
                    visual.transform.position += (theRiff.transform.position - combined.center);
                }
            }
            else
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = VisualChildName;
                sphere.transform.SetParent(theRiff.transform, false);
                sphere.transform.localScale = Vector3.one * 0.45f;
                UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
            }

            if (theRiff.transform.Find("FirePoint") == null)
            {
                GameObject fp = new GameObject("FirePoint");
                fp.transform.SetParent(theRiff.transform, false);
                fp.transform.localPosition = Vector3.zero;
            }

            RiffOrbFollower orb = GetOrAddComponent<RiffOrbFollower>(theRiff);
            orb.isUnlocked = true;
            orb.followTarget = ellen;
            orb.RefreshRenderers();
            EditorUtility.SetDirty(orb);
            return theRiff;
        }

        private static void PlaceLevel2Checkpoints(
            Transform ellen,
            SutradharHealthController health,
            CrankHudUI hud,
            List<VikritBossController> bosses)
        {
            CreateOrUpdateCheckpoint("L2_Checkpoint_Spawn", SnapToGround(ellen.position + ellen.forward * 3f), ellen.rotation, ellen, health, hud);

            if (bosses.Count > 0)
            {
                Vector3 b1 = bosses[0].GetBossCenterWorldPosition();
                Vector3 toB1 = (b1 - ellen.position);
                toB1.y = 0f;
                if (toB1.sqrMagnitude < 0.01f) toB1 = ellen.forward;
                toB1.Normalize();

                Vector3 gate1 = SnapToGround(b1 - toB1 * 20f);
                Vector3 mid = SnapToGround(Vector3.Lerp(ellen.position, gate1, 0.5f));
                CreateOrUpdateCheckpoint("L2_Checkpoint_MidLevel", mid, Quaternion.LookRotation(toB1), ellen, health, hud);
                CreateOrUpdateCheckpoint("L2_Checkpoint_Boss1Gate", gate1, Quaternion.LookRotation(toB1), ellen, health, hud);
            }

            if (bosses.Count > 1)
            {
                Vector3 b1 = bosses[0].GetBossCenterWorldPosition();
                Vector3 b2 = bosses[1].GetBossCenterWorldPosition();
                Vector3 toB2 = (b2 - b1);
                toB2.y = 0f;
                if (toB2.sqrMagnitude < 0.01f) toB2 = ellen.forward;
                toB2.Normalize();

                Vector3 gate2 = SnapToGround(b2 - toB2 * 20f);
                CreateOrUpdateCheckpoint("L2_Checkpoint_Boss2Gate", gate2, Quaternion.LookRotation(toB2), ellen, health, hud);
            }
        }

        private static void CreateOrUpdateCheckpoint(
            string name,
            Vector3 pos,
            Quaternion rot,
            Transform player,
            SutradharHealthController health,
            CrankHudUI hud)
        {
            GameObject existing = GameObject.Find(name);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);

            GameObject cpObj = new GameObject(name);
            cpObj.transform.position = pos;
            cpObj.transform.rotation = rot;
            ResonanceCheckpoint cp = cpObj.AddComponent<ResonanceCheckpoint>();
            cp.SetReferences(player, health, hud);
            EditorUtility.SetDirty(cp);
        }

        private static Vector3 SnapToGround(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 12f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }
            return pos;
        }

        private static T GetOrAddComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            if (comp == null) comp = Undo.AddComponent<T>(target);
            return comp;
        }
    }
}
#endif

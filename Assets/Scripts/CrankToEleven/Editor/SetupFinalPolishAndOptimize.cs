#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Gamekit3D;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrankToEleven.Editor
{
    public static class SetupFinalPolishAndOptimize
    {
        private static readonly string[] DynamicKeywords =
        {
            "Sutradhar", "Ellen", "The_Riff", "Riff_", "Vikrit", "Mahavikrit",
            "Ativikrit", "Checkpoint", "Grenadier", "Chomper", "Spitter", "Door", "Switch", "Platform"
        };

        [MenuItem("Tools/Final Polish & Optimize Game")]
        public static void RunFinalPolish()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            PlayerSettings.productName = "The Riff of Creation 1";
            PlayerSettings.companyName = "Sutradhar Studios";
            Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;

            (string act1Path, string act2Path) = RenameAndRegisterScenes();
            RebrandUiPrefabs();

            if (!string.IsNullOrEmpty(act1Path))
            {
                ProcessScene(act1Path);
            }
            if (!string.IsNullOrEmpty(act2Path))
            {
                ProcessScene(act2Path);
            }

            AssetDatabase.SaveAssets();

            if (!string.IsNullOrEmpty(act1Path) && System.IO.File.Exists(act1Path))
            {
                EditorSceneManager.OpenScene(act1Path, OpenSceneMode.Single);
            }

            Debug.Log("[FinalPolish] Completed rebranding, Pause Menu controls update, scene renames, static batching, missing-script cleanup, and build order.");
        }

        private static (string act1Path, string act2Path) RenameAndRegisterScenes()
        {
            string act1Path = FindFirstExistingScene(
                "Assets/3DGamekit/Scenes/Act1_SilentShore.unity",
                "Assets/3DGamekit/Scenes/GamePlay/Act1_SilentShore.unity",
                "Assets/3DGamekit/Scenes/GamePlay/Level1.unity");

            string act2Path = FindFirstExistingScene(
                "Assets/3DGamekit/Scenes/GamePlay/Act2_EchoesOfDiscord.unity",
                "Assets/3DGamekit/Scenes/Act2_EchoesOfDiscord.unity",
                "Assets/3DGamekit/Scenes/GamePlay/Level2.unity");

            if (!string.IsNullOrEmpty(act1Path) && !act1Path.EndsWith("Act1_SilentShore.unity", StringComparison.OrdinalIgnoreCase))
            {
                string err = AssetDatabase.RenameAsset(act1Path, "Act1_SilentShore");
                if (string.IsNullOrEmpty(err))
                {
                    act1Path = System.IO.Path.GetDirectoryName(act1Path).Replace('\\', '/') + "/Act1_SilentShore.unity";
                }
                else
                {
                    Debug.LogWarning($"[FinalPolish] Could not rename Level 1 scene: {err}");
                }
            }

            if (!string.IsNullOrEmpty(act2Path) && !act2Path.EndsWith("Act2_EchoesOfDiscord.unity", StringComparison.OrdinalIgnoreCase))
            {
                string err = AssetDatabase.RenameAsset(act2Path, "Act2_EchoesOfDiscord");
                if (string.IsNullOrEmpty(err))
                {
                    act2Path = System.IO.Path.GetDirectoryName(act2Path).Replace('\\', '/') + "/Act2_EchoesOfDiscord.unity";
                }
                else
                {
                    Debug.LogWarning($"[FinalPolish] Could not rename Level 2 scene: {err}");
                }
            }

            var buildScenes = new List<EditorBuildSettingsScene>();
            if (!string.IsNullOrEmpty(act1Path)) buildScenes.Add(new EditorBuildSettingsScene(act1Path, true));
            if (!string.IsNullOrEmpty(act2Path)) buildScenes.Add(new EditorBuildSettingsScene(act2Path, true));
            EditorBuildSettings.scenes = buildScenes.ToArray();

            return (act1Path, act2Path);
        }

        private static string FindFirstExistingScene(params string[] candidates)
        {
            foreach (string path in candidates)
            {
                if (System.IO.File.Exists(path))
                {
                    return path;
                }
            }
            return null;
        }

        private static void RebrandUiPrefabs()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/3DGamekit/Prefabs" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.IndexOf("UI", StringComparison.OrdinalIgnoreCase) < 0 &&
                    path.IndexOf("Pause", StringComparison.OrdinalIgnoreCase) < 0 &&
                    path.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                GameObject prefabRoot = PrefabUtility.LoadPrefabContents(path);
                if (prefabRoot == null) continue;

                bool changed = RebrandHierarchyTexts(prefabRoot, path.IndexOf("Control", StringComparison.OrdinalIgnoreCase) >= 0);
                if (changed)
                {
                    PrefabUtility.SaveAsPrefabAsset(prefabRoot, path);
                }
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void ProcessScene(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            UpdateSceneTransitionStrings();
            RebrandPauseMenusInScene();
            RenamePlayerFacingObjects();
            int removedMissing = CleanupMissingScripts();
            int batchedCount = ApplyStaticBatching();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"[FinalPolish] Processed '{scene.name}': removed {removedMissing} missing script(s), static-batched {batchedCount} environment prop(s).");
        }

        private static void UpdateSceneTransitionStrings()
        {
            foreach (MonoBehaviour mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null) continue;
                SerializedObject so = new SerializedObject(mb);
                SerializedProperty prop = so.GetIterator();
                bool modified = false;

                while (prop.NextVisible(true))
                {
                    if (prop.propertyType != SerializedPropertyType.String) continue;
                    string val = prop.stringValue;
                    if (string.Equals(val, "Level2", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(val, "Level02", StringComparison.OrdinalIgnoreCase))
                    {
                        prop.stringValue = "Act2_EchoesOfDiscord";
                        modified = true;
                    }
                    else if (string.Equals(val, "Level1", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(val, "Level01", StringComparison.OrdinalIgnoreCase))
                    {
                        prop.stringValue = "Act1_SilentShore";
                        modified = true;
                    }
                }

                if (modified)
                {
                    so.ApplyModifiedProperties();
                    EditorUtility.SetDirty(mb);
                }
            }
        }

        private static void RebrandPauseMenusInScene()
        {
            foreach (StartUI startUI in UnityEngine.Object.FindObjectsByType<StartUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (startUI == null) continue;
                RebrandHierarchyTexts(startUI.pauseCanvas, false);
                RebrandHierarchyTexts(startUI.optionsCanvas, false);
                RebrandHierarchyTexts(startUI.audioCanvas, false);
                RebrandHierarchyTexts(startUI.controlsCanvas, true);
                EditorUtility.SetDirty(startUI);
            }
        }

        private static bool RebrandHierarchyTexts(GameObject root, bool isControls)
        {
            if (root == null) return false;
            bool changed = false;
            bool replacedControls = false;

            foreach (TMP_Text tmp in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp == null) continue;
                string txt = tmp.text ?? string.Empty;
                if (txt.IndexOf("3D Game Kit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    txt.IndexOf("3DGamekit", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tmp.text = "THE RIFF OF CREATION";
                    EditorUtility.SetDirty(tmp);
                    changed = true;
                }
                else if (isControls && !replacedControls && IsControlsBody(tmp.gameObject.name, txt))
                {
                    tmp.text = CrankHudUI.PauseControlsText;
                    tmp.fontSize = Mathf.Min(tmp.fontSize, 22f);
                    EditorUtility.SetDirty(tmp);
                    replacedControls = true;
                    changed = true;
                }
            }

            foreach (Text uiText in root.GetComponentsInChildren<Text>(true))
            {
                if (uiText == null) continue;
                string txt = uiText.text ?? string.Empty;
                if (txt.IndexOf("3D Game Kit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    txt.IndexOf("3DGamekit", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    uiText.text = "THE RIFF OF CREATION";
                    EditorUtility.SetDirty(uiText);
                    changed = true;
                }
                else if (isControls && !replacedControls && IsControlsBody(uiText.gameObject.name, txt))
                {
                    uiText.text = CrankHudUI.PauseControlsText;
                    uiText.fontSize = Mathf.Min(uiText.fontSize, 22);
                    EditorUtility.SetDirty(uiText);
                    replacedControls = true;
                    changed = true;
                }
            }

            return changed;
        }

        private static bool IsControlsBody(string goName, string text)
        {
            if (goName.IndexOf("Button", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            string trimmed = text.Trim();
            if (trimmed.Equals("Back", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Controls", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Resume", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return text.Length > 25 || goName.IndexOf("Control", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void RenamePlayerFacingObjects()
        {
            GameObject ellen = GameObject.Find("Ellen");
            if (ellen != null)
            {
                ellen.name = "Sutradhar";
                EditorUtility.SetDirty(ellen);
            }

            GameObject shrine = GameObject.Find("TheRiff_ShrineBeacon");
            if (shrine != null)
            {
                shrine.name = "Riff_ResonanceShrine";
                EditorUtility.SetDirty(shrine);
            }

            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!go.scene.IsValid()) continue;
                if (go.name.IndexOf("3DGamekit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    go.name.IndexOf("3D Game Kit", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    go.name = go.name
                        .Replace("3DGamekit", "TheRiffOfCreation")
                        .Replace("3D Game Kit", "TheRiffOfCreation");
                    EditorUtility.SetDirty(go);
                }
            }
        }

        private static int CleanupMissingScripts()
        {
            int totalRemoved = 0;
            foreach (GameObject go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!go.scene.IsValid()) continue;
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                if (count > 0)
                {
                    totalRemoved += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                    EditorUtility.SetDirty(go);
                }
            }
            return totalRemoved;
        }

        private static int ApplyStaticBatching()
        {
            int count = 0;
            foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.scene.IsValid()) continue;
                GameObject go = mr.gameObject;

                if (go.GetComponent<Animator>() != null ||
                    go.GetComponent<Rigidbody>() != null ||
                    go.GetComponent<CharacterController>() != null ||
                    go.GetComponentInParent<Animator>() != null ||
                    go.GetComponentInParent<Rigidbody>() != null)
                {
                    continue;
                }

                if (HasDynamicKeyword(go.name) || (go.transform.root != null && HasDynamicKeyword(go.transform.root.name)))
                {
                    continue;
                }

                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                {
                    GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
                    EditorUtility.SetDirty(go);
                    count++;
                }
            }
            return count;
        }

        private static bool HasDynamicKeyword(string name)
        {
            foreach (string kw in DynamicKeywords)
            {
                if (name.IndexOf(kw, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
#endif

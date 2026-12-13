#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrankToEleven.Editor
{
    public static class SetupSwarSystem
    {
        private const string AudioFolder = "Assets/Swar_Audio";

        private static readonly string[] PureNames = { "Sa", "Re", "Ga", "Ma", "Pa", "Dha", "Ni" };
        private static readonly string[] VikritNames = { "", "KomalRe", "KomalGa", "TivraMa", "", "KomalDha", "" };

        [MenuItem("Tools/Setup Swar System & Dial")]
        public static void Setup()
        {
            GameObject ellen = GameObject.Find("Ellen");
            if (ellen == null)
            {
                Debug.LogError("SetupSwarSystem: Could not find 'Ellen' GameObject in the currently open scene.");
                return;
            }

            CrankDialController dial = GetOrAddComponent<CrankDialController>(ellen);
            CrankHudUI hud = GetOrAddComponent<CrankHudUI>(ellen);
            SwarCombatController combat = GetOrAddComponent<SwarCombatController>(ellen);

            GameObject riffObj = GameObject.Find("The_Riff");
            Transform riffTransform = riffObj != null ? riffObj.transform : null;
            Transform firePoint = null;

            if (riffTransform != null)
            {
                firePoint = riffTransform.Find("FirePoint");
                if (firePoint == null)
                {
                    GameObject fpObj = new GameObject("FirePoint");
                    Undo.RegisterCreatedObjectUndo(fpObj, "Create The_Riff FirePoint");
                    fpObj.transform.SetParent(riffTransform, false);
                    fpObj.transform.localPosition = Vector3.zero;
                    firePoint = fpObj.transform;
                }
                dial.SetTheRiff(riffTransform);
            }
            else
            {
                Debug.LogWarning("SetupSwarSystem: 'The_Riff' not found in scene; FirePoint will default to Ellen.");
            }

            AudioClip[] pureClips = new AudioClip[7];
            AudioClip[] vikritClips = new AudioClip[7];
            AutoLinkAudioClips(pureClips, vikritClips);

            Undo.RecordObject(combat, "Wire Swar Combat Controller");
            combat.SetAudioClips(pureClips, vikritClips);
            combat.SetReferences(riffTransform, firePoint != null ? firePoint : ellen.transform, dial, hud);

            SerializedObject combatSo = new SerializedObject(combat);
            combatSo.ApplyModifiedProperties();

            EditorUtility.SetDirty(dial);
            EditorUtility.SetDirty(hud);
            EditorUtility.SetDirty(combat);
            EditorSceneManager.MarkSceneDirty(ellen.scene);

            int linkedCount = 0;
            for (int i = 0; i < 7; i++)
            {
                if (pureClips[i] != null) linkedCount++;
            }

            Debug.Log($"SetupSwarSystem: Wired SwarCombatController, CrankDialController, and CrankHudUI on Ellen ({linkedCount}/7 pure audio clips linked).");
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

        private static void AutoLinkAudioClips(AudioClip[] pureClips, AudioClip[] vikritClips)
        {
            if (!AssetDatabase.IsValidFolder(AudioFolder))
            {
                Debug.LogWarning($"SetupSwarSystem: Folder '{AudioFolder}' does not exist.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string fileName = Path.GetFileNameWithoutExtension(path);
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null) continue;

                bool isVikritFile = fileName.IndexOf("komal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    fileName.IndexOf("tivra", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isVikritFile)
                {
                    for (int i = 0; i < VikritNames.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(VikritNames[i]) &&
                            fileName.IndexOf(VikritNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            vikritClips[i] = clip;
                        }
                    }
                    continue;
                }

                for (int i = 0; i < PureNames.Length; i++)
                {
                    if (string.Equals(fileName, PureNames[i], StringComparison.OrdinalIgnoreCase) ||
                        fileName.IndexOf(PureNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (pureClips[i] == null || string.Equals(fileName, PureNames[i], StringComparison.OrdinalIgnoreCase))
                        {
                            pureClips[i] = clip;
                        }
                    }
                }
            }
        }
    }
}
#endif

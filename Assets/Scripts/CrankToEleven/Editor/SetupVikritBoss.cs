#if UNITY_EDITOR
using System.Collections.Generic;
using Gamekit3D;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrankToEleven.Editor
{
    public static class SetupVikritBoss
    {
        private const string GrenadierPrefabPath = "Assets/3DGamekit/Prefabs/Characters/Enemies/Grenadier/Grenadier.prefab";

        [MenuItem("Tools/Setup Vikrit Boss & HP System")]
        public static void Setup()
        {
            GameObject ellen = GameObject.Find("Ellen");
            if (ellen == null)
            {
                Debug.LogError("SetupVikritBoss: Could not find 'Ellen' GameObject in the currently open scene.");
                return;
            }

            SutradharHealthController health = GetOrAddComponent<SutradharHealthController>(ellen);
            SutradharHealthController.HideLegacyHeartUI();

            Damageable ellenDmg = ellen.GetComponent<Damageable>();
            if (ellenDmg != null)
            {
                Undo.RecordObject(ellenDmg, "Configure Sutradhar 1000 HP");
                ellenDmg.maxHitPoints = 1000;
                EditorUtility.SetDirty(ellenDmg);
            }

            CrankDialController dial = ellen.GetComponent<CrankDialController>();
            if (dial != null)
            {
                SerializedObject dialSo = new SerializedObject(dial);
                SerializedProperty overloadProp = dialSo.FindProperty("overloadDamage");
                if (overloadProp != null)
                {
                    overloadProp.intValue = 120;
                    dialSo.ApplyModifiedProperties();
                }
                EditorUtility.SetDirty(dial);
            }

            GameObject bossObj = AuditAndDeduplicateBoss(ellen.transform);
            if (bossObj == null)
            {
                Debug.LogError("SetupVikritBoss: Could not find or spawn a Grenadier boss.");
                return;
            }

            bossObj.name = "Vikrit_LordOfDiscord";

            Damageable bossDmg = bossObj.GetComponent<Damageable>();
            if (bossDmg != null)
            {
                Undo.RecordObject(bossDmg, "Configure Vikrit 2500 HP");
                bossDmg.maxHitPoints = 2500;
                bossDmg.isInvulnerable = false;
                EditorUtility.SetDirty(bossDmg);
            }

            VikritBossController vikrit = GetOrAddComponent<VikritBossController>(bossObj);
            vikrit.SetBossAggroRange(16f, 24f);

            SerializedObject vikritSo = new SerializedObject(vikrit);
            SerializedProperty aggroProp = vikritSo.FindProperty("bossAggroRange");
            SerializedProperty hideProp = vikritSo.FindProperty("bossHideRange");
            if (aggroProp != null) aggroProp.floatValue = 16f;
            if (hideProp != null) hideProp.floatValue = 24f;
            vikritSo.ApplyModifiedProperties();

            if (bossDmg != null)
            {
                if (bossDmg.onDamageMessageReceivers == null)
                {
                    bossDmg.onDamageMessageReceivers = new List<MonoBehaviour>();
                }
                if (!bossDmg.onDamageMessageReceivers.Contains(vikrit))
                {
                    bossDmg.onDamageMessageReceivers.Add(vikrit);
                }
                EditorUtility.SetDirty(bossDmg);
            }

            SwarCombatController combat = ellen.GetComponent<SwarCombatController>();
            CrankHudUI hud = ellen.GetComponent<CrankHudUI>();
            GameObject riffObj = GameObject.Find("The_Riff");
            RiffOrbFollower riff = riffObj != null ? riffObj.GetComponent<RiffOrbFollower>() : null;

            vikrit.SetPlayerReferences(ellen.transform, health, combat, hud, riff);

            EditorUtility.SetDirty(health);
            EditorUtility.SetDirty(vikrit);
            EditorUtility.SetDirty(bossObj);
            EditorSceneManager.MarkSceneDirty(ellen.scene);

            Debug.Log($"[VikritAudit] Single active boss confirmed: {bossObj.name} at {bossObj.transform.position}");
        }

        private static GameObject AuditAndDeduplicateBoss(Transform ellen)
        {
            var candidates = new List<GameObject>();

            foreach (VikritBossController v in Object.FindObjectsByType<VikritBossController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                AddUnique(candidates, v.gameObject);
            }

            foreach (GrenadierBehaviour g in Object.FindObjectsByType<GrenadierBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                AddUnique(candidates, g.gameObject);
            }

            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (go.scene.IsValid() && go.name == "Vikrit_LordOfDiscord")
                {
                    AddUnique(candidates, go);
                }
            }

            if (candidates.Count == 0)
            {
                return SpawnGrenadierBoss(ellen);
            }

            GameObject gateObj = GameObject.Find("Checkpoint_3_ArenaGate");
            GameObject chosen = candidates[0];

            if (gateObj != null)
            {
                float bestDist = float.MaxValue;
                foreach (GameObject c in candidates)
                {
                    float d = Vector3.Distance(GetVisualCenter(c), gateObj.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        chosen = c;
                    }
                }
            }
            else
            {
                // Prefer a real GrenadierBehaviour over an empty/fallback object
                foreach (GameObject c in candidates)
                {
                    if (c.GetComponent<GrenadierBehaviour>() != null)
                    {
                        chosen = c;
                        break;
                    }
                }
            }

            int removedCount = 0;
            foreach (GameObject c in candidates)
            {
                if (c != null && c != chosen)
                {
                    Undo.DestroyObjectImmediate(c);
                    removedCount++;
                }
            }

            if (removedCount > 0)
            {
                Debug.Log($"[VikritAudit] Removed {removedCount} duplicate boss GameObject(s) from scene.");
            }

            return chosen;
        }

        private static void AddUnique(List<GameObject> list, GameObject go)
        {
            if (go != null && !list.Contains(go))
            {
                list.Add(go);
            }
        }

        private static Vector3 GetVisualCenter(GameObject go)
        {
            Renderer r = go.GetComponentInChildren<Renderer>();
            if (r != null) return r.bounds.center;
            Collider col = go.GetComponentInChildren<Collider>();
            if (col != null) return col.bounds.center;
            return go.transform.position;
        }

        private static GameObject SpawnGrenadierBoss(Transform ellen)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GrenadierPrefabPath);
            if (prefab == null) return null;

            Vector3 spawnPos = ellen.position + ellen.forward * 28f;
            if (Physics.Raycast(spawnPos + Vector3.up * 10f, Vector3.down, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore))
            {
                spawnPos = hit.point;
            }

            GameObject spawned = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            spawned.transform.position = spawnPos;
            spawned.transform.LookAt(new Vector3(ellen.position.x, spawnPos.y, ellen.position.z));
            Undo.RegisterCreatedObjectUndo(spawned, "Spawn Vikrit Boss");
            return spawned;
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

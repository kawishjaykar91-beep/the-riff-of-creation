#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrankToEleven.Editor
{
    public static class SetupCheckpoints
    {
        [MenuItem("Tools/Setup Checkpoints & Boss Range")]
        public static void Setup()
        {
            GameObject ellen = GameObject.Find("Ellen");
            if (ellen == null)
            {
                Debug.LogError("SetupCheckpoints: Could not find 'Ellen' GameObject in the currently open scene.");
                return;
            }

            SutradharHealthController health = ellen.GetComponent<SutradharHealthController>();
            CrankHudUI hud = ellen.GetComponent<CrankHudUI>();
            VikritBossController vikrit = Object.FindFirstObjectByType<VikritBossController>();

            Vector3 bossPos = ellen.transform.position + ellen.transform.forward * 55f;
            if (vikrit != null)
            {
                vikrit.SetBossAggroRange(16f, 24f);
                SerializedObject vikritSo = new SerializedObject(vikrit);
                SerializedProperty aggroProp = vikritSo.FindProperty("bossAggroRange");
                SerializedProperty hideProp = vikritSo.FindProperty("bossHideRange");
                if (aggroProp != null) aggroProp.floatValue = 16f;
                if (hideProp != null) hideProp.floatValue = 24f;
                vikritSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(vikrit);

                bossPos = vikrit.GetBossCenterWorldPosition();
            }
            else
            {
                Debug.LogWarning("SetupCheckpoints: VikritBossController not found in scene; using default arena position.");
            }

            GameObject shrineObj = GameObject.Find("TheRiff_ShrineBeacon");
            if (shrineObj == null) shrineObj = GameObject.Find("The_Riff");
            Vector3 shrinePos = shrineObj != null
                ? shrineObj.transform.position
                : ellen.transform.position + ellen.transform.forward * 13.5f;

            Vector3 toBoss = bossPos - shrinePos;
            toBoss.y = 0f;
            if (toBoss.sqrMagnitude < 0.01f) toBoss = ellen.transform.forward;
            toBoss.Normalize();

            Vector3 cp1Pos = SnapToGround(shrinePos + Vector3.Cross(Vector3.up, toBoss).normalized * 2.5f);
            Vector3 cp3Pos = SnapToGround(bossPos - toBoss * 20f);
            Vector3 cp2Pos = SnapToGround(Vector3.Lerp(cp1Pos, cp3Pos, 0.5f));

            Quaternion lookAtBoss = Quaternion.LookRotation(toBoss, Vector3.up);

            CreateOrUpdateCheckpoint("Checkpoint_1_Shrine", cp1Pos, lookAtBoss, ellen.transform, health, hud);
            CreateOrUpdateCheckpoint("Checkpoint_2_MidPath", cp2Pos, lookAtBoss, ellen.transform, health, hud);
            CreateOrUpdateCheckpoint("Checkpoint_3_ArenaGate", cp3Pos, lookAtBoss, ellen.transform, health, hud);

            EditorSceneManager.MarkSceneDirty(ellen.scene);
            Debug.Log("SetupCheckpoints: Placed 3 Resonance Checkpoints and set Vikrit bossAggroRange = 12m.");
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
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            GameObject cpObj = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(cpObj, "Create " + name);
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
    }
}
#endif

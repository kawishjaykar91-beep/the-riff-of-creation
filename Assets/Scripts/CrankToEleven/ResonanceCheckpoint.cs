using Gamekit3D;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrankToEleven
{
    public class ResonanceCheckpoint : MonoBehaviour
    {
        public static Vector3 activeCheckpointPos;
        public static Quaternion activeCheckpointRot;
        public static bool hasCheckpoint;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            hasCheckpoint = false;
            activeCheckpointPos = Vector3.zero;
            activeCheckpointRot = Quaternion.identity;
        }

        public static void InitializeSpawn(Vector3 pos, Quaternion rot)
        {
            if (!hasCheckpoint)
            {
                activeCheckpointPos = pos;
                activeCheckpointRot = rot;
                hasCheckpoint = true;
            }
        }

        [SerializeField] private float activationRadius = 3.5f;
        [SerializeField] private float healAmount = 250f;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private SutradharHealthController playerHealth;
        [SerializeField] private CrankHudUI hudUI;
        [SerializeField] private AudioClip chimeClip;

        private bool isActivated;
        private Light beaconLight;
        private MeshRenderer pillarRenderer;
        private MeshRenderer ringRenderer;
        private AudioSource audioSource;

        private void Awake()
        {
            ResolvePlayer();
            EnsureVisuals();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.25f;
        }

        private void Update()
        {
            if (isActivated) return;
            ResolvePlayer();
            if (playerTransform == null) return;

            float dist = Vector3.Distance(playerTransform.position, transform.position);
            if (dist <= activationRadius)
            {
                ActivateCheckpoint();
            }
        }

        public void SetReferences(Transform player, SutradharHealthController health, CrankHudUI hud)
        {
            playerTransform = player;
            playerHealth = health;
            hudUI = hud;
        }

        private void ResolvePlayer()
        {
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.Find("Sutradhar") ?? GameObject.Find("Ellen");
                if (playerObj == null)
                {
                    PlayerController pc = FindFirstObjectByType<PlayerController>();
                    if (pc != null) playerObj = pc.gameObject;
                }
                if (playerObj != null) playerTransform = playerObj.transform;
            }
            if (playerTransform != null)
            {
                if (playerHealth == null) playerHealth = playerTransform.GetComponent<SutradharHealthController>();
                if (hudUI == null) hudUI = playerTransform.GetComponent<CrankHudUI>();
            }
        }

        private void ActivateCheckpoint()
        {
            isActivated = true;
            activeCheckpointPos = transform.position;
            activeCheckpointRot = transform.rotation;
            hasCheckpoint = true;

            SetVisualState(true);

            if (chimeClip != null && audioSource != null)
            {
                audioSource.PlayOneShot(chimeClip, 0.8f);
            }

            playerHealth?.Heal(healAmount);
            hudUI?.ShowComboBanner("RESONANCE CHECKPOINT SAVED", new Color(0.35f, 0.95f, 1f), 2.2f);
        }

        private void EnsureVisuals()
        {
            Transform existingRing = transform.Find("Checkpoint_LotusRing");
            Transform existingPillar = transform.Find("Checkpoint_Pillar");
            if (existingRing != null && existingPillar != null)
            {
                ringRenderer = existingRing.GetComponent<MeshRenderer>();
                pillarRenderer = existingPillar.GetComponent<MeshRenderer>();
                beaconLight = GetComponentInChildren<Light>();
                SetVisualState(isActivated);
                return;
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            GameObject ringObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringObj.name = "Checkpoint_LotusRing";
            ringObj.transform.SetParent(transform, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ringObj.transform.localScale = new Vector3(2.4f, 0.04f, 2.4f);
            DestroyImmediateSafe(ringObj.GetComponent<Collider>());
            ringRenderer = ringObj.GetComponent<MeshRenderer>();
            ringRenderer.sharedMaterial = new Material(lit) { name = "Checkpoint_Ring_Mat" };

            GameObject pillarObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillarObj.name = "Checkpoint_Pillar";
            pillarObj.transform.SetParent(transform, false);
            pillarObj.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            pillarObj.transform.localScale = new Vector3(0.28f, 2.2f, 0.28f);
            DestroyImmediateSafe(pillarObj.GetComponent<Collider>());
            pillarRenderer = pillarObj.GetComponent<MeshRenderer>();
            Material pMat = new Material(unlit) { name = "Checkpoint_Pillar_Mat" };
            pMat.SetFloat("_Surface", 1f);
            pMat.renderQueue = (int)RenderQueue.Transparent;
            pillarRenderer.sharedMaterial = pMat;
            pillarRenderer.shadowCastingMode = ShadowCastingMode.Off;

            beaconLight = gameObject.AddComponent<Light>();
            beaconLight.type = LightType.Point;
            beaconLight.range = 6f;

            SetVisualState(isActivated);
        }

        private void SetVisualState(bool activated)
        {
            Color cyanGold = activated ? new Color(1f, 0.86f, 0.22f) : new Color(0.25f, 0.88f, 0.95f);

            if (ringRenderer != null && ringRenderer.sharedMaterial != null)
            {
                ringRenderer.sharedMaterial.SetColor("_BaseColor", cyanGold);
                ringRenderer.sharedMaterial.EnableKeyword("_EMISSION");
                ringRenderer.sharedMaterial.SetColor("_EmissionColor", cyanGold * (activated ? 1.8f : 1.0f));
            }

            if (pillarRenderer != null && pillarRenderer.sharedMaterial != null)
            {
                Color pCol = cyanGold;
                pCol.a = activated ? 0.42f : 0.22f;
                pillarRenderer.sharedMaterial.SetColor("_BaseColor", pCol);
                pillarRenderer.sharedMaterial.SetColor("_Color", pCol);
            }

            if (beaconLight != null)
            {
                beaconLight.color = cyanGold;
                beaconLight.intensity = activated ? 2.4f : 1.3f;
            }
        }

        private static void DestroyImmediateSafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}

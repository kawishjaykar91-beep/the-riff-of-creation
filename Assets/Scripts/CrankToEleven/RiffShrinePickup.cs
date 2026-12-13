using Gamekit3D;
using UnityEngine;

namespace CrankToEleven
{
    [RequireComponent(typeof(SphereCollider))]
    public class RiffShrinePickup : MonoBehaviour
    {
        [SerializeField] private float pickupRadius = 3.5f;
        [SerializeField] private RiffOrbFollower orbFollower;
        [SerializeField] private GameObject shrineVisuals;
        [SerializeField] private SwarCombatController combatController;
        [SerializeField] private CrankHudUI hudUI;
        [SerializeField] private Transform playerTransform;

        private void Awake()
        {
            SphereCollider col = GetComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = pickupRadius;

            if (orbFollower == null) orbFollower = GetComponent<RiffOrbFollower>();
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
                if (combatController == null) combatController = playerTransform.GetComponent<SwarCombatController>();
                if (hudUI == null) hudUI = playerTransform.GetComponent<CrankHudUI>();
            }
        }

        private void Update()
        {
            if (orbFollower == null || orbFollower.isUnlocked || playerTransform == null)
            {
                return;
            }

            float dist = Vector3.Distance(playerTransform.position, transform.position);
            if (dist <= pickupRadius && (Input.GetKeyDown(KeyCode.E) || dist <= pickupRadius * 0.85f))
            {
                AwakenRiff();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (orbFollower == null || orbFollower.isUnlocked)
            {
                return;
            }

            if (IsPlayerCollider(other))
            {
                AwakenRiff();
            }
        }

        public void SetReferences(
            RiffOrbFollower orb,
            GameObject visuals,
            SwarCombatController combat,
            CrankHudUI hud,
            Transform player)
        {
            orbFollower = orb;
            shrineVisuals = visuals;
            combatController = combat;
            hudUI = hud;
            playerTransform = player;
        }

        private bool IsPlayerCollider(Collider other)
        {
            if (playerTransform != null)
            {
                return other.transform == playerTransform || other.transform.IsChildOf(playerTransform);
            }
            return other.GetComponentInParent<SwarCombatController>() != null;
        }

        private void AwakenRiff()
        {
            if (orbFollower != null)
            {
                orbFollower.Unlock(playerTransform);
            }

            if (shrineVisuals != null)
            {
                shrineVisuals.SetActive(false);
            }

            if (combatController != null)
            {
                combatController.OnRiffUnlocked();
            }

            if (hudUI != null)
            {
                hudUI.SetMissionObjective("Defeat the Discordant Forces");
                hudUI.ShowComboBanner(
                    "THE RIFF AWAKENED — Resonance Restored! Press [R] to switch Staff / The Riff",
                    new Color(1f, 0.86f, 0.22f),
                    3.5f);
            }
        }
    }
}

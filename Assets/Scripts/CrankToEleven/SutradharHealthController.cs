using System;
using System.Collections;
using Gamekit3D;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrankToEleven
{
    public class SutradharHealthController : MonoBehaviour
    {
        [SerializeField] private float maxHP = 1000f;
        [SerializeField] private float postHitGraceCooldown = 0.45f;
        [SerializeField] private Damageable ellenDamageable;
        [SerializeField] private CrankHudUI hudUI;

        private float currentHP;
        private int lastObservedDamageableHP;
        private float graceTimer;
        private bool isDead;
        private Coroutine shakeCoroutine;

        public float MaxHP => maxHP;
        public float CurrentHP => currentHP;
        public bool IsDead => isDead;

        public event Action<float, float> OnHealthChanged;
        public event Action OnPlayerDied;

        private void Awake()
        {
            if (ellenDamageable == null) ellenDamageable = GetComponent<Damageable>();
            if (hudUI == null) hudUI = GetComponent<CrankHudUI>();

            HideLegacyHeartUI();

            currentHP = maxHP;
            if (ellenDamageable != null)
            {
                ellenDamageable.maxHitPoints = Mathf.RoundToInt(maxHP);
                ellenDamageable.ResetDamage();
                ellenDamageable.isInvulnerable = false;
                lastObservedDamageableHP = ellenDamageable.currentHitPoints;
            }
        }

        private void Start()
        {
            HideLegacyHeartUI();
            ResonanceCheckpoint.InitializeSpawn(transform.position, transform.rotation);
            if (ellenDamageable != null)
            {
                ellenDamageable.maxHitPoints = Mathf.RoundToInt(maxHP);
                ellenDamageable.ResetDamage();
                ellenDamageable.isInvulnerable = false;
                lastObservedDamageableHP = ellenDamageable.currentHitPoints;
            }
            currentHP = maxHP;
            OnHealthChanged?.Invoke(currentHP, maxHP);
            hudUI?.UpdateSutradharHealth(currentHP, maxHP, false);
        }

        private void Update()
        {
            if (graceTimer > 0f)
            {
                graceTimer -= Time.deltaTime;
            }
        }

        private void LateUpdate()
        {
            if (isDead || ellenDamageable == null) return;

            if (ellenDamageable.currentHitPoints < lastObservedDamageableHP)
            {
                int rawDrop = lastObservedDamageableHP - ellenDamageable.currentHitPoints;
                lastObservedDamageableHP = ellenDamageable.currentHitPoints;
                ellenDamageable.isInvulnerable = false;

                if (rawDrop > 0 && rawDrop <= 10)
                {
                    float scaled = EstimateNativeEnemyDamage();
                    TakeDamage(scaled, "Enemy Hit");
                }
                else if (rawDrop > 10)
                {
                    TakeDamage(rawDrop, "Damageable");
                }
            }
        }

        public void TakeDamage(int amount, Vector3 knockbackDir = default)
        {
            TakeDamage((float)amount, "Attack", knockbackDir);
        }

        public void TakeDamage(float damageAmount, string sourceName, Vector3 knockbackDir = default)
        {
            if (isDead || damageAmount <= 0f || graceTimer > 0f) return;

            graceTimer = postHitGraceCooldown;
            currentHP = Mathf.Max(0f, currentHP - damageAmount);

            if (knockbackDir.sqrMagnitude > 0.01f)
            {
                CharacterController cc = GetComponent<CharacterController>();
                if (cc != null && cc.enabled)
                {
                    cc.Move(knockbackDir.normalized * 0.65f);
                }
            }

            if (shakeCoroutine != null) StopCoroutine(shakeCoroutine);
            shakeCoroutine = StartCoroutine(CameraShakeCoroutine(0.22f, 0.14f));

            OnHealthChanged?.Invoke(currentHP, maxHP);
            hudUI?.UpdateSutradharHealth(currentHP, maxHP, true);

            if (currentHP <= 0f && !isDead)
            {
                isDead = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Time.timeScale = 0f;
                OnPlayerDied?.Invoke();
                hudUI?.ShowDeathOverlay();
            }
        }

        public void Heal(float amount)
        {
            if (isDead || amount <= 0f) return;
            currentHP = Mathf.Min(maxHP, currentHP + amount);
            OnHealthChanged?.Invoke(currentHP, maxHP);
            hudUI?.UpdateSutradharHealth(currentHP, maxHP, false);
        }

        public void RespawnAtCheckpoint()
        {
            Time.timeScale = 1f;
            isDead = false;
            graceTimer = 0.5f;
            currentHP = maxHP;

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            if (ResonanceCheckpoint.hasCheckpoint)
            {
                transform.position = ResonanceCheckpoint.activeCheckpointPos;
                transform.rotation = ResonanceCheckpoint.activeCheckpointRot;
            }

            if (cc != null) cc.enabled = true;

            if (ellenDamageable != null)
            {
                ellenDamageable.ResetDamage();
                ellenDamageable.isInvulnerable = false;
                lastObservedDamageableHP = ellenDamageable.currentHitPoints;
            }

            GetComponent<CrankDialController>()?.ResetDialToOne();
            GetComponent<SwarCombatController>()?.ResetForRespawn();

            foreach (VikritBossController vikrit in FindObjectsByType<VikritBossController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                vikrit?.ResetBossForRespawn();
            }

            GameObject riffObj = GameObject.Find("The_Riff");
            if (riffObj != null)
            {
                RiffOrbFollower orb = riffObj.GetComponent<RiffOrbFollower>();
                if (orb != null && orb.isUnlocked)
                {
                    orb.SnapToShoulder();
                }
            }

            hudUI?.HideDeathOverlay();
            hudUI?.UpdateSutradharHealth(currentHP, maxHP, false);
            OnHealthChanged?.Invoke(currentHP, maxHP);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        public void RetryScene()
        {
            RespawnAtCheckpoint();
        }

        private float EstimateNativeEnemyDamage()
        {
            Collider[] nearby = Physics.OverlapSphere(transform.position, 10f, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider col in nearby)
            {
                if (col.GetComponentInParent<VikritBossController>() != null)
                {
                    return UnityEngine.Random.Range(120f, 181f);
                }
            }
            return UnityEngine.Random.Range(60f, 91f);
        }

        private IEnumerator CameraShakeCoroutine(float duration, float magnitude)
        {
            Camera cam = Camera.main;
            if (cam == null) yield break;

            Transform camTransform = cam.transform;
            Vector3 previousOffset = Vector3.zero;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                camTransform.localPosition -= previousOffset;
                float damper = 1f - (elapsed / duration);
                previousOffset = UnityEngine.Random.insideUnitSphere * (magnitude * damper);
                camTransform.localPosition += previousOffset;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            camTransform.localPosition -= previousOffset;
        }

        public static void HideLegacyHeartUI()
        {
            HealthUI[] legacyUIs = FindObjectsByType<HealthUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (HealthUI ui in legacyUIs)
            {
                if (ui == null) continue;
                ui.enabled = false;
                ui.gameObject.SetActive(false);
            }

            DialogueCanvasController[] dialogueUIs = FindObjectsByType<DialogueCanvasController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (DialogueCanvasController d in dialogueUIs)
            {
                if (d == null) continue;
                d.enabled = false;
                d.gameObject.SetActive(false);
            }
        }
    }
}

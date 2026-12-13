using System.Collections;
using System.Collections.Generic;
using Gamekit3D;
using Gamekit3D.Message;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrankToEleven
{
    public class VikritBossController : MonoBehaviour, IMessageReceiver
    {
        private static readonly SwarType[] Phase1Vulnerabilities =
        {
            SwarType.Re, SwarType.Ma, SwarType.Dha
        };

        [Header("Boss Stats")]
        [SerializeField] private string bossTitle = "VIKRIT \u2014 LORD OF DISCORD";
        [SerializeField] private float maxHP = 2500f;
        [SerializeField] private float bossAggroRange = 16f;
        [SerializeField] private float bossHideRange = 24f;
        [SerializeField] private float phase1AttackCooldown = 4.5f;
        [SerializeField] private float phase2AttackCooldown = 3.0f;

        [Header("References")]
        [SerializeField] private Damageable bossDamageable;
        [SerializeField] private Transform playerTransform;
        [SerializeField] private SutradharHealthController playerHealth;
        [SerializeField] private SwarCombatController playerCombat;
        [SerializeField] private CrankHudUI hudUI;
        [SerializeField] private RiffOrbFollower theRiff;
        [SerializeField] private AudioClip hitClip;

        private float currentHP;
        private int lastObservedDamageableHP;
        private bool isDead;
        private bool hudVisible;

        // Phase & Shield state
        private bool isPhase2;
        private bool shieldActive = true;
        private float shieldCycleTimer = 10f;
        private int vulnerabilityIndex;
        private float vulnerableTimer;

        // Ability state
        private float attackCooldownTimer = 2.5f;
        private int nextAbilityIndex;

        // Aura & Visuals
        private Light auraLight;
        private LineRenderer auraRing;
        private ParticleSystem auraParticles;
        private AudioSource bossAudio;
        private Coroutine hitFlashCoroutine;
        private Color baseAccentColor = new Color(0.55f, 0f, 1f);
        private readonly List<Renderer> bossRenderers = new List<Renderer>();
        private readonly List<GameObject> activeProjectiles = new List<GameObject>();

        private static VikritBossController activeHudOwner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticHudOwner()
        {
            activeHudOwner = null;
        }

        public string BossTitle => bossTitle;
        public float MaxHP => maxHP;
        public float CurrentHP => currentHP;
        public bool IsDead => isDead;

        private void Awake()
        {
            if (bossDamageable == null) bossDamageable = GetComponent<Damageable>();

            bossAudio = GetComponent<AudioSource>();
            if (bossAudio == null) bossAudio = gameObject.AddComponent<AudioSource>();
            bossAudio.playOnAwake = false;
            bossAudio.spatialBlend = 0.5f;

            ResolvePlayerReferences();
            RegisterDamageReceiver();

            if (bossDamageable != null)
            {
                bossDamageable.maxHitPoints = Mathf.RoundToInt(maxHP);
                bossDamageable.ResetDamage();
                bossDamageable.isInvulnerable = false;
                lastObservedDamageableHP = bossDamageable.currentHitPoints;
            }

            currentHP = maxHP;
            SetupDiscordVisuals();
        }

        private void Start()
        {
            ResolvePlayerReferences();
            RegisterDamageReceiver();

            if (bossDamageable != null)
            {
                bossDamageable.maxHitPoints = Mathf.RoundToInt(maxHP);
                bossDamageable.ResetDamage();
                bossDamageable.isInvulnerable = false;
                lastObservedDamageableHP = bossDamageable.currentHitPoints;
            }

            currentHP = maxHP;
            isDead = false;
            hudVisible = false;
            hudUI?.SetBossBarVisible(false);
            UpdateAuraAppearance();
            RefreshBossHud();
        }

        private void Update()
        {
            if (isDead) return;

            ResolvePlayerReferences();
            if (bossDamageable != null && bossDamageable.isInvulnerable)
            {
                bossDamageable.isInvulnerable = false;
            }

            CheckNativeDamageableDrop();
            UpdateHudVisibility();
            UpdateShieldAndPhases();
            UpdateAuraAnimation();
            UpdateAbilities();

            if (hudVisible)
            {
                RefreshBossHud();
            }
        }

        public void OnReceiveMessage(MessageType type, object sender, object data)
        {
            if (isDead || type != MessageType.DAMAGED) return;
            if (data is Damageable.DamageMessage msg)
            {
                if (msg.damager is SwarCombatController) return;
                if (msg.amount > 0)
                {
                    float mult = shieldActive ? (isPhase2 ? 0.10f : 0.25f) : (vulnerableTimer > 0f ? 1.5f : 1f);
                    float meleeDmg = Mathf.Max(20f, msg.amount * 35f * mult);
                    ApplyBossDamage(meleeDmg);
                }
            }
        }

        public void ConfigureBoss(string title, float hp, float aggroRange = 16f, float hideRange = 24f)
        {
            bossTitle = title;
            maxHP = hp;
            currentHP = hp;
            SetBossAggroRange(aggroRange, hideRange);
        }

        public void SetBossAggroRange(float aggroRange, float hideRange = 24f)
        {
            bossAggroRange = aggroRange;
            bossHideRange = Mathf.Max(aggroRange + 6f, hideRange);
        }

        public void ResetBossForRespawn()
        {
            StopAllCoroutines();
            ClearActiveProjectiles();

            isDead = false;
            isPhase2 = false;
            shieldActive = true;
            vulnerableTimer = 0f;
            shieldCycleTimer = 10f;
            vulnerabilityIndex = 0;
            attackCooldownTimer = 2.5f;
            currentHP = maxHP;
            hudVisible = false;

            if (bossDamageable != null)
            {
                bossDamageable.ResetDamage();
                bossDamageable.isInvulnerable = false;
                lastObservedDamageableHP = bossDamageable.currentHitPoints;
            }

            baseAccentColor = new Color(0.55f, 0f, 1f);
            TintBossMaterials(baseAccentColor);
            UpdateAuraAppearance();
            RefreshBossHud();
            hudUI?.SetBossBarVisible(false);
        }

        public Vector3 GetBossCenterWorldPosition()
        {
            for (int i = 0; i < bossRenderers.Count; i++)
            {
                Renderer r = bossRenderers[i];
                if (r != null && r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer))
                {
                    return r.bounds.center;
                }
            }

            CharacterController cc = GetComponent<CharacterController>();
            if (cc != null && cc.enabled)
            {
                return cc.bounds.center;
            }

            Collider col = GetComponentInChildren<Collider>();
            if (col != null && col.enabled)
            {
                return col.bounds.center;
            }

            return transform.position;
        }

        public void SetPlayerReferences(
            Transform player,
            SutradharHealthController health,
            SwarCombatController combat,
            CrankHudUI hud,
            RiffOrbFollower riff)
        {
            playerTransform = player;
            playerHealth = health;
            playerCombat = combat;
            hudUI = hud;
            theRiff = riff;
        }

        public void TakeMusicalDamage(float damage, SwarType activeSwar, bool isVikrit, bool isFullCrank)
        {
            if (isDead) return;
            if (bossDamageable != null) bossDamageable.isInvulnerable = false;

            if (!isPhase2 && shieldActive && !isVikrit && activeSwar == GetCurrentVulnerability())
            {
                ShatterShield(250f, 5f, $"SHIELD SHATTERED! ({SwarDatabase.Get(activeSwar).PureName} Resonance)");
                return;
            }

            if (isPhase2 && shieldActive && isFullCrank)
            {
                ShatterShield(350f, 6f, "DISSONANCE BARRIER SHATTERED! (Full Crank)");
                return;
            }

            float multiplier = 1f;
            if (shieldActive)
            {
                multiplier = isPhase2 ? 0.10f : 0.25f;
            }
            else if (vulnerableTimer > 0f)
            {
                multiplier = 1.5f;
            }

            float finalDamage = Mathf.Max(15f, damage * 14f * multiplier);
            ApplyBossDamage(finalDamage);
        }

        public void OnComboHit(ComboType combo)
        {
            if (isDead) return;

            if (combo == ComboType.Chord && !isPhase2 && shieldActive)
            {
                ShatterShield(250f, 5f, "SHIELD SHATTERED! (Sa-Pa Chord)");
            }
            else if (combo == ComboType.Descent)
            {
                OnDescentCounter();
            }
        }

        public void OnDescentCounter()
        {
            if (isDead) return;
            ApplyBossDamage(180f);
            hudUI?.ShowComboBanner("DESCENT COUNTER! Vikrit Staggered", new Color(0.45f, 0.85f, 1f), 1.6f);
        }

        private void RegisterDamageReceiver()
        {
            if (bossDamageable == null) return;
            if (bossDamageable.onDamageMessageReceivers == null)
            {
                bossDamageable.onDamageMessageReceivers = new List<MonoBehaviour>();
            }
            if (!bossDamageable.onDamageMessageReceivers.Contains(this))
            {
                bossDamageable.onDamageMessageReceivers.Add(this);
            }
        }

        private void CheckNativeDamageableDrop()
        {
            if (bossDamageable == null) return;
            if (bossDamageable.currentHitPoints < lastObservedDamageableHP)
            {
                int rawDrop = lastObservedDamageableHP - bossDamageable.currentHitPoints;
                lastObservedDamageableHP = bossDamageable.currentHitPoints;

                if (rawDrop > 0 && rawDrop <= 10)
                {
                    float mult = shieldActive ? (isPhase2 ? 0.10f : 0.25f) : (vulnerableTimer > 0f ? 1.5f : 1f);
                    float scaled = Mathf.Max(15f, rawDrop * 25f * mult);
                    ApplyBossDamage(scaled);
                }
            }
        }

        private void ApplyBossDamage(float amount)
        {
            if (isDead || amount <= 0f) return;

            currentHP = Mathf.Max(0f, currentHP - amount);
            if (bossDamageable != null)
            {
                lastObservedDamageableHP = bossDamageable.currentHitPoints;
            }

            if (hitClip != null && bossAudio != null)
            {
                bossAudio.PlayOneShot(hitClip, 0.7f);
            }

            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(FlashHitTint());

            if (!isPhase2 && currentHP > 0f && currentHP <= maxHP * 0.5f)
            {
                EnterPhase2();
            }

            RefreshBossHud();

            if (currentHP <= 0f)
            {
                StartCoroutine(VictoryFinaleCoroutine());
            }
        }

        private void ShatterShield(float bonusDamage, float stunSeconds, string banner)
        {
            shieldActive = false;
            vulnerableTimer = stunSeconds;
            UpdateAuraAppearance();
            hudUI?.ShowComboBanner(banner, new Color(1f, 0.85f, 0.2f), 2.2f);
            ApplyBossDamage(bonusDamage);
        }

        private void EnterPhase2()
        {
            isPhase2 = true;
            shieldActive = true;
            vulnerableTimer = 0f;
            attackCooldownTimer = 1.5f;
            baseAccentColor = new Color(1f, 0.12f, 0.25f);
            TintBossMaterials(baseAccentColor);
            UpdateAuraAppearance();
            hudUI?.ShowComboBanner("VIKRIT ENRAGED \u2014 PHASE 2: Over-Cranked Dissonance Barrier!", new Color(1f, 0.2f, 0.3f), 3.0f);
            RefreshBossHud();
        }

        private void UpdateHudVisibility()
        {
            if (hudUI == null || playerTransform == null) return;

            if (isDead || currentHP <= 0f)
            {
                if (hudVisible)
                {
                    hudVisible = false;
                    if (activeHudOwner == this)
                    {
                        activeHudOwner = null;
                        hudUI.SetBossBarVisible(false);
                    }
                }
                return;
            }

            Vector3 bossCenter = GetBossCenterWorldPosition();
            float horizDist = Vector2.Distance(
                new Vector2(playerTransform.position.x, playerTransform.position.z),
                new Vector2(bossCenter.x, bossCenter.z));

            if (!hudVisible && horizDist <= bossAggroRange)
            {
                hudVisible = true;
                activeHudOwner = this;
                hudUI.SetBossBarVisible(true);
                RefreshBossHud();
            }
            else if (hudVisible && horizDist > bossHideRange)
            {
                hudVisible = false;
                if (activeHudOwner == this)
                {
                    activeHudOwner = null;
                    hudUI.SetBossBarVisible(false);
                }
            }
        }

        private void UpdateShieldAndPhases()
        {
            if (!shieldActive)
            {
                vulnerableTimer -= Time.deltaTime;
                if (vulnerableTimer <= 0f)
                {
                    shieldActive = true;
                    shieldCycleTimer = 10f;
                    UpdateAuraAppearance();
                    RefreshBossHud();
                }
            }
            else if (!isPhase2)
            {
                shieldCycleTimer -= Time.deltaTime;
                if (shieldCycleTimer <= 0f)
                {
                    shieldCycleTimer = 10f;
                    vulnerabilityIndex = (vulnerabilityIndex + 1) % Phase1Vulnerabilities.Length;
                    UpdateAuraAppearance();
                    RefreshBossHud();
                }
            }
        }

        private void UpdateAbilities()
        {
            if (playerTransform == null || !hudVisible) return;
            if (!shieldActive && vulnerableTimer > 0f) return;

            Vector3 bossCenter = GetBossCenterWorldPosition();
            float horizDist = Vector2.Distance(
                new Vector2(playerTransform.position.x, playerTransform.position.z),
                new Vector2(bossCenter.x, bossCenter.z));

            if (horizDist > bossHideRange) return;

            attackCooldownTimer -= Time.deltaTime;
            if (attackCooldownTimer > 0f) return;

            attackCooldownTimer = isPhase2 ? phase2AttackCooldown : phase1AttackCooldown;

            int abilityCount = isPhase2 ? 4 : 3;
            int chosen = nextAbilityIndex % abilityCount;
            nextAbilityIndex++;

            switch (chosen)
            {
                case 0:
                    StartCoroutine(AbilityShockwaveRing());
                    break;
                case 1:
                    AbilityOrbBarrage();
                    break;
                case 2:
                    StartCoroutine(AbilitySilencePulse());
                    break;
                case 3:
                    StartCoroutine(AbilityCataclysmicSlam());
                    break;
            }
        }

        private IEnumerator AbilityShockwaveRing()
        {
            Vector3 center = GetBossCenterWorldPosition();
            GameObject ringObj = new GameObject("Vikrit_ShockwaveRing");
            ringObj.transform.position = new Vector3(center.x, transform.position.y + 0.25f, center.z);

            LineRenderer lr = CreateRingRenderer(ringObj, new Color(0.75f, 0.1f, 0.95f), 0.26f, 48);
            const float maxRadius = 18f;
            const float duration = 1.4f;
            float elapsed = 0f;
            bool hitPlayer = false;

            while (elapsed < duration && !isDead)
            {
                float t = elapsed / duration;
                float radius = Mathf.Lerp(1.2f, maxRadius, t);
                DrawCircle(lr, ringObj.transform.position, radius, 48);

                if (!hitPlayer && playerTransform != null && playerHealth != null)
                {
                    float xzDist = Vector2.Distance(
                        new Vector2(playerTransform.position.x, playerTransform.position.z),
                        new Vector2(ringObj.transform.position.x, ringObj.transform.position.z));
                    float heightAbove = playerTransform.position.y - transform.position.y;

                    if (Mathf.Abs(xzDist - radius) <= 1.35f && heightAbove < 0.9f)
                    {
                        hitPlayer = true;
                        Vector3 push = playerTransform.position - ringObj.transform.position;
                        push.y = 0f;
                        playerHealth.TakeDamage(160f, "Discordant Shockwave Ring", push.normalized);
                    }
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            Destroy(ringObj);
        }

        private void AbilityOrbBarrage()
        {
            if (playerTransform == null) return;
            int count = isPhase2 ? 5 : 3;
            Vector3 origin = GetBossCenterWorldPosition() + Vector3.up * 0.6f;
            Vector3 toPlayer = (playerTransform.position + Vector3.up * 1.0f - origin).normalized;

            for (int i = 0; i < count; i++)
            {
                float angle = (i - (count - 1) * 0.5f) * 18f;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * toPlayer;

                GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Vikrit_DissonantOrb";
                orb.transform.position = origin + dir * 1.1f;
                orb.transform.localScale = Vector3.one * 0.45f;
                Destroy(orb.GetComponent<Collider>());

                MeshRenderer mr = orb.GetComponent<MeshRenderer>();
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                Material mat = new Material(lit);
                Color violet = new Color(0.75f, 0.12f, 1f);
                mat.SetColor("_BaseColor", violet);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", violet * 2.4f);
                mr.sharedMaterial = mat;

                activeProjectiles.Add(orb);
                StartCoroutine(DriveOrbProjectile(orb, dir));
            }
        }

        private IEnumerator DriveOrbProjectile(GameObject orb, Vector3 initialDir)
        {
            Vector3 dir = initialDir.normalized;
            float speed = isPhase2 ? 12.5f : 9.5f;
            float life = 4.5f;

            while (life > 0f && orb != null && !isDead)
            {
                if (playerTransform != null)
                {
                    Vector3 targetPos = playerTransform.position + Vector3.up * 1.0f;
                    Vector3 desired = (targetPos - orb.transform.position).normalized;
                    dir = Vector3.Slerp(dir, desired, Time.deltaTime * 2.0f).normalized;

                    if (Vector3.Distance(orb.transform.position, targetPos) <= 1.2f)
                    {
                        playerHealth?.TakeDamage(120f, "Dissonant Orb", dir);
                        break;
                    }
                }

                orb.transform.position += dir * (speed * Time.deltaTime);
                life -= Time.deltaTime;
                yield return null;
            }

            if (orb != null)
            {
                activeProjectiles.Remove(orb);
                Destroy(orb);
            }
        }

        private IEnumerator AbilitySilencePulse()
        {
            Vector3 center = GetBossCenterWorldPosition();
            GameObject pulseObj = new GameObject("Vikrit_SilencePulse");
            pulseObj.transform.position = center;

            LineRenderer lr = CreateRingRenderer(pulseObj, new Color(0.35f, 0.05f, 0.65f), 0.3f, 40);
            const float radius = 12f;
            const float duration = 0.65f;
            float elapsed = 0f;

            while (elapsed < duration && !isDead)
            {
                float r = Mathf.Lerp(0.8f, radius, elapsed / duration);
                DrawCircle(lr, pulseObj.transform.position, r, 40);
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (!isDead && playerTransform != null)
            {
                float dist = Vector2.Distance(
                    new Vector2(playerTransform.position.x, playerTransform.position.z),
                    new Vector2(center.x, center.z));
                if (dist <= radius)
                {
                    playerCombat?.ApplySwarJam(3.0f);
                    playerHealth?.TakeDamage(60f, "Silence Pulse");
                    hudUI?.ShowComboBanner("SILENCED! Swars Jammed (3s) \u2014 Descent to Counter!", new Color(0.75f, 0.35f, 1f), 2.0f);
                }
            }

            Destroy(pulseObj);
        }

        private IEnumerator AbilityCataclysmicSlam()
        {
            if (playerTransform == null) yield break;

            Vector3 targetPos = playerTransform.position;
            targetPos.y = playerTransform.position.y + 0.08f;

            GameObject telegraph = new GameObject("Vikrit_SlamTelegraph");
            telegraph.transform.position = targetPos;
            LineRenderer lr = CreateRingRenderer(telegraph, new Color(1f, 0.15f, 0.2f), 0.22f, 40);
            const float slamRadius = 3.2f;
            DrawCircle(lr, targetPos, slamRadius, 40);

            yield return new WaitForSeconds(1.2f);
            Destroy(telegraph);

            if (isDead) yield break;

            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = "Vikrit_CataclysmPillar";
            pillar.transform.position = targetPos + Vector3.up * 4f;
            pillar.transform.localScale = new Vector3(slamRadius * 1.6f, 4f, slamRadius * 1.6f);
            Destroy(pillar.GetComponent<Collider>());

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material pMat = new Material(unlit);
            pMat.SetColor("_BaseColor", new Color(1f, 0.12f, 0.22f, 0.7f));
            pMat.SetColor("_Color", new Color(1f, 0.12f, 0.22f, 0.7f));
            pMat.SetFloat("_Surface", 1f);
            pMat.renderQueue = (int)RenderQueue.Transparent;
            pillar.GetComponent<MeshRenderer>().sharedMaterial = pMat;

            if (playerTransform != null)
            {
                float xzDist = Vector2.Distance(
                    new Vector2(playerTransform.position.x, playerTransform.position.z),
                    new Vector2(targetPos.x, targetPos.z));
                if (xzDist <= slamRadius && Mathf.Abs(playerTransform.position.y - targetPos.y) <= 3.0f)
                {
                    playerHealth?.TakeDamage(250f, "Cataclysmic Slam", (playerTransform.position - targetPos).normalized);
                }
            }

            yield return new WaitForSeconds(0.45f);
            Destroy(pillar);
        }

        private IEnumerator VictoryFinaleCoroutine()
        {
            isDead = true;
            hudVisible = false;
            ClearActiveProjectiles();
            if (activeHudOwner == this)
            {
                activeHudOwner = null;
                hudUI?.SetBossBarVisible(false);
            }

            int remainingAlive = 0;
            foreach (VikritBossController other in FindObjectsByType<VikritBossController>(FindObjectsSortMode.None))
            {
                if (other != null && other != this && !other.IsDead && other.CurrentHP > 0f)
                {
                    remainingAlive++;
                }
            }

            if (remainingAlive > 0)
            {
                hudUI?.SetMissionObjective($"ACT II: Silence the Twin Lords of Discord ({remainingAlive} Remaining)");
                hudUI?.ShowComboBanner("HERALD SILENCED \u2014 One Lord of Discord Remains!", new Color(1f, 0.85f, 0.25f), 3.5f);
                yield break;
            }

            Time.timeScale = 0.35f;

            if (theRiff != null)
            {
                StartCoroutine(SpawnVictoryWave(theRiff.GetOrbCenterWorldPosition()));
            }

            yield return new WaitForSecondsRealtime(1.5f);

            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string sceneName = SceneManager.GetActiveScene().name;
            bool isLevel2 = sceneName.IndexOf("Act2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            sceneName.IndexOf("Level2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            sceneName.IndexOf("Level02", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            bossTitle.IndexOf("ATIVIKRIT", System.StringComparison.OrdinalIgnoreCase) >= 0;

            string victoryMsg = isLevel2
                ? "CREATION RESTORED \u2014 All Discord Silenced!\nYou Have Completed The Riff of Creation!"
                : "HARMONY RESTORED \u2014 Vikrit Defeated!";

            hudUI?.ShowVictoryOverlay(victoryMsg);
        }

        private IEnumerator SpawnVictoryWave(Vector3 center)
        {
            GameObject waveObj = new GameObject("Victory_GoldenWave");
            LineRenderer lr = CreateRingRenderer(waveObj, new Color(1f, 0.86f, 0.25f), 0.3f, 48);
            float elapsed = 0f;
            const float duration = 1.4f;

            while (elapsed < duration)
            {
                float r = Mathf.Lerp(0.5f, 24f, elapsed / duration);
                DrawCircle(lr, center, r, 48);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            Destroy(waveObj);
        }

        private void ClearActiveProjectiles()
        {
            for (int i = activeProjectiles.Count - 1; i >= 0; i--)
            {
                if (activeProjectiles[i] != null)
                {
                    Destroy(activeProjectiles[i]);
                }
            }
            activeProjectiles.Clear();
        }

        private void ResolvePlayerReferences()
        {
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.Find("Sutradhar") ?? GameObject.Find("Ellen");
                if (playerObj != null)
                {
                    playerTransform = playerObj.transform;
                }
                else
                {
                    PlayerController pc = FindFirstObjectByType<PlayerController>();
                    if (pc != null) playerTransform = pc.transform;
                }
            }
            if (playerTransform != null)
            {
                if (playerHealth == null) playerHealth = playerTransform.GetComponent<SutradharHealthController>();
                if (playerCombat == null) playerCombat = playerTransform.GetComponent<SwarCombatController>();
                if (hudUI == null) hudUI = playerTransform.GetComponent<CrankHudUI>();
            }
            if (hudUI == null)
            {
                hudUI = FindFirstObjectByType<CrankHudUI>();
            }
            if (theRiff == null)
            {
                GameObject riffObj = GameObject.Find("The_Riff");
                if (riffObj != null) theRiff = riffObj.GetComponent<RiffOrbFollower>();
            }
        }

        private SwarType GetCurrentVulnerability()
        {
            return Phase1Vulnerabilities[vulnerabilityIndex % Phase1Vulnerabilities.Length];
        }

        private void RefreshBossHud()
        {
            if (hudUI == null) return;
            string status;
            Color badgeColor;

            if (!shieldActive)
            {
                status = $"SHIELD BROKEN! VULNERABLE (1.5x DMG) \u2014 {vulnerableTimer:0.0}s";
                badgeColor = new Color(1f, 0.85f, 0.2f);
            }
            else if (isPhase2)
            {
                status = "PHASE 2: DISSONANCE BARRIER (90% DR) \u2014 Break with [F] FULL CRANK!";
                badgeColor = new Color(1f, 0.22f, 0.32f);
            }
            else
            {
                SwarType vuln = GetCurrentVulnerability();
                SwarMetadata meta = SwarDatabase.Get(vuln);
                status = $"PHASE 1 SHIELD (75% DR) \u2014 Weak to Pure [{meta.PureName}] or [Chord]";
                badgeColor = meta.PureColor;
            }

            if (activeHudOwner == this || activeHudOwner == null)
            {
                hudUI.UpdateBossHud(currentHP, maxHP, status, badgeColor, bossTitle);
            }
        }

        private void SetupDiscordVisuals()
        {
            TintBossMaterials(baseAccentColor);

            Transform existingAura = transform.Find("Vikrit_DiscordAura");
            if (existingAura != null)
            {
                auraLight = existingAura.GetComponent<Light>();
                auraRing = existingAura.GetComponent<LineRenderer>();
                auraParticles = existingAura.GetComponent<ParticleSystem>();
                return;
            }

            GameObject auraObj = new GameObject("Vikrit_DiscordAura");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = Vector3.up * 1.4f;

            auraLight = auraObj.AddComponent<Light>();
            auraLight.type = LightType.Point;
            auraLight.range = 8f;
            auraLight.intensity = 2.4f;

            auraRing = CreateRingRenderer(auraObj, baseAccentColor, 0.14f, 40);
            DrawCircle(auraRing, auraObj.transform.position, 2.1f, 40);

            auraParticles = auraObj.AddComponent<ParticleSystem>();
            var main = auraParticles.main;
            main.startSize = 0.12f;
            main.startLifetime = 1.1f;
            main.startSpeed = 0.5f;
            main.maxParticles = 45;
            var emission = auraParticles.emission;
            emission.rateOverTime = 18f;
            var shape = auraParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.8f;

            ParticleSystemRenderer psr = auraObj.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (pShader != null)
            {
                psr.sharedMaterial = new Material(pShader) { name = "Vikrit_AuraParticle_Mat" };
            }
        }

        private IEnumerator FlashHitTint()
        {
            TintBossMaterials(new Color(1f, 0.92f, 0.5f));
            yield return new WaitForSeconds(0.08f);
            TintBossMaterials(baseAccentColor);
        }

        private void TintBossMaterials(Color accentColor)
        {
            if (bossRenderers.Count == 0)
            {
                foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
                {
                    if (r is MeshRenderer || r is SkinnedMeshRenderer)
                    {
                        bossRenderers.Add(r);
                    }
                }
            }

            foreach (Renderer r in bossRenderers)
            {
                if (r == null) continue;
                foreach (Material mat in r.materials)
                {
                    if (mat == null) continue;
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", accentColor * 1.1f);
                    }
                }
            }
        }

        private void UpdateAuraAppearance()
        {
            Color c;
            if (!shieldActive)
            {
                c = new Color(1f, 0.84f, 0.2f);
            }
            else if (isPhase2)
            {
                c = new Color(1f, 0.12f, 0.34f);
            }
            else
            {
                c = SwarDatabase.Get(GetCurrentVulnerability()).PureColor;
            }

            if (auraLight != null) auraLight.color = c;
            if (auraRing != null)
            {
                auraRing.startColor = c;
                auraRing.endColor = c;
                if (auraRing.material != null)
                {
                    auraRing.material.SetColor("_BaseColor", c * 1.5f);
                    auraRing.material.SetColor("_Color", c * 1.5f);
                }
            }
            if (auraParticles != null)
            {
                var main = auraParticles.main;
                main.startColor = c;
            }
        }

        private void UpdateAuraAnimation()
        {
            Vector3 center = GetBossCenterWorldPosition();
            if (auraLight != null)
            {
                auraLight.intensity = 2.0f + Mathf.Sin(Time.time * 4f) * 0.6f;
            }
            if (auraRing != null)
            {
                float radius = 2.0f + Mathf.Sin(Time.time * 3f) * 0.15f;
                DrawCircle(auraRing, new Vector3(center.x, transform.position.y + 0.3f, center.z), radius, 40);
            }
        }

        private static LineRenderer CreateRingRenderer(GameObject target, Color color, float width, int segments)
        {
            LineRenderer lr = target.AddComponent<LineRenderer>();
            lr.positionCount = segments + 1;
            lr.useWorldSpace = true;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            lr.material = new Material(s);
            lr.material.SetColor("_BaseColor", color * 1.6f);
            lr.material.SetColor("_Color", color * 1.6f);
            return lr;
        }

        private static void DrawCircle(LineRenderer lr, Vector3 center, float radius, int segments)
        {
            for (int i = 0; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
        }
    }
}

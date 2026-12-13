using System.Collections;
using System.Collections.Generic;
using Gamekit3D;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrankToEleven
{
    public enum WeaponMode
    {
        MeleeStaff = 0,
        TheRiff = 1
    }

    [RequireComponent(typeof(AudioSource))]
    public class SwarCombatController : MonoBehaviour
    {
        private const float MaxBeamRange = 40f;
        private const float DamageTickInterval = 0.2f;
        private const float SustainDialInterval = 1.0f;
        private const float ComboBufferWindow = 2.5f;
        private const int BeamSegmentCount = 20;

        private static readonly SwarType[] AscensionPattern =
        {
            SwarType.Sa, SwarType.Re, SwarType.Ga, SwarType.Ma,
            SwarType.Pa, SwarType.Dha, SwarType.Ni, SwarType.Sa
        };

        private static readonly SwarType[] DescentPattern =
        {
            SwarType.Sa, SwarType.Ni, SwarType.Dha, SwarType.Pa,
            SwarType.Ma, SwarType.Ga, SwarType.Re, SwarType.Sa
        };

        [Header("Audio Clips (Sa..Ni)")]
        [SerializeField] private AudioClip[] pureClips = new AudioClip[7];
        [SerializeField] private AudioClip[] vikritClips = new AudioClip[7];

        [Header("Scene References")]
        [SerializeField] private Transform theRiff;
        [SerializeField] private RiffOrbFollower riffOrb;
        [SerializeField] private Transform firePoint;
        [SerializeField] private CrankDialController crankDial;
        [SerializeField] private CrankHudUI hudUI;

        [Header("Combat Tuning")]
        [SerializeField] private int baseBeamDamage = 1;
        [SerializeField] private float comboRadius = 8f;
        [SerializeField] private int comboDamage = 3;

        private AudioSource audioSource;
        private PlayerController playerController;
        private LineRenderer beamRenderer;
        private Light impactLight;
        private ParticleSystem impactParticles;

        private WeaponMode activeWeaponMode = WeaponMode.MeleeStaff;
        private bool isRiffUnlocked;
        private SwarType equippedSwar = SwarType.Sa;
        private SwarType hoveredSwar = SwarType.Sa;
        private bool wheelOpen;
        private bool isChanneling;
        private bool isVikritChannel;
        private float damageTickTimer;
        private float sustainDialTimer;
        private float swarJamTimer;

        private readonly List<(SwarType swar, float time)> comboBuffer = new List<(SwarType, float)>();

        public WeaponMode ActiveWeaponMode => activeWeaponMode;
        public bool IsRiffUnlocked => isRiffUnlocked;
        public SwarType EquippedSwar => equippedSwar;
        public bool IsWheelOpen => wheelOpen;
        public bool IsChanneling => isChanneling;
        public bool IsVikritChannel => isVikritChannel;
        public float SustainProgress
        {
            get
            {
                if (!isChanneling || audioSource == null || audioSource.clip == null || audioSource.clip.length <= 0.001f)
                {
                    return 0f;
                }
                return Mathf.Clamp01(1f - (audioSource.time / audioSource.clip.length));
            }
        }

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;

            playerController = GetComponent<PlayerController>();

            if (crankDial == null) crankDial = GetComponent<CrankDialController>();
            if (hudUI == null) hudUI = GetComponent<CrankHudUI>();
            if (theRiff == null)
            {
                GameObject riffObj = GameObject.Find("The_Riff");
                if (riffObj != null) theRiff = riffObj.transform;
            }

            if (theRiff != null)
            {
                if (riffOrb == null) riffOrb = theRiff.GetComponent<RiffOrbFollower>();
                if (firePoint == null)
                {
                    Transform fp = theRiff.Find("FirePoint");
                    firePoint = fp != null ? fp : theRiff;
                }
            }
            else if (firePoint == null)
            {
                firePoint = transform;
            }

            CreateBeamVisuals();
        }

        private void Start()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            bool isLevel2 = sceneName.IndexOf("Act2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            sceneName.IndexOf("Level2", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            sceneName.IndexOf("Level02", System.StringComparison.OrdinalIgnoreCase) >= 0;

            if (isLevel2)
            {
                isRiffUnlocked = true;
                if (riffOrb != null)
                {
                    riffOrb.isUnlocked = true;
                    riffOrb.followTarget = transform;
                    riffOrb.SnapToShoulder();
                }
                activeWeaponMode = WeaponMode.TheRiff;
            }
            else
            {
                isRiffUnlocked = riffOrb != null && riffOrb.isUnlocked;
                activeWeaponMode = isRiffUnlocked ? WeaponMode.TheRiff : WeaponMode.MeleeStaff;
            }

            ApplyWeaponModeToPlayerController();

            if (hudUI != null)
            {
                hudUI.SetEquippedSwar(equippedSwar);
                hudUI.UpdateWeaponModeUI(activeWeaponMode, isRiffUnlocked);
                if (isLevel2)
                {
                    hudUI.SetMissionObjective("ACT II: Silence the Twin Lords of Discord");
                    hudUI.ShowComboBanner(
                        "ACT II: ECHOES OF DISSONANCE \u2014 With The Riff awakened, silence the twin Lords of Discord.",
                        new Color(1f, 0.86f, 0.28f),
                        5.0f);
                }
                else
                {
                    hudUI.SetMissionObjective(isRiffUnlocked
                        ? "Defeat the Discordant Forces"
                        : "MISSION 1: Seek the Golden Resonance (The Riff) ahead");
                    if (!isRiffUnlocked)
                    {
                        hudUI.ShowComboBanner(
                            "ACT I: THE SILENT SHORE \u2014 Stripped of his divine resonance, Sutradhar must awaken The Riff ahead.",
                            new Color(1f, 0.86f, 0.28f),
                            5.0f);
                    }
                }
            }
        }

        private void Update()
        {
            if (swarJamTimer > 0f)
            {
                swarJamTimer -= Time.deltaTime;
            }
            HandleWeaponSwitching();
            ApplyWeaponModeToPlayerController();
            HandleWheelAndSelection();
            HandleBeamChanneling();
            PruneComboBuffer();
        }

        public void SetAudioClips(AudioClip[] pure, AudioClip[] vikrit)
        {
            if (pure != null && pure.Length == 7) pureClips = pure;
            if (vikrit != null && vikrit.Length == 7) vikritClips = vikrit;
        }

        public void SetReferences(Transform riff, Transform firePt, CrankDialController dial, CrankHudUI hud)
        {
            theRiff = riff;
            riffOrb = riff != null ? riff.GetComponent<RiffOrbFollower>() : null;
            firePoint = firePt;
            crankDial = dial;
            hudUI = hud;
        }

        public void ApplySwarJam(float duration)
        {
            swarJamTimer = Mathf.Max(swarJamTimer, duration);
            StopChanneling();
            int next = ((int)equippedSwar + UnityEngine.Random.Range(1, 7)) % 7;
            EquipSwar((SwarType)next);
        }

        public void ResetForRespawn()
        {
            swarJamTimer = 0f;
            comboBuffer.Clear();
            UpdateComboTrailUI();
            StopChanneling();
        }

        public void OnRiffUnlocked()
        {
            isRiffUnlocked = true;
            SetWeaponMode(WeaponMode.TheRiff);
            PlayUnlockChime();
        }

        public void SetWeaponMode(WeaponMode mode)
        {
            if (mode == WeaponMode.TheRiff && !isRiffUnlocked)
            {
                return;
            }

            if (activeWeaponMode == mode)
            {
                hudUI?.UpdateWeaponModeUI(activeWeaponMode, isRiffUnlocked);
                return;
            }

            activeWeaponMode = mode;
            if (activeWeaponMode == WeaponMode.MeleeStaff)
            {
                StopChanneling();
            }

            ApplyWeaponModeToPlayerController();
            hudUI?.UpdateWeaponModeUI(activeWeaponMode, isRiffUnlocked);
        }

        private void HandleWeaponSwitching()
        {
            if (!isRiffUnlocked || wheelOpen) return;

            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.V))
            {
                WeaponMode next = activeWeaponMode == WeaponMode.MeleeStaff
                    ? WeaponMode.TheRiff
                    : WeaponMode.MeleeStaff;
                SetWeaponMode(next);
            }
        }

        private void ApplyWeaponModeToPlayerController()
        {
            if (playerController == null) return;

            if (activeWeaponMode == WeaponMode.MeleeStaff)
            {
                playerController.canAttack = true;
            }
            else
            {
                playerController.canAttack = false;
                if (playerController.meleeWeapon != null && playerController.meleeWeapon.gameObject.activeSelf)
                {
                    playerController.meleeWeapon.gameObject.SetActive(false);
                }
            }
        }

        private void PlayUnlockChime()
        {
            if (audioSource == null) return;
            AudioClip sa = pureClips != null && pureClips.Length > 0 ? pureClips[0] : null;
            AudioClip pa = pureClips != null && pureClips.Length > 4 ? pureClips[4] : null;
            if (sa != null) audioSource.PlayOneShot(sa, 0.85f);
            if (pa != null) audioSource.PlayOneShot(pa, 0.75f);
        }

        private void HandleWheelAndSelection()
        {
            bool holdWheel = Input.GetKey(KeyCode.Tab) || Input.GetKey(KeyCode.Q);

            if (holdWheel && !wheelOpen)
            {
                wheelOpen = true;
                StopChanneling();
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                Time.timeScale = 0.25f;
                hoveredSwar = equippedSwar;
                if (hudUI != null) hudUI.SetRadialWheelVisible(true, hoveredSwar);
            }
            else if (holdWheel && wheelOpen)
            {
                hoveredSwar = GetHoveredSwarFromMouse();
                if (hudUI != null) hudUI.SetRadialWheelHovered(hoveredSwar);
            }
            else if (!holdWheel && wheelOpen)
            {
                wheelOpen = false;
                EquipSwar(hoveredSwar);
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                if (hudUI != null) hudUI.SetRadialWheelVisible(false, equippedSwar);
            }

            if (wheelOpen) return;

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (scroll > 0.01f)
            {
                EquipSwar((SwarType)(((int)equippedSwar + 1) % 7));
            }
            else if (scroll < -0.01f)
            {
                EquipSwar((SwarType)(((int)equippedSwar + 6) % 7));
            }

            for (int i = 0; i < 7; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    EquipSwar((SwarType)i);
                    break;
                }
            }
        }

        private SwarType GetHoveredSwarFromMouse()
        {
            Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            Vector2 delta = (Vector2)Input.mousePosition - center;
            if (delta.sqrMagnitude < 400f)
            {
                return hoveredSwar;
            }

            float angleFromTop = Mathf.Atan2(delta.x, delta.y) * Mathf.Rad2Deg;
            if (angleFromTop < 0f) angleFromTop += 360f;
            float sector = 360f / 7f;
            int index = Mathf.RoundToInt(angleFromTop / sector) % 7;
            return (SwarType)index;
        }

        private void EquipSwar(SwarType swar)
        {
            if (equippedSwar == swar) return;
            equippedSwar = swar;
            if (isChanneling)
            {
                StopChanneling();
            }
            if (hudUI != null)
            {
                hudUI.SetEquippedSwar(equippedSwar);
            }
        }

        private void HandleBeamChanneling()
        {
            if (wheelOpen || !isRiffUnlocked || activeWeaponMode != WeaponMode.TheRiff || swarJamTimer > 0f)
            {
                if (isChanneling) StopChanneling();
                return;
            }

            bool shiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool startPure = Input.GetMouseButtonDown(0) && !shiftHeld;
            bool startVikrit = Input.GetMouseButtonDown(1) || (Input.GetMouseButtonDown(0) && shiftHeld);

            if (startPure)
            {
                StartChanneling(false);
            }
            else if (startVikrit)
            {
                StartChanneling(true);
            }

            bool holdingChannel = isVikritChannel
                ? (Input.GetMouseButton(1) || (Input.GetMouseButton(0) && shiftHeld))
                : (Input.GetMouseButton(0) && !shiftHeld);

            if (isChanneling)
            {
                if (!holdingChannel || !audioSource.isPlaying)
                {
                    StopChanneling();
                    return;
                }

                UpdateBeamAndDamage();
            }
        }

        private void StartChanneling(bool vikrit)
        {
            int index = (int)equippedSwar;
            AudioClip clip = pureClips != null && index < pureClips.Length ? pureClips[index] : null;
            float pitch = 1f;

            if (vikrit)
            {
                AudioClip overrideClip = vikritClips != null && index < vikritClips.Length ? vikritClips[index] : null;
                if (overrideClip != null)
                {
                    clip = overrideClip;
                }
                else
                {
                    pitch = SwarDatabase.Get(equippedSwar).VikritPitch;
                }
            }

            if (clip == null)
            {
                Debug.LogWarning($"SwarCombatController: Missing AudioClip for {equippedSwar}.");
                return;
            }

            isChanneling = true;
            isVikritChannel = vikrit;
            damageTickTimer = 0f;
            sustainDialTimer = 0f;

            audioSource.Stop();
            audioSource.clip = clip;
            audioSource.pitch = pitch;
            audioSource.time = 0f;
            audioSource.Play();

            if (riffOrb != null) riffOrb.Pulse();
            else if (theRiff != null) theRiff.SendMessage("Pulse", SendMessageOptions.DontRequireReceiver);

            crankDial?.RegisterNoteOrSustainTick();
            RecordComboNote(equippedSwar);

            beamRenderer.enabled = true;
            impactLight.enabled = true;
            impactParticles.Play();
        }

        private void StopChanneling()
        {
            if (!isChanneling && (beamRenderer == null || !beamRenderer.enabled)) return;

            isChanneling = false;
            if (audioSource != null && audioSource.isPlaying)
            {
                audioSource.Stop();
            }
            if (beamRenderer != null) beamRenderer.enabled = false;
            if (impactLight != null) impactLight.enabled = false;
            if (impactParticles != null) impactParticles.Stop();
        }

        private void UpdateBeamAndDamage()
        {
            Vector3 origin = riffOrb != null
                ? riffOrb.GetOrbCenterWorldPosition()
                : (firePoint != null ? firePoint.position : transform.position + Vector3.up * 1.4f);

            Camera cam = Camera.main;
            Ray aimRay = cam != null
                ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : new Ray(origin, transform.forward);

            Vector3 endPoint = aimRay.origin + aimRay.direction * MaxBeamRange;
            RaycastHit? validHit = FindClosestNonSelfHit(aimRay, MaxBeamRange);
            VikritBossController coneBossHit = null;

            if (validHit.HasValue)
            {
                endPoint = validHit.Value.point;
            }

            if (!validHit.HasValue || validHit.Value.collider.GetComponentInParent<VikritBossController>() == null)
            {
                coneBossHit = CheckDirectBossCone(aimRay, validHit.HasValue ? validHit.Value.distance : MaxBeamRange, out Vector3 bossHitPoint);
                if (coneBossHit != null)
                {
                    endPoint = bossHitPoint;
                }
            }

            UpdateBeamVisuals(origin, endPoint);

            damageTickTimer += Time.deltaTime;
            if (damageTickTimer >= DamageTickInterval)
            {
                damageTickTimer -= DamageTickInterval;
                if (coneBossHit != null)
                {
                    ApplyBossBeamDamage(coneBossHit, origin);
                }
                else if (validHit.HasValue)
                {
                    ApplyBeamDamage(validHit.Value.collider, origin);
                }
            }

            sustainDialTimer += Time.deltaTime;
            if (sustainDialTimer >= SustainDialInterval)
            {
                sustainDialTimer -= SustainDialInterval;
                crankDial?.RegisterNoteOrSustainTick();
            }
        }

        private RaycastHit? FindClosestNonSelfHit(Ray ray, float maxDistance)
        {
            RaycastHit[] rayHits = Physics.RaycastAll(ray, maxDistance, ~0, QueryTriggerInteraction.Collide);
            float bestDist = maxDistance;
            RaycastHit? best = null;

            for (int i = 0; i < rayHits.Length; i++)
            {
                if (IsSelfCollider(rayHits[i].collider.transform)) continue;
                if (rayHits[i].collider.isTrigger && rayHits[i].collider.GetComponentInParent<VikritBossController>() == null && rayHits[i].collider.GetComponentInParent<Damageable>() == null) continue;
                if (rayHits[i].distance < bestDist)
                {
                    bestDist = rayHits[i].distance;
                    best = rayHits[i];
                }
            }

            if (best.HasValue && (best.Value.collider.GetComponentInParent<VikritBossController>() != null || best.Value.collider.GetComponentInParent<Damageable>() != null))
            {
                return best;
            }

            RaycastHit[] sphereHits = Physics.SphereCastAll(ray, 0.6f, maxDistance, ~0, QueryTriggerInteraction.Collide);
            float bestEnemyDist = maxDistance;
            RaycastHit? bestEnemy = null;

            for (int i = 0; i < sphereHits.Length; i++)
            {
                Transform ht = sphereHits[i].collider.transform;
                if (IsSelfCollider(ht)) continue;
                if (ht.GetComponentInParent<VikritBossController>() == null &&
                    ht.GetComponentInParent<Damageable>() == null)
                {
                    continue;
                }

                if (sphereHits[i].distance < bestEnemyDist)
                {
                    bestEnemyDist = sphereHits[i].distance;
                    bestEnemy = sphereHits[i];
                }
            }

            return bestEnemy.HasValue ? bestEnemy : best;
        }

        private VikritBossController CheckDirectBossCone(Ray aimRay, float maxDist, out Vector3 hitPoint)
        {
            hitPoint = Vector3.zero;
            VikritBossController bestBoss = null;
            float bestForwardDist = float.MaxValue;

            foreach (VikritBossController boss in FindObjectsByType<VikritBossController>(FindObjectsSortMode.None))
            {
                if (boss == null || boss.IsDead) continue;

                Vector3 bossCenter = boss.GetBossCenterWorldPosition();
                Vector3 toBoss = bossCenter - aimRay.origin;
                float forwardDist = Vector3.Dot(toBoss, aimRay.direction);
                if (forwardDist <= 0f || forwardDist > MaxBeamRange || forwardDist > maxDist + 2.5f)
                {
                    continue;
                }

                float perpDist = Vector3.Cross(aimRay.direction, toBoss).magnitude;
                float angle = Vector3.Angle(aimRay.direction, toBoss);
                if ((perpDist <= 1.5f || angle <= 6f) && forwardDist < bestForwardDist)
                {
                    bestForwardDist = forwardDist;
                    bestBoss = boss;
                    hitPoint = bossCenter;
                }
            }

            return bestBoss;
        }

        private void ApplyBossBeamDamage(VikritBossController vikrit, Vector3 origin)
        {
            float mult = (isVikritChannel ? 1.5f : 1f) * (crankDial != null ? crankDial.DamageMultiplier : 1f);
            int amount = Mathf.Max(1, Mathf.RoundToInt(baseBeamDamage * mult));

            vikrit.TakeMusicalDamage(amount, equippedSwar, isVikritChannel, crankDial != null && crankDial.IsFullCrank);

            Damageable bossDmg = vikrit.GetComponent<Damageable>();
            if (bossDmg != null)
            {
                bossDmg.isInvulnerable = false;
                bossDmg.ApplyDamage(new Damageable.DamageMessage
                {
                    damager = this,
                    amount = 0,
                    direction = (vikrit.GetBossCenterWorldPosition() - origin).normalized,
                    damageSource = origin,
                    throwing = false,
                    stopCamera = false
                });
            }
        }

        private bool IsSelfCollider(Transform hitTransform)
        {
            if (hitTransform == transform || hitTransform.IsChildOf(transform)) return true;
            if (theRiff != null && (hitTransform == theRiff || hitTransform.IsChildOf(theRiff))) return true;
            return false;
        }

        private void ApplyBeamDamage(Collider hitCollider, Vector3 origin)
        {
            float mult = (isVikritChannel ? 1.5f : 1f) * (crankDial != null ? crankDial.DamageMultiplier : 1f);
            int amount = Mathf.Max(1, Mathf.RoundToInt(baseBeamDamage * mult));

            VikritBossController vikrit = hitCollider.GetComponentInParent<VikritBossController>();
            if (vikrit != null)
            {
                vikrit.TakeMusicalDamage(amount, equippedSwar, isVikritChannel, crankDial != null && crankDial.IsFullCrank);

                Damageable bossDmg = hitCollider.GetComponentInParent<Damageable>();
                if (bossDmg != null)
                {
                    bossDmg.isInvulnerable = false;
                    bossDmg.ApplyDamage(new Damageable.DamageMessage
                    {
                        damager = this,
                        amount = 0,
                        direction = (hitCollider.transform.position - origin).normalized,
                        damageSource = origin,
                        throwing = false,
                        stopCamera = false
                    });
                }
                return;
            }

            Damageable damageable = hitCollider.GetComponentInParent<Damageable>();
            if (damageable != null && !damageable.transform.IsChildOf(transform) && damageable.transform != transform)
            {
                damageable.isInvulnerable = false;
                var msg = new Damageable.DamageMessage
                {
                    damager = this,
                    amount = amount,
                    direction = (hitCollider.transform.position - origin).normalized,
                    damageSource = origin,
                    throwing = false,
                    stopCamera = false
                };
                damageable.ApplyDamage(msg);
            }

            hitCollider.SendMessageUpwards("OnSwarHit", isVikritChannel, SendMessageOptions.DontRequireReceiver);
        }

        private void UpdateBeamVisuals(Vector3 origin, Vector3 endPoint)
        {
            SwarMetadata meta = SwarDatabase.Get(equippedSwar);
            bool fullCrank = crankDial != null && crankDial.IsFullCrank;

            Color beamColor = fullCrank
                ? new Color(1f, 0.86f, 0.25f)
                : (isVikritChannel ? meta.VikritColor : meta.PureColor);

            float pulse = 1f + Mathf.Sin(Time.time * 18f) * 0.22f;
            float baseWidth = fullCrank ? 0.24f : (isVikritChannel ? 0.11f : 0.085f);
            float width = baseWidth * pulse;

            beamRenderer.startWidth = width;
            beamRenderer.endWidth = width * 0.7f;
            beamRenderer.startColor = beamColor;
            beamRenderer.endColor = beamColor;
            if (beamRenderer.material != null)
            {
                beamRenderer.material.SetColor("_BaseColor", beamColor * 1.8f);
                beamRenderer.material.SetColor("_Color", beamColor * 1.8f);
            }

            Vector3 dir = endPoint - origin;
            Vector3 perp = Vector3.Cross(dir.normalized, Vector3.up);
            if (perp.sqrMagnitude < 0.001f) perp = Vector3.right;
            perp.Normalize();
            Vector3 perpUp = Vector3.Cross(dir.normalized, perp).normalized;

            for (int i = 0; i < BeamSegmentCount; i++)
            {
                float t = i / (float)(BeamSegmentCount - 1);
                Vector3 pos = Vector3.Lerp(origin, endPoint, t);
                if (i > 0 && i < BeamSegmentCount - 1)
                {
                    float envelope = Mathf.Sin(t * Mathf.PI);
                    if (isVikritChannel)
                    {
                        float j1 = Mathf.Sin(Time.time * 42f + i * 2.1f) * 0.09f * envelope;
                        float j2 = Mathf.Cos(Time.time * 37f - i * 1.7f) * 0.09f * envelope;
                        pos += perp * j1 + perpUp * j2;
                    }
                    else
                    {
                        float wave = Mathf.Sin(Time.time * 14f - t * 10f) * 0.03f * envelope;
                        pos += perpUp * wave;
                    }
                }
                beamRenderer.SetPosition(i, pos);
            }

            impactLight.transform.position = endPoint;
            impactLight.color = beamColor;
            impactLight.intensity = fullCrank ? 3.5f : 2.0f;

            impactParticles.transform.position = endPoint;
            var main = impactParticles.main;
            main.startColor = beamColor;
        }

        private void CreateBeamVisuals()
        {
            GameObject beamObj = new GameObject("Swar_Beam");
            beamObj.transform.SetParent(transform, false);

            beamRenderer = beamObj.AddComponent<LineRenderer>();
            beamRenderer.positionCount = BeamSegmentCount;
            beamRenderer.useWorldSpace = true;
            beamRenderer.numCapVertices = 4;
            beamRenderer.shadowCastingMode = ShadowCastingMode.Off;
            beamRenderer.receiveShadows = false;
            beamRenderer.enabled = false;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
            Material beamMat = new Material(unlitShader) { name = "Swar_Beam_Mat" };
            beamRenderer.material = beamMat;

            GameObject impactObj = new GameObject("Swar_BeamImpact");
            impactObj.transform.SetParent(transform, false);
            impactLight = impactObj.AddComponent<Light>();
            impactLight.type = LightType.Point;
            impactLight.range = 4f;
            impactLight.enabled = false;

            impactParticles = impactObj.AddComponent<ParticleSystem>();
            var main = impactParticles.main;
            main.playOnAwake = false;
            main.startSize = 0.09f;
            main.startLifetime = 0.3f;
            main.startSpeed = 2.2f;
            main.maxParticles = 40;
            var emission = impactParticles.emission;
            emission.rateOverTime = 35f;
            var shape = impactParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;

            ParticleSystemRenderer psr = impactObj.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (pShader != null)
            {
                psr.sharedMaterial = new Material(pShader) { name = "Swar_ImpactParticle_Mat" };
            }
            impactParticles.Stop();
        }

        private void RecordComboNote(SwarType swar)
        {
            comboBuffer.Add((swar, Time.time));
            PruneComboBuffer();
            UpdateComboTrailUI();

            if (MatchesTail(AscensionPattern))
            {
                TriggerAscension();
                comboBuffer.Clear();
                UpdateComboTrailUI();
            }
            else if (MatchesTail(DescentPattern))
            {
                TriggerDescent();
                comboBuffer.Clear();
                UpdateComboTrailUI();
            }
            else if (comboBuffer.Count >= 2)
            {
                SwarType prev = comboBuffer[comboBuffer.Count - 2].swar;
                SwarType last = comboBuffer[comboBuffer.Count - 1].swar;
                if ((prev == SwarType.Sa && last == SwarType.Pa) || (prev == SwarType.Pa && last == SwarType.Sa))
                {
                    TriggerChord();
                }
            }
        }

        private void PruneComboBuffer()
        {
            float cutoff = Time.time - ComboBufferWindow;
            bool removed = false;
            while (comboBuffer.Count > 0 && comboBuffer[0].time < cutoff)
            {
                comboBuffer.RemoveAt(0);
                removed = true;
            }
            if (removed) UpdateComboTrailUI();
        }

        private bool MatchesTail(SwarType[] pattern)
        {
            if (comboBuffer.Count < pattern.Length) return false;
            int offset = comboBuffer.Count - pattern.Length;
            for (int i = 0; i < pattern.Length; i++)
            {
                if (comboBuffer[offset + i].swar != pattern[i]) return false;
            }
            return true;
        }

        private void UpdateComboTrailUI()
        {
            if (hudUI == null) return;
            if (comboBuffer.Count == 0)
            {
                hudUI.SetComboTrail(string.Empty);
                return;
            }

            string trail = string.Empty;
            for (int i = 0; i < comboBuffer.Count; i++)
            {
                if (i > 0) trail += " \u2192 ";
                trail += SwarDatabase.Get(comboBuffer[i].swar).PureName;
            }
            hudUI.SetComboTrail(trail);
        }

        private void TriggerAscension()
        {
            hudUI?.ShowComboBanner("ASCENSION! (Rising Golden Wave)", new Color(1f, 0.85f, 0.25f));
            ApplyRadialComboEffect(comboRadius, comboDamage, 8f, 3f, ComboType.Ascension);
            StartCoroutine(SpawnShockwaveRing(new Color(1f, 0.85f, 0.2f), comboRadius, true));
        }

        private void TriggerDescent()
        {
            swarJamTimer = 0f;
            hudUI?.ShowComboBanner("DESCENT! (Blue-White Gale)", new Color(0.45f, 0.85f, 1f));
            ApplyRadialComboEffect(comboRadius, comboDamage, 2f, 10f, ComboType.Descent);
            StartCoroutine(SpawnShockwaveRing(new Color(0.55f, 0.88f, 1f), comboRadius, false));
        }

        private void TriggerChord()
        {
            hudUI?.ShowComboBanner("CHORD! (Sa-Pa Sonic Ring)", new Color(0.85f, 0.65f, 1f));
            ApplyRadialComboEffect(6f, Mathf.Max(1, comboDamage - 1), 2f, 6f, ComboType.Chord);
            StartCoroutine(SpawnShockwaveRing(new Color(0.85f, 0.7f, 1f), 6f, false));
        }

        private void ApplyRadialComboEffect(float radius, int damage, float upwardForce, float outwardForce, ComboType comboType)
        {
            Collider[] cols = Physics.OverlapSphere(transform.position, radius, ~0, QueryTriggerInteraction.Ignore);
            var damaged = new HashSet<Damageable>();
            var notifiedBosses = new HashSet<VikritBossController>();

            foreach (Collider col in cols)
            {
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;

                VikritBossController vikrit = col.GetComponentInParent<VikritBossController>();
                if (vikrit != null && !notifiedBosses.Contains(vikrit))
                {
                    notifiedBosses.Add(vikrit);
                    vikrit.OnComboHit(comboType);
                }

                if (comboType == ComboType.Descent)
                {
                    col.SendMessageUpwards("OnDescentCounter", SendMessageOptions.DontRequireReceiver);
                }

                Damageable dmg = col.GetComponentInParent<Damageable>();
                if (dmg != null && vikrit == null && !damaged.Contains(dmg))
                {
                    damaged.Add(dmg);
                    dmg.isInvulnerable = false;
                    Vector3 pushDir = (dmg.transform.position - transform.position).normalized;
                    dmg.ApplyDamage(new Damageable.DamageMessage
                    {
                        damager = this,
                        amount = damage,
                        direction = pushDir,
                        damageSource = transform.position,
                        throwing = true,
                        stopCamera = false
                    });
                }

                Rigidbody rb = col.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    Vector3 away = col.transform.position - transform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.001f) away.Normalize();
                    rb.AddForce(away * outwardForce + Vector3.up * upwardForce, ForceMode.Impulse);
                }
            }
        }

        private IEnumerator SpawnShockwaveRing(Color color, float maxRadius, bool rising)
        {
            GameObject ringObj = new GameObject("Combo_Shockwave");
            ringObj.transform.position = transform.position + Vector3.up * 0.4f;

            LineRenderer lr = ringObj.AddComponent<LineRenderer>();
            const int pts = 40;
            lr.positionCount = pts + 1;
            lr.useWorldSpace = true;
            lr.startWidth = 0.18f;
            lr.endWidth = 0.18f;
            lr.startColor = color;
            lr.endColor = color;
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            lr.material = new Material(s);
            lr.material.SetColor("_BaseColor", color * 2f);
            lr.material.SetColor("_Color", color * 2f);

            float elapsed = 0f;
            const float duration = 0.45f;
            Vector3 center = ringObj.transform.position;

            while (elapsed < duration)
            {
                float t = elapsed / duration;
                float r = Mathf.Lerp(0.5f, maxRadius, t);
                float yOffset = rising ? t * 2.5f : 0f;

                for (int i = 0; i <= pts; i++)
                {
                    float a = (i / (float)pts) * Mathf.PI * 2f;
                    lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * r, yOffset, Mathf.Sin(a) * r));
                }

                Color faded = color;
                faded.a = 1f - t;
                lr.startColor = faded;
                lr.endColor = faded;
                elapsed += Time.deltaTime;
                yield return null;
            }

            Destroy(ringObj);
        }
    }
}

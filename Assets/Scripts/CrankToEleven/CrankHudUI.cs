using Gamekit3D;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CrankToEleven
{
    public class CrankHudUI : MonoBehaviour
    {
        private const string HudCanvasName = "CrankToEleven_HUD";

        public const string PauseControlsText =
            "MOVE: W A S D / Arrow Keys\n" +
            "JUMP: Space (Jump over Vikrit's Discordant Shockwaves)\n" +
            "CAMERA: Mouse Move\n" +
            "SWITCH WEAPON: R (Toggle Resonance Staff / The Riff)\n" +
            "PURE SWAR BEAM: Left Mouse Button (Hold)\n" +
            "VIKRIT SWAR BEAM: Right Mouse Button (Hold)\n" +
            "SELECT SWAR (SARGAM WHEEL): Tab or Q (Hold) + Mouse / Keys 1\u20137 (Sa Re Ga Ma Pa Dha Ni)\n" +
            "UNLEASH FULL CRANK (AT DIAL 11): F (Shatters Phase 2 Dissonance Barrier)\n" +
            "AWAKEN THE RIFF / INTERACT: E\n" +
            "PAUSE MENU: Esc";

        [SerializeField] private SwarCombatController combatController;
        [SerializeField] private CrankDialController crankDial;
        [SerializeField] private SutradharHealthController healthController;

        private Font uiFont;
        private Sprite solidWhiteSprite;
        private Canvas hudCanvas;

        // Top-Left Sutradhar Health Bar
        private Image playerHpFill;
        private Text playerHpText;
        private Image playerHpFlash;
        private float targetPlayerHpRatio = 1f;
        private float displayedPlayerHpRatio = 1f;
        private float playerDamageFlashTimer;

        // Top-Center Mission Objective & Boss Health Bar
        private Text missionObjectiveText;
        private GameObject bossHudRoot;
        private Text bossTitleText;
        private Image bossHpFill;
        private Text bossHpText;
        private Text bossStatusBadge;
        private float targetBossHpRatio = 1f;
        private float displayedBossHpRatio = 1f;

        // Bottom-Left Weapon Selector
        private Image staffSlotBg;
        private Text staffSlotText;
        private Image riffSlotBg;
        private Text riffSlotText;
        private Text weaponHintText;

        // Radial Wheel
        private GameObject radialRoot;
        private readonly Image[] wheelNodes = new Image[7];
        private readonly Text[] wheelNodeLabels = new Text[7];
        private Text wheelCenterPureText;
        private Text wheelCenterVikritText;

        // Bottom Pill & Sustain & Combos
        private Text equippedText;
        private Image sustainFill;
        private GameObject sustainBarRoot;
        private Text comboTrailText;
        private Text comboBannerText;
        private float comboBannerTimer;

        // Top-Right Crank Dial
        private readonly Image[] dialSegments = new Image[11];
        private Text dialNumberText;
        private Text dialPromptText;
        private Image overloadFlashImage;
        private float overloadFlashTimer;

        // Death & Victory Overlays
        private GameObject deathOverlay;
        private GameObject victoryOverlay;
        private Text victoryTitleText;

        private void Awake()
        {
            if (combatController == null) combatController = GetComponent<SwarCombatController>();
            if (crankDial == null) crankDial = GetComponent<CrankDialController>();
            if (healthController == null) healthController = GetComponent<SutradharHealthController>();

            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Font.CreateDynamicFontFromOSFont("Arial", 22);

            solidWhiteSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f));

            BuildHudIfMissing();
            if (bossHudRoot != null) bossHudRoot.SetActive(false);
        }

        private void OnEnable()
        {
            if (crankDial != null)
            {
                crankDial.OnDialChanged += HandleDialChanged;
                crankDial.OnFullCrankChanged += HandleFullCrankChanged;
                crankDial.OnOverloadTriggered += HandleOverloadTriggered;
            }
        }

        private void OnDisable()
        {
            if (crankDial != null)
            {
                crankDial.OnDialChanged -= HandleDialChanged;
                crankDial.OnFullCrankChanged -= HandleFullCrankChanged;
                crankDial.OnOverloadTriggered -= HandleOverloadTriggered;
            }
        }

        private void Start()
        {
            if (bossHudRoot != null) bossHudRoot.SetActive(false);

            if (crankDial != null)
            {
                UpdateDialUI(crankDial.CurrentDial);
            }
            if (combatController != null)
            {
                SetEquippedSwar(combatController.EquippedSwar);
                UpdateWeaponModeUI(combatController.ActiveWeaponMode, combatController.IsRiffUnlocked);
            }
            if (healthController != null)
            {
                UpdateSutradharHealth(healthController.CurrentHP, healthController.MaxHP, false);
            }
            RefreshPauseMenuUI();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                RefreshPauseMenuUI();
            }

            if (deathOverlay != null && deathOverlay.activeSelf && Input.GetKeyDown(KeyCode.R))
            {
                TriggerRespawnOrReload();
                return;
            }

            if (playerHpFill != null)
            {
                displayedPlayerHpRatio = Mathf.Lerp(displayedPlayerHpRatio, targetPlayerHpRatio, Time.unscaledDeltaTime * 10f);
                playerHpFill.fillAmount = displayedPlayerHpRatio;
            }

            if (bossHpFill != null && bossHudRoot != null && bossHudRoot.activeSelf)
            {
                displayedBossHpRatio = Mathf.Lerp(displayedBossHpRatio, targetBossHpRatio, Time.unscaledDeltaTime * 10f);
                bossHpFill.fillAmount = displayedBossHpRatio;
            }

            if (playerDamageFlashTimer > 0f && playerHpFlash != null)
            {
                playerDamageFlashTimer -= Time.unscaledDeltaTime;
                Color fc = playerHpFlash.color;
                fc.a = Mathf.Clamp01(playerDamageFlashTimer / 0.25f) * 0.65f;
                playerHpFlash.color = fc;
            }

            if (combatController != null && sustainBarRoot != null)
            {
                bool channeling = combatController.IsChanneling;
                sustainBarRoot.SetActive(channeling);
                if (channeling && sustainFill != null)
                {
                    sustainFill.fillAmount = combatController.SustainProgress;
                    SwarMetadata meta = SwarDatabase.Get(combatController.EquippedSwar);
                    sustainFill.color = combatController.IsVikritChannel ? meta.VikritColor : meta.PureColor;
                }
            }

            if (crankDial != null && crankDial.IsFullCrank && dialPromptText != null)
            {
                dialPromptText.gameObject.SetActive(true);
                dialPromptText.text = $"FULL CRANK! {crankDial.FullCrankTimeRemaining:0.0}s";
                dialPromptText.color = new Color(1f, 0.85f, 0.2f);
            }

            if (comboBannerTimer > 0f && comboBannerText != null)
            {
                comboBannerTimer -= Time.unscaledDeltaTime;
                if (comboBannerTimer <= 0f)
                {
                    comboBannerText.gameObject.SetActive(false);
                }
                else if (comboBannerTimer < 0.5f)
                {
                    Color c = comboBannerText.color;
                    c.a = comboBannerTimer / 0.5f;
                    comboBannerText.color = c;
                }
            }

            if (overloadFlashTimer > 0f && overloadFlashImage != null)
            {
                overloadFlashTimer -= Time.unscaledDeltaTime;
                Color c = overloadFlashImage.color;
                c.a = Mathf.Clamp01(overloadFlashTimer / 0.6f) * 0.45f;
                overloadFlashImage.color = c;
                if (overloadFlashTimer <= 0f)
                {
                    overloadFlashImage.gameObject.SetActive(false);
                }
            }
        }

        public void UpdateSutradharHealth(float current, float max, bool flashDamage)
        {
            targetPlayerHpRatio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (!flashDamage)
            {
                displayedPlayerHpRatio = targetPlayerHpRatio;
                if (playerHpFill != null) playerHpFill.fillAmount = displayedPlayerHpRatio;
            }
            else
            {
                playerDamageFlashTimer = 0.25f;
            }

            if (playerHpText != null)
            {
                playerHpText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)} HP";
            }
        }

        public void SetBossBarVisible(bool visible)
        {
            if (bossHudRoot != null && bossHudRoot.activeSelf != visible)
            {
                bossHudRoot.SetActive(visible);
                if (visible && bossHpFill != null)
                {
                    displayedBossHpRatio = targetBossHpRatio;
                    bossHpFill.fillAmount = displayedBossHpRatio;
                }
            }
        }

        public void HideDeathOverlay()
        {
            if (deathOverlay != null)
            {
                deathOverlay.SetActive(false);
            }
        }

        public void UpdateBossHealth(float current, float max, string phaseStatus)
        {
            UpdateBossHud(current, max, phaseStatus, new Color(1f, 0.78f, 0.28f));
        }

        public void UpdateBossHud(float current, float max, string statusText, Color badgeColor, string title = null)
        {
            targetBossHpRatio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (bossTitleText != null && !string.IsNullOrEmpty(title))
            {
                bossTitleText.text = title;
            }
            if (bossHpText != null)
            {
                bossHpText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
            }
            if (bossStatusBadge != null)
            {
                bossStatusBadge.text = statusText;
                bossStatusBadge.color = badgeColor;
            }
        }

        public void ShowDeathOverlay()
        {
            if (deathOverlay != null)
            {
                deathOverlay.SetActive(true);
            }
        }

        public void ShowVictoryOverlay(string customTitle = null)
        {
            if (victoryOverlay != null)
            {
                if (victoryTitleText != null && !string.IsNullOrEmpty(customTitle))
                {
                    victoryTitleText.text = customTitle;
                }
                victoryOverlay.SetActive(true);
            }
        }

        public void SetMissionObjective(string objective)
        {
            if (missionObjectiveText != null)
            {
                missionObjectiveText.text = objective;
            }
        }

        public void UpdateWeaponModeUI(WeaponMode mode, bool riffUnlocked)
        {
            if (staffSlotBg != null)
            {
                bool staffActive = mode == WeaponMode.MeleeStaff;
                staffSlotBg.color = staffActive
                    ? new Color(0.22f, 0.56f, 0.9f, 0.96f)
                    : new Color(0.12f, 0.12f, 0.17f, 0.88f);
                staffSlotText.color = staffActive ? Color.white : new Color(0.78f, 0.78f, 0.84f);
            }

            if (riffSlotBg != null)
            {
                bool riffActive = riffUnlocked && mode == WeaponMode.TheRiff;
                if (!riffUnlocked)
                {
                    riffSlotBg.color = new Color(0.1f, 0.1f, 0.14f, 0.8f);
                    riffSlotText.text = "The Riff (LOCKED)";
                    riffSlotText.color = new Color(0.6f, 0.6f, 0.66f);
                }
                else
                {
                    riffSlotBg.color = riffActive
                        ? new Color(0.92f, 0.7f, 0.15f, 0.98f)
                        : new Color(0.12f, 0.12f, 0.17f, 0.88f);
                    riffSlotText.text = "The Riff (Swar Beams)";
                    riffSlotText.color = riffActive ? Color.black : Color.white;
                }
            }

            if (weaponHintText != null)
            {
                weaponHintText.text = riffUnlocked ? "[R] Switch Weapon" : "Seek The Riff at Shrine";
            }
        }

        public void SetRadialWheelVisible(bool visible, SwarType hovered)
        {
            if (radialRoot == null) return;
            radialRoot.SetActive(visible);
            if (visible)
            {
                SetRadialWheelHovered(hovered);
            }
        }

        public void SetRadialWheelHovered(SwarType hovered)
        {
            if (radialRoot == null || !radialRoot.activeSelf) return;

            for (int i = 0; i < 7; i++)
            {
                bool isHovered = i == (int)hovered;
                SwarMetadata meta = SwarDatabase.Get((SwarType)i);
                wheelNodes[i].color = isHovered ? meta.PureColor : new Color(0.1f, 0.1f, 0.15f, 0.94f);
                wheelNodes[i].transform.localScale = isHovered ? Vector3.one * 1.18f : Vector3.one;
                wheelNodeLabels[i].color = isHovered ? Color.black : Color.white;
            }

            SwarMetadata hoveredMeta = SwarDatabase.Get(hovered);
            wheelCenterPureText.text = $"[{((int)hovered) + 1}] {hoveredMeta.PureName}";
            wheelCenterPureText.color = hoveredMeta.PureColor;
            wheelCenterVikritText.text = $"RMB / Shift+LMB: {hoveredMeta.VikritName}";
        }

        public void SetEquippedSwar(SwarType swar)
        {
            if (equippedText == null) return;
            SwarMetadata meta = SwarDatabase.Get(swar);
            equippedText.text = $"Equipped: [{(int)swar + 1}] {meta.PureName}  |  Hold LMB: Pure  |  Hold RMB: {meta.VikritName}";
        }

        public void SetComboTrail(string trail)
        {
            if (comboTrailText == null) return;
            comboTrailText.text = string.IsNullOrEmpty(trail) ? "Notes: \u2014" : $"Notes: {trail}";
        }

        public void ShowComboBanner(string message, Color color, float duration = 1.8f)
        {
            if (comboBannerText == null) return;
            comboBannerText.gameObject.SetActive(true);
            comboBannerText.text = message;
            comboBannerText.color = color;
            comboBannerTimer = duration;
        }

        private void HandleDialChanged(int dial)
        {
            UpdateDialUI(dial);
        }

        private void HandleFullCrankChanged(bool active)
        {
            if (!active && crankDial != null)
            {
                UpdateDialUI(crankDial.CurrentDial);
            }
        }

        private void HandleOverloadTriggered()
        {
            if (overloadFlashImage != null)
            {
                overloadFlashImage.gameObject.SetActive(true);
                overloadFlashImage.color = new Color(0.95f, 0.1f, 0.1f, 0.45f);
                overloadFlashTimer = 0.6f;
            }

            if (dialPromptText != null)
            {
                dialPromptText.gameObject.SetActive(true);
                dialPromptText.text = "OVERLOAD!";
                dialPromptText.color = new Color(1f, 0.25f, 0.25f);
            }

            ShowComboBanner("OVERLOAD! (-120 HP)", new Color(1f, 0.25f, 0.25f));
        }

        private void UpdateDialUI(int dial)
        {
            if (dialNumberText != null)
            {
                dialNumberText.text = dial.ToString();
                dialNumberText.color = dial >= CrankDialController.MaxDial
                    ? new Color(1f, 0.84f, 0.2f)
                    : Color.white;
            }

            for (int i = 0; i < dialSegments.Length; i++)
            {
                if (dialSegments[i] == null) continue;
                bool active = (i + 1) <= dial;
                if (!active)
                {
                    dialSegments[i].color = new Color(0.2f, 0.2f, 0.25f, 0.78f);
                }
                else if (i >= 9)
                {
                    dialSegments[i].color = new Color(1f, 0.35f, 0.15f, 1f);
                }
                else if (i >= 6)
                {
                    dialSegments[i].color = new Color(1f, 0.78f, 0.15f, 1f);
                }
                else
                {
                    dialSegments[i].color = new Color(0.3f, 0.85f, 1f, 1f);
                }
            }

            if (dialPromptText != null && (crankDial == null || !crankDial.IsFullCrank))
            {
                if (dial >= CrankDialController.MaxDial)
                {
                    dialPromptText.gameObject.SetActive(true);
                    dialPromptText.text = "PRESS [F]: FULL CRANK!";
                    dialPromptText.color = new Color(1f, 0.86f, 0.2f);
                }
                else if (overloadFlashTimer <= 0f)
                {
                    dialPromptText.gameObject.SetActive(false);
                }
            }
        }

        private void BuildHudIfMissing()
        {
            GameObject existing = GameObject.Find(HudCanvasName);
            if (existing != null)
            {
                DestroyImmediate(existing);
            }

            GameObject canvasObj = new GameObject(HudCanvasName);
            hudCanvas = canvasObj.AddComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.pixelPerfect = false;
            hudCanvas.sortingOrder = 50;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            BuildOverloadFlash(canvasObj.transform);
            BuildPlayerHealthBar(canvasObj.transform);
            BuildMissionBanner(canvasObj.transform);
            BuildBossHealthBar(canvasObj.transform);
            BuildWeaponSelector(canvasObj.transform);
            BuildRadialWheel(canvasObj.transform);
            BuildBottomHud(canvasObj.transform);
            BuildCrankDialHud(canvasObj.transform);
            BuildDeathOverlay(canvasObj.transform);
            BuildVictoryOverlay(canvasObj.transform);
        }

        private void BuildPlayerHealthBar(Transform parent)
        {
            GameObject root = CreateUIObject("SutradharHealthPanel", parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(28f, -24f);
            rt.sizeDelta = new Vector2(400f, 84f);

            Image bg = root.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.05f, 0.05f, 0.08f, 0.9f);
            bg.raycastTarget = false;

            Text label = CreateText("SutradharLabel", root.transform, "SUTRADHAR", 22, TextAnchor.UpperLeft, new Color(1f, 0.86f, 0.35f));
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.anchorMin = new Vector2(0f, 0.52f);
            label.rectTransform.anchorMax = new Vector2(0.48f, 1f);
            label.rectTransform.offsetMin = new Vector2(14f, 0f);
            label.rectTransform.offsetMax = new Vector2(0f, -8f);

            playerHpText = CreateText("SutradharHpText", root.transform, "1000 / 1000 HP", 22, TextAnchor.UpperRight, Color.white);
            playerHpText.fontStyle = FontStyle.Bold;
            playerHpText.rectTransform.anchorMin = new Vector2(0.45f, 0.52f);
            playerHpText.rectTransform.anchorMax = new Vector2(1f, 1f);
            playerHpText.rectTransform.offsetMin = Vector2.zero;
            playerHpText.rectTransform.offsetMax = new Vector2(-14f, -8f);

            GameObject barBgObj = CreateUIObject("HpBarBg", root.transform);
            RectTransform barRt = barBgObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.14f);
            barRt.anchorMax = new Vector2(1f, 0.46f);
            barRt.offsetMin = new Vector2(14f, 0f);
            barRt.offsetMax = new Vector2(-14f, 0f);
            Image barBg = barBgObj.AddComponent<Image>();
            barBg.sprite = solidWhiteSprite;
            barBg.color = new Color(0.14f, 0.14f, 0.19f, 0.98f);
            barBg.raycastTarget = false;

            GameObject fillObj = CreateUIObject("HpFill", barBgObj.transform);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            playerHpFill = fillObj.AddComponent<Image>();
            playerHpFill.sprite = solidWhiteSprite;
            playerHpFill.type = Image.Type.Filled;
            playerHpFill.fillMethod = Image.FillMethod.Horizontal;
            playerHpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            playerHpFill.fillAmount = 1f;
            playerHpFill.color = new Color(0.95f, 0.76f, 0.18f);
            playerHpFill.raycastTarget = false;

            GameObject flashObj = CreateUIObject("HpFlash", barBgObj.transform);
            RectTransform fRt = flashObj.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            playerHpFlash = flashObj.AddComponent<Image>();
            playerHpFlash.sprite = solidWhiteSprite;
            playerHpFlash.color = new Color(1f, 0.15f, 0.15f, 0f);
            playerHpFlash.raycastTarget = false;
        }

        private void BuildBossHealthBar(Transform parent)
        {
            bossHudRoot = CreateUIObject("VikritBossBar", parent);
            RectTransform rt = bossHudRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -76f);
            rt.sizeDelta = new Vector2(800f, 102f);

            Image bg = bossHudRoot.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.07f, 0.03f, 0.1f, 0.9f);
            bg.raycastTarget = false;

            bossTitleText = CreateText("BossTitle", bossHudRoot.transform, "VIKRIT \u2014 LORD OF DISCORD", 24, TextAnchor.UpperLeft, new Color(0.92f, 0.52f, 1f));
            bossTitleText.fontStyle = FontStyle.Bold;
            bossTitleText.rectTransform.anchorMin = new Vector2(0f, 0.6f);
            bossTitleText.rectTransform.anchorMax = new Vector2(0.7f, 1f);
            bossTitleText.rectTransform.offsetMin = new Vector2(16f, 0f);
            bossTitleText.rectTransform.offsetMax = new Vector2(0f, -6f);

            bossHpText = CreateText("BossHpText", bossHudRoot.transform, "2500 / 2500", 24, TextAnchor.UpperRight, Color.white);
            bossHpText.fontStyle = FontStyle.Bold;
            bossHpText.rectTransform.anchorMin = new Vector2(0.7f, 0.6f);
            bossHpText.rectTransform.anchorMax = new Vector2(1f, 1f);
            bossHpText.rectTransform.offsetMin = Vector2.zero;
            bossHpText.rectTransform.offsetMax = new Vector2(-16f, -6f);

            GameObject barBgObj = CreateUIObject("BossBarBg", bossHudRoot.transform);
            RectTransform barRt = barBgObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.34f);
            barRt.anchorMax = new Vector2(1f, 0.58f);
            barRt.offsetMin = new Vector2(16f, 0f);
            barRt.offsetMax = new Vector2(-16f, 0f);
            Image barBg = barBgObj.AddComponent<Image>();
            barBg.sprite = solidWhiteSprite;
            barBg.color = new Color(0.18f, 0.1f, 0.22f, 0.98f);
            barBg.raycastTarget = false;

            GameObject fillObj = CreateUIObject("BossFill", barBgObj.transform);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            bossHpFill = fillObj.AddComponent<Image>();
            bossHpFill.sprite = solidWhiteSprite;
            bossHpFill.type = Image.Type.Filled;
            bossHpFill.fillMethod = Image.FillMethod.Horizontal;
            bossHpFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            bossHpFill.fillAmount = 1f;
            bossHpFill.color = new Color(0.78f, 0.18f, 0.96f);
            bossHpFill.raycastTarget = false;

            bossStatusBadge = CreateText("BossStatusBadge", bossHudRoot.transform, "PHASE 1 SHIELD", 20, TextAnchor.LowerCenter, new Color(1f, 0.78f, 0.28f));
            bossStatusBadge.fontStyle = FontStyle.Bold;
            bossStatusBadge.rectTransform.anchorMin = new Vector2(0f, 0f);
            bossStatusBadge.rectTransform.anchorMax = new Vector2(1f, 0.32f);
            bossStatusBadge.rectTransform.offsetMin = new Vector2(14f, 6f);
            bossStatusBadge.rectTransform.offsetMax = new Vector2(-14f, 0f);

            bossHudRoot.SetActive(false);
        }

        private void BuildDeathOverlay(Transform parent)
        {
            deathOverlay = CreateUIObject("DeathOverlay", parent);
            RectTransform rt = deathOverlay.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = deathOverlay.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.08f, 0.01f, 0.02f, 0.88f);

            Text title = CreateText("DeathTitle", deathOverlay.transform, "DISSONANCE OVERWHELMED\nPress [R] or Click Retry", 42, TextAnchor.MiddleCenter, new Color(1f, 0.35f, 0.35f));
            title.fontStyle = FontStyle.Bold;
            title.rectTransform.anchoredPosition = new Vector2(0f, 60f);
            title.rectTransform.sizeDelta = new Vector2(960f, 150f);

            CreateActionButton("RetryButton", deathOverlay.transform, new Vector2(0f, -65f), new Vector2(260f, 64f), "Retry", new Color(0.85f, 0.2f, 0.25f), TriggerRespawnOrReload);
            deathOverlay.SetActive(false);
        }

        private void BuildVictoryOverlay(Transform parent)
        {
            victoryOverlay = CreateUIObject("VictoryOverlay", parent);
            RectTransform rt = victoryOverlay.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = victoryOverlay.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.04f, 0.04f, 0.08f, 0.85f);

            victoryTitleText = CreateText("VictoryTitle", victoryOverlay.transform, "HARMONY RESTORED \u2014 Vikrit Defeated!", 40, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.25f));
            victoryTitleText.fontStyle = FontStyle.Bold;
            victoryTitleText.rectTransform.anchoredPosition = new Vector2(0f, 64f);
            victoryTitleText.rectTransform.sizeDelta = new Vector2(1280f, 160f);

            CreateActionButton("PlayAgainButton", victoryOverlay.transform, new Vector2(-150f, -55f), new Vector2(250f, 62f), "Play Again", new Color(0.88f, 0.68f, 0.16f), ReloadCurrentScene);
            CreateActionButton("ContinueButton", victoryOverlay.transform, new Vector2(150f, -55f), new Vector2(280f, 62f), "Continue Exploring", new Color(0.22f, 0.55f, 0.85f), () =>
            {
                victoryOverlay.SetActive(false);
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            });

            victoryOverlay.SetActive(false);
        }

        private void CreateActionButton(
            string name,
            Transform parent,
            Vector2 anchoredPos,
            Vector2 size,
            string label,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = CreateUIObject(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnObj.AddComponent<Image>();
            img.sprite = solidWhiteSprite;
            img.color = bgColor;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            Text txt = CreateText(name + "_Label", btnObj.transform, label, 24, TextAnchor.MiddleCenter, Color.white);
            txt.fontStyle = FontStyle.Bold;
        }

        private void TriggerRespawnOrReload()
        {
            if (healthController != null)
            {
                healthController.RespawnAtCheckpoint();
            }
            else
            {
                ReloadCurrentScene();
            }
        }

        public void RefreshPauseMenuUI()
        {
            StartUI startUI = FindFirstObjectByType<StartUI>(FindObjectsInactive.Include);
            if (startUI == null) return;

            RebrandCanvasTexts(startUI.pauseCanvas, false);
            RebrandCanvasTexts(startUI.optionsCanvas, false);
            RebrandCanvasTexts(startUI.audioCanvas, false);
            RebrandCanvasTexts(startUI.controlsCanvas, true);
        }

        private static void RebrandCanvasTexts(GameObject canvasObj, bool isControlsCanvas)
        {
            if (canvasObj == null) return;

            bool replacedControlsBody = false;

            foreach (TMP_Text tmp in canvasObj.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp == null) continue;
                string txt = tmp.text ?? string.Empty;
                if (txt.IndexOf("3D Game Kit", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    txt.IndexOf("3DGamekit", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tmp.text = "THE RIFF OF CREATION";
                }
                else if (isControlsCanvas && !replacedControlsBody && IsControlsBodyText(tmp.gameObject.name, txt))
                {
                    tmp.text = PauseControlsText;
                    tmp.fontSize = Mathf.Min(tmp.fontSize, 22f);
                    replacedControlsBody = true;
                }
            }

            foreach (Text uiText in canvasObj.GetComponentsInChildren<Text>(true))
            {
                if (uiText == null) continue;
                string txt = uiText.text ?? string.Empty;
                if (txt.IndexOf("3D Game Kit", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    txt.IndexOf("3DGamekit", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    uiText.text = "THE RIFF OF CREATION";
                }
                else if (isControlsCanvas && !replacedControlsBody && IsControlsBodyText(uiText.gameObject.name, txt))
                {
                    uiText.text = PauseControlsText;
                    uiText.fontSize = Mathf.Min(uiText.fontSize, 22);
                    replacedControlsBody = true;
                }
            }
        }

        private static bool IsControlsBodyText(string goName, string text)
        {
            if (goName.IndexOf("Button", System.StringComparison.OrdinalIgnoreCase) >= 0) return false;
            string trimmed = text.Trim();
            if (trimmed.Equals("Back", System.StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Controls", System.StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("Resume", System.StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return text.Length > 25 || goName.IndexOf("Control", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ReloadCurrentScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void BuildOverloadFlash(Transform parent)
        {
            GameObject flashObj = CreateUIObject("OverloadFlash", parent);
            RectTransform rt = flashObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            overloadFlashImage = flashObj.AddComponent<Image>();
            overloadFlashImage.sprite = solidWhiteSprite;
            overloadFlashImage.color = new Color(1f, 0.1f, 0.1f, 0f);
            overloadFlashImage.raycastTarget = false;
            flashObj.SetActive(false);
        }

        private void BuildMissionBanner(Transform parent)
        {
            GameObject obj = CreateUIObject("MissionBanner", parent);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(780f, 50f);

            Image bg = obj.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.05f, 0.05f, 0.09f, 0.88f);
            bg.raycastTarget = false;

            missionObjectiveText = CreateText(
                "MissionText",
                obj.transform,
                "MISSION 1: Seek the Golden Resonance (The Riff) ahead",
                22,
                TextAnchor.MiddleCenter,
                new Color(1f, 0.88f, 0.38f));
            missionObjectiveText.fontStyle = FontStyle.Bold;
        }

        private void BuildWeaponSelector(Transform parent)
        {
            GameObject panel = CreateUIObject("WeaponSelector", parent);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(28f, 24f);
            rt.sizeDelta = new Vector2(320f, 138f);

            Image bg = panel.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.05f, 0.05f, 0.09f, 0.88f);
            bg.raycastTarget = false;

            staffSlotBg = CreateWeaponButton(
                "StaffSlot",
                panel.transform,
                new Vector2(0f, 86f),
                "Resonance Staff (Melee)",
                out staffSlotText,
                () => combatController?.SetWeaponMode(WeaponMode.MeleeStaff));

            riffSlotBg = CreateWeaponButton(
                "RiffSlot",
                panel.transform,
                new Vector2(0f, 40f),
                "The Riff (LOCKED)",
                out riffSlotText,
                () => combatController?.SetWeaponMode(WeaponMode.TheRiff));

            weaponHintText = CreateText("WeaponHint", panel.transform, "Seek The Riff at Shrine", 20, TextAnchor.MiddleCenter, new Color(0.85f, 0.9f, 0.96f));
            weaponHintText.fontStyle = FontStyle.Bold;
            weaponHintText.rectTransform.anchorMin = new Vector2(0f, 0f);
            weaponHintText.rectTransform.anchorMax = new Vector2(1f, 0f);
            weaponHintText.rectTransform.pivot = new Vector2(0.5f, 0f);
            weaponHintText.rectTransform.anchoredPosition = new Vector2(0f, 6f);
            weaponHintText.rectTransform.sizeDelta = new Vector2(0f, 28f);
        }

        private Image CreateWeaponButton(
            string name,
            Transform parent,
            Vector2 anchoredPos,
            string label,
            out Text textComp,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject btnObj = CreateUIObject(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(296f, 40f);

            Image img = btnObj.AddComponent<Image>();
            img.sprite = solidWhiteSprite;
            img.color = new Color(0.12f, 0.12f, 0.16f, 0.9f);

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            textComp = CreateText(name + "_Label", btnObj.transform, label, 20, TextAnchor.MiddleCenter, Color.white);
            textComp.fontStyle = FontStyle.Bold;
            return img;
        }

        private void BuildRadialWheel(Transform parent)
        {
            radialRoot = CreateUIObject("RadialSwarWheel", parent);
            RectTransform rootRt = radialRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0.5f);
            rootRt.anchorMax = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(560f, 560f);
            rootRt.anchoredPosition = Vector2.zero;

            GameObject bgObj = CreateUIObject("WheelBackdrop", radialRoot.transform);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.sizeDelta = new Vector2(520f, 520f);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.sprite = solidWhiteSprite;
            bgImg.color = new Color(0.04f, 0.04f, 0.08f, 0.82f);
            bgImg.raycastTarget = false;

            const float radius = 190f;
            for (int i = 0; i < 7; i++)
            {
                float angleDeg = 90f - (i * (360f / 7f));
                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector2 pos = new Vector2(Mathf.Cos(angleRad) * radius, Mathf.Sin(angleRad) * radius);

                GameObject nodeObj = CreateUIObject($"SwarNode_{i}", radialRoot.transform);
                RectTransform nodeRt = nodeObj.GetComponent<RectTransform>();
                nodeRt.sizeDelta = new Vector2(114f, 114f);
                nodeRt.anchoredPosition = pos;

                Image nodeImg = nodeObj.AddComponent<Image>();
                nodeImg.sprite = solidWhiteSprite;
                nodeImg.color = new Color(0.1f, 0.1f, 0.15f, 0.94f);
                nodeImg.raycastTarget = false;
                wheelNodes[i] = nodeImg;

                SwarMetadata meta = SwarDatabase.Get((SwarType)i);
                Text label = CreateText($"Label_{i}", nodeObj.transform, $"{i + 1}\n{meta.PureName}", 25, TextAnchor.MiddleCenter, Color.white);
                label.fontStyle = FontStyle.Bold;
                wheelNodeLabels[i] = label;
            }

            wheelCenterPureText = CreateText("CenterPure", radialRoot.transform, "Sa", 30, TextAnchor.MiddleCenter, Color.white);
            wheelCenterPureText.fontStyle = FontStyle.Bold;
            wheelCenterPureText.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            wheelCenterPureText.rectTransform.sizeDelta = new Vector2(280f, 44f);

            wheelCenterVikritText = CreateText("CenterVikrit", radialRoot.transform, "Resonant Sa", 22, TextAnchor.MiddleCenter, new Color(0.88f, 0.9f, 0.96f));
            wheelCenterVikritText.fontStyle = FontStyle.Bold;
            wheelCenterVikritText.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            wheelCenterVikritText.rectTransform.sizeDelta = new Vector2(280f, 40f);

            radialRoot.SetActive(false);
        }

        private void BuildBottomHud(Transform parent)
        {
            GameObject pillObj = CreateUIObject("BottomSwarPill", parent);
            RectTransform pillRt = pillObj.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0.5f, 0f);
            pillRt.anchorMax = new Vector2(0.5f, 0f);
            pillRt.pivot = new Vector2(0.5f, 0f);
            pillRt.anchoredPosition = new Vector2(0f, 24f);
            pillRt.sizeDelta = new Vector2(820f, 102f);

            Image pillBg = pillObj.AddComponent<Image>();
            pillBg.sprite = solidWhiteSprite;
            pillBg.color = new Color(0.05f, 0.05f, 0.09f, 0.88f);
            pillBg.raycastTarget = false;

            equippedText = CreateText("EquippedSwarText", pillObj.transform, "Equipped: [1] Sa", 22, TextAnchor.MiddleCenter, Color.white);
            equippedText.fontStyle = FontStyle.Bold;
            equippedText.rectTransform.anchorMin = new Vector2(0f, 0.54f);
            equippedText.rectTransform.anchorMax = new Vector2(1f, 1f);
            equippedText.rectTransform.offsetMin = new Vector2(14f, 0f);
            equippedText.rectTransform.offsetMax = new Vector2(-14f, -4f);

            comboTrailText = CreateText("ComboTrailText", pillObj.transform, "Notes: \u2014", 20, TextAnchor.MiddleCenter, new Color(0.82f, 0.9f, 1f));
            comboTrailText.fontStyle = FontStyle.Bold;
            comboTrailText.rectTransform.anchorMin = new Vector2(0f, 0.18f);
            comboTrailText.rectTransform.anchorMax = new Vector2(1f, 0.54f);
            comboTrailText.rectTransform.offsetMin = new Vector2(14f, 0f);
            comboTrailText.rectTransform.offsetMax = new Vector2(-14f, 0f);

            sustainBarRoot = CreateUIObject("SustainBar", pillObj.transform);
            RectTransform barRt = sustainBarRoot.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.06f, 0.05f);
            barRt.anchorMax = new Vector2(0.94f, 0.16f);
            barRt.offsetMin = Vector2.zero;
            barRt.offsetMax = Vector2.zero;
            Image barBg = sustainBarRoot.AddComponent<Image>();
            barBg.sprite = solidWhiteSprite;
            barBg.color = new Color(0.18f, 0.18f, 0.22f, 0.95f);
            barBg.raycastTarget = false;

            GameObject fillObj = CreateUIObject("Fill", sustainBarRoot.transform);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            sustainFill = fillObj.AddComponent<Image>();
            sustainFill.sprite = solidWhiteSprite;
            sustainFill.type = Image.Type.Filled;
            sustainFill.fillMethod = Image.FillMethod.Horizontal;
            sustainFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            sustainFill.color = new Color(1f, 0.85f, 0.25f);
            sustainFill.raycastTarget = false;
            sustainBarRoot.SetActive(false);

            comboBannerText = CreateText("ComboBanner", parent, "", 36, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.25f));
            comboBannerText.fontStyle = FontStyle.Bold;
            comboBannerText.rectTransform.anchorMin = new Vector2(0.5f, 0.22f);
            comboBannerText.rectTransform.anchorMax = new Vector2(0.5f, 0.22f);
            comboBannerText.rectTransform.sizeDelta = new Vector2(1060f, 84f);
            comboBannerText.gameObject.SetActive(false);
        }

        private void BuildCrankDialHud(Transform parent)
        {
            GameObject dialRoot = CreateUIObject("CrankDialPanel", parent);
            RectTransform rt = dialRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-28f, -24f);
            rt.sizeDelta = new Vector2(360f, 112f);

            Image bg = dialRoot.AddComponent<Image>();
            bg.sprite = solidWhiteSprite;
            bg.color = new Color(0.05f, 0.05f, 0.09f, 0.88f);
            bg.raycastTarget = false;

            Text title = CreateText("DialTitle", dialRoot.transform, "CRANK DIAL", 20, TextAnchor.UpperLeft, new Color(0.85f, 0.88f, 0.95f));
            title.fontStyle = FontStyle.Bold;
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.6f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(14f, -10f);
            title.rectTransform.sizeDelta = new Vector2(190f, 30f);

            dialNumberText = CreateText("DialNumber", dialRoot.transform, "1", 38, TextAnchor.UpperRight, Color.white);
            dialNumberText.fontStyle = FontStyle.Bold;
            dialNumberText.rectTransform.anchorMin = new Vector2(0.65f, 1f);
            dialNumberText.rectTransform.anchorMax = new Vector2(1f, 1f);
            dialNumberText.rectTransform.pivot = new Vector2(1f, 1f);
            dialNumberText.rectTransform.anchoredPosition = new Vector2(-14f, -4f);
            dialNumberText.rectTransform.sizeDelta = new Vector2(90f, 48f);

            GameObject barContainer = CreateUIObject("Segments", dialRoot.transform);
            RectTransform barRt = barContainer.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 0.32f);
            barRt.anchorMax = new Vector2(1f, 0.56f);
            barRt.offsetMin = new Vector2(14f, 0f);
            barRt.offsetMax = new Vector2(-14f, 0f);

            HorizontalLayoutGroup layout = barContainer.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 4f;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;

            for (int i = 0; i < 11; i++)
            {
                GameObject segObj = CreateUIObject($"Seg_{i + 1}", barContainer.transform);
                Image segImg = segObj.AddComponent<Image>();
                segImg.sprite = solidWhiteSprite;
                segImg.color = new Color(0.2f, 0.2f, 0.25f, 0.78f);
                segImg.raycastTarget = false;
                dialSegments[i] = segImg;
            }

            dialPromptText = CreateText("DialPrompt", dialRoot.transform, "", 20, TextAnchor.LowerCenter, new Color(1f, 0.86f, 0.2f));
            dialPromptText.fontStyle = FontStyle.Bold;
            dialPromptText.rectTransform.anchorMin = new Vector2(0f, 0f);
            dialPromptText.rectTransform.anchorMax = new Vector2(1f, 0.3f);
            dialPromptText.rectTransform.offsetMin = new Vector2(8f, 6f);
            dialPromptText.rectTransform.offsetMax = new Vector2(-8f, 0f);
            dialPromptText.gameObject.SetActive(false);
        }

        private GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject obj = CreateUIObject(name, parent);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Text text = obj.AddComponent<Text>();
            text.font = uiFont;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;

            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using Gamekit3D;
using UnityEngine;

namespace CrankToEleven
{
    public class CrankDialController : MonoBehaviour
    {
        public const int MinDial = 1;
        public const int MaxDial = 11;
        public const int OverloadResetDial = 5;
        public const int ExtraTicksForOverload = 4;

        [SerializeField] private float fullCrankDuration = 15f;
        [SerializeField] private int overloadDamage = 120;
        [SerializeField] private Transform theRiff;
        [SerializeField] private Damageable ellenDamageable;
        [SerializeField] private SutradharHealthController sutradharHealth;

        private int currentDial = MinDial;
        private int overloadTicks;
        private bool isFullCrank;
        private float fullCrankTimer;

        private readonly List<Renderer> riffRenderers = new List<Renderer>();
        private readonly List<Color> originalEmissionColors = new List<Color>();
        private readonly List<Color> originalBaseColors = new List<Color>();
        private bool cachedRiffColors;

        public int CurrentDial => currentDial;
        public int OverloadTicks => overloadTicks;
        public bool IsFullCrank => isFullCrank;
        public float FullCrankTimeRemaining => fullCrankTimer;
        public float FullCrankDuration => fullCrankDuration;
        public float DamageMultiplier => isFullCrank ? 3f : 1f;

        public event Action<int> OnDialChanged;
        public event Action<bool> OnFullCrankChanged;
        public event Action OnOverloadTriggered;

        private void Awake()
        {
            if (ellenDamageable == null)
            {
                ellenDamageable = GetComponent<Damageable>();
            }
            if (sutradharHealth == null)
            {
                sutradharHealth = GetComponent<SutradharHealthController>();
            }

            if (theRiff == null)
            {
                GameObject riffObj = GameObject.Find("The_Riff");
                if (riffObj != null)
                {
                    theRiff = riffObj.transform;
                }
            }

            CacheRiffMaterials();
        }

        private void Update()
        {
            if (currentDial >= MaxDial && !isFullCrank)
            {
                if (Input.GetKeyDown(KeyCode.F) || Input.GetMouseButtonDown(2))
                {
                    ActivateFullCrank();
                }
            }

            if (isFullCrank)
            {
                fullCrankTimer -= Time.deltaTime;
                if (fullCrankTimer <= 0f)
                {
                    EndFullCrank();
                }
            }
        }

        public void SetTheRiff(Transform riffTransform)
        {
            theRiff = riffTransform;
            cachedRiffColors = false;
            CacheRiffMaterials();
        }

        public void RegisterNoteOrSustainTick()
        {
            if (isFullCrank)
            {
                return;
            }

            if (currentDial < MaxDial)
            {
                currentDial++;
                overloadTicks = 0;
                OnDialChanged?.Invoke(currentDial);
            }
            else
            {
                overloadTicks++;
                if (overloadTicks >= ExtraTicksForOverload)
                {
                    TriggerOverload();
                }
            }
        }

        public void ActivateFullCrank()
        {
            if (isFullCrank || currentDial < MaxDial)
            {
                return;
            }

            isFullCrank = true;
            fullCrankTimer = fullCrankDuration;
            overloadTicks = 0;
            SetRiffRadiantGold(true);
            OnFullCrankChanged?.Invoke(true);
        }

        public void ResetDialToOne()
        {
            isFullCrank = false;
            fullCrankTimer = 0f;
            currentDial = MinDial;
            overloadTicks = 0;
            SetRiffRadiantGold(false);
            OnFullCrankChanged?.Invoke(false);
            OnDialChanged?.Invoke(currentDial);
        }

        private void EndFullCrank()
        {
            isFullCrank = false;
            fullCrankTimer = 0f;
            currentDial = MinDial;
            overloadTicks = 0;
            SetRiffRadiantGold(false);
            OnFullCrankChanged?.Invoke(false);
            OnDialChanged?.Invoke(currentDial);
        }

        private void TriggerOverload()
        {
            overloadTicks = 0;
            currentDial = OverloadResetDial;

            if (sutradharHealth != null)
            {
                sutradharHealth.TakeDamage(overloadDamage);
            }
            else if (ellenDamageable != null)
            {
                ellenDamageable.isInvulnerable = false;
                var msg = new Damageable.DamageMessage
                {
                    damager = this,
                    amount = overloadDamage,
                    direction = Vector3.up,
                    damageSource = transform.position,
                    throwing = false,
                    stopCamera = false
                };
                ellenDamageable.ApplyDamage(msg);
            }

            StartCoroutine(CameraShakeCoroutine(0.35f, 0.18f));
            OnOverloadTriggered?.Invoke();
            OnDialChanged?.Invoke(currentDial);
        }

        private IEnumerator CameraShakeCoroutine(float duration, float magnitude)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                yield break;
            }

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

        private void CacheRiffMaterials()
        {
            if (cachedRiffColors || theRiff == null)
            {
                return;
            }

            riffRenderers.Clear();
            originalEmissionColors.Clear();
            originalBaseColors.Clear();

            foreach (Renderer r in theRiff.GetComponentsInChildren<Renderer>(true))
            {
                Material mat = r.material;
                if (mat == null)
                {
                    continue;
                }

                riffRenderers.Add(r);
                originalBaseColors.Add(mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white);
                originalEmissionColors.Add(mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.black);
            }

            cachedRiffColors = true;
        }

        private void SetRiffRadiantGold(bool radiant)
        {
            if (theRiff != null)
            {
                theRiff.SendMessage("SetFullCrank", radiant, SendMessageOptions.DontRequireReceiver);
            }

            if (!cachedRiffColors)
            {
                CacheRiffMaterials();
            }

            Color radiantGold = new Color(1f, 0.84f, 0.25f, 1f);
            for (int i = 0; i < riffRenderers.Count; i++)
            {
                Renderer r = riffRenderers[i];
                if (r == null)
                {
                    continue;
                }

                Material mat = r.material;
                if (radiant)
                {
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", radiantGold);
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", radiantGold * 2.2f);
                    }
                }
                else
                {
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", originalBaseColors[i]);
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", originalEmissionColors[i]);
                }
            }
        }
    }
}

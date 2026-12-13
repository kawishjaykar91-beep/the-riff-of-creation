using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CrankToEleven
{
    public class RiffOrbFollower : MonoBehaviour
    {
        [Header("State")]
        public bool isUnlocked;
        public Transform followTarget;
        public Vector3 shoulderOffset = new Vector3(0.55f, 1.55f, 0.25f);

        [Header("Motion")]
        [SerializeField] private float followSmoothSpeed = 7f;
        [SerializeField] private float rotateSpeed = 35f;
        [SerializeField] private float hoverAmplitude = 0.08f;
        [SerializeField] private float hoverFrequency = 2.2f;

        private Vector3 shrineAnchorPosition;
        private Vector3 baseScale;
        private readonly List<Renderer> orbRenderers = new List<Renderer>();
        private Coroutine pulseCoroutine;

        private void Awake()
        {
            shrineAnchorPosition = transform.position;
            baseScale = transform.localScale;
            CacheOrbRenderers();
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);

            if (!isUnlocked)
            {
                float hover = Mathf.Sin(Time.time * hoverFrequency) * hoverAmplitude;
                transform.position = shrineAnchorPosition + new Vector3(0f, hover, 0f);
                return;
            }

            if (followTarget != null)
            {
                float hover = Mathf.Sin(Time.time * hoverFrequency) * (hoverAmplitude * 0.7f);
                Vector3 desiredPos = followTarget.TransformPoint(shoulderOffset) + new Vector3(0f, hover, 0f);
                transform.position = Vector3.Lerp(transform.position, desiredPos, 1f - Mathf.Exp(-followSmoothSpeed * Time.deltaTime));
            }
        }

        public void Unlock(Transform target)
        {
            isUnlocked = true;
            if (target != null)
            {
                followTarget = target;
            }
            Pulse();
        }

        public void SnapToShoulder()
        {
            if (!isUnlocked || followTarget == null) return;
            transform.position = followTarget.TransformPoint(shoulderOffset);
        }

        public void SetShrineAnchor(Vector3 worldPos)
        {
            shrineAnchorPosition = worldPos;
            if (!isUnlocked)
            {
                transform.position = worldPos;
            }
        }

        public Vector3 GetOrbCenterWorldPosition()
        {
            if (orbRenderers.Count == 0)
            {
                CacheOrbRenderers();
            }

            Bounds combined = default;
            bool hasBounds = false;

            for (int i = 0; i < orbRenderers.Count; i++)
            {
                Renderer r = orbRenderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }

            return hasBounds ? combined.center : transform.position;
        }

        public void Pulse()
        {
            if (pulseCoroutine != null)
            {
                StopCoroutine(pulseCoroutine);
            }
            pulseCoroutine = StartCoroutine(PulseCoroutine());
        }

        private IEnumerator PulseCoroutine()
        {
            transform.localScale = baseScale * 1.25f;
            float t = 0f;
            const float duration = 0.2f;
            while (t < duration)
            {
                t += Time.deltaTime;
                transform.localScale = Vector3.Lerp(baseScale * 1.25f, baseScale, t / duration);
                yield return null;
            }
            transform.localScale = baseScale;
        }

        public void RefreshRenderers()
        {
            CacheOrbRenderers();
        }

        private void CacheOrbRenderers()
        {
            orbRenderers.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is MeshRenderer || r is SkinnedMeshRenderer)
                {
                    if (!r.gameObject.name.StartsWith("Shrine_"))
                    {
                        orbRenderers.Add(r);
                    }
                }
            }
        }
    }
}

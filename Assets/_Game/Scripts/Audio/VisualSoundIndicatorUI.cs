using UnityEngine;
using UnityEngine.UI;
using TacticalBR.Core;

namespace TacticalBR.Audio
{
    /// <summary>
    /// Free Fire / BGMI style directional HUD sound indicator ring.
    /// Converts 3D GameEvents.OnSoundEmitted into faded radial ticks around the screen center.
    /// </summary>
    public sealed class VisualSoundIndicatorUI : MonoBehaviour
    {
        private struct ActiveMarker
        {
            public bool active;
            public RectTransform rect;
            public Image image;
            public CanvasGroup group;
            public Vector3 worldOrigin;
            public float remaining;
            public float duration;
        }

        [Header("Listener & UI Ring")]
        [SerializeField] private Transform listenerTransform;
        [SerializeField] private RectTransform indicatorRingRoot;
        [SerializeField] private float ringRadiusPx = 110f;
        [SerializeField] private int poolSize = 8;
        [SerializeField] private float markerLifetime = 1.25f;
        [SerializeField] private float maxDisplayDistance = 140f;

        [Header("Sound Category Colors")]
        [SerializeField] private Color footstepColor = new Color(1f, 0.92f, 0.35f, 0.9f);
        [SerializeField] private Color gunshotColor = new Color(1f, 0.24f, 0.20f, 0.95f);
        [SerializeField] private Color suppressedColor = new Color(0.35f, 0.85f, 1f, 0.8f);
        [SerializeField] private Color vehicleColor = new Color(0.75f, 0.45f, 1f, 0.88f);
        [SerializeField] private Color explosionColor = new Color(1f, 0.45f, 0.05f, 1f);

        private ActiveMarker[] _markers;

        private void Awake()
        {
            if (indicatorRingRoot == null)
                indicatorRingRoot = GetComponent<RectTransform>();

            BuildMarkerPool();
        }

        private void OnEnable()
        {
            GameEvents.OnSoundEmitted += HandleSoundEmitted;
        }

        private void OnDisable()
        {
            GameEvents.OnSoundEmitted -= HandleSoundEmitted;
        }

        public void SetListener(Transform listener) => listenerTransform = listener;

        private void BuildMarkerPool()
        {
            int count = Mathf.Max(2, poolSize);
            _markers = new ActiveMarker[count];
            if (indicatorRingRoot == null) return;

            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"SoundTick_{i}");
                go.transform.SetParent(indicatorRingRoot, false);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(18f, 8f);

                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;

                CanvasGroup cg = go.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                go.SetActive(false);

                _markers[i] = new ActiveMarker
                {
                    rect = rt,
                    image = img,
                    group = cg
                };
            }
        }

        private void HandleSoundEmitted(SoundEvent evt)
        {
            if (listenerTransform == null || _markers == null) return;
            if (evt.Source != null && evt.Source.root == listenerTransform.root) return;
            if (evt.Type == SoundType.Reload || evt.Type == SoundType.EmptyClick || evt.Type == SoundType.UiClick) return;

            float dist = Vector3.Distance(listenerTransform.position, evt.Origin);
            if (dist > Mathf.Min(maxDisplayDistance, Mathf.Max(evt.Radius, 15f))) return;

            int slot = FindFreeOrOldestSlot();
            ref ActiveMarker m = ref _markers[slot];
            m.active = true;
            m.worldOrigin = evt.Origin;
            m.duration = evt.Type == SoundType.Explosion ? markerLifetime * 1.3f : markerLifetime;
            m.remaining = m.duration;

            if (m.image != null)
            {
                m.image.color = evt.Type switch
                {
                    SoundType.Gunshot => gunshotColor,
                    SoundType.SuppressedShot => suppressedColor,
                    SoundType.Vehicle or SoundType.TireScreech => vehicleColor,
                    SoundType.Explosion => explosionColor,
                    _ => footstepColor
                };
            }

            if (m.rect != null) m.rect.gameObject.SetActive(true);
            UpdateMarkerTransform(ref m);
        }

        private void Update()
        {
            if (listenerTransform == null || _markers == null) return;
            float dt = Time.deltaTime;

            for (int i = 0; i < _markers.Length; i++)
            {
                if (!_markers[i].active) continue;

                ref ActiveMarker m = ref _markers[i];
                m.remaining -= dt;
                if (m.remaining <= 0f)
                {
                    m.active = false;
                    if (m.rect != null) m.rect.gameObject.SetActive(false);
                    continue;
                }

                UpdateMarkerTransform(ref m);
                if (m.group != null)
                    m.group.alpha = Mathf.Clamp01(m.remaining / m.duration);
            }
        }

        private void UpdateMarkerTransform(ref ActiveMarker m)
        {
            if (m.rect == null || listenerTransform == null) return;

            Vector3 toSound = m.worldOrigin - listenerTransform.position;
            toSound.y = 0f;
            if (toSound.sqrMagnitude < 0.01f) return;

            Vector3 fwd = listenerTransform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;

            float signedAngle = Vector3.SignedAngle(fwd.normalized, toSound.normalized, Vector3.up);
            float rad = signedAngle * Mathf.Deg2Rad;
            Vector2 offset = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * ringRadiusPx;
            m.rect.anchoredPosition = offset;
            m.rect.localRotation = Quaternion.Euler(0f, 0f, -signedAngle);
        }

        private int FindFreeOrOldestSlot()
        {
            int oldestIdx = 0;
            float minRemaining = float.MaxValue;
            for (int i = 0; i < _markers.Length; i++)
            {
                if (!_markers[i].active) return i;
                if (_markers[i].remaining < minRemaining)
                {
                    minRemaining = _markers[i].remaining;
                    oldestIdx = i;
                }
            }
            return oldestIdx;
        }
    }
}

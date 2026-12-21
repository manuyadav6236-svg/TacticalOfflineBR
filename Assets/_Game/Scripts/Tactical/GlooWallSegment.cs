using System;
using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.Tactical
{
    /// <summary>
    /// Deployable curved energy shield segment implementing IDamageable.
    /// Both player and bot shots damage and shatter it through the unified WeaponSystem pipeline.
    /// </summary>
    public sealed class GlooWallSegment : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 280f;
        [SerializeField] private float autoExpireSeconds = 25f;
        [SerializeField] private MeshRenderer shieldRenderer;
        [SerializeField] private Color intactColor = new Color(0.18f, 0.78f, 1f, 0.72f);
        [SerializeField] private Color damagedColor = new Color(1f, 0.42f, 0.2f, 0.85f);

        private float _currentHealth;
        private float _expireTimer;
        private float _riseProgress;
        private Vector3 _targetScale;
        private bool _isAlive;
        private MaterialPropertyBlock _propBlock;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int DamageRatioId = Shader.PropertyToID("_DamageRatio");

        public bool IsAlive => _isAlive;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => maxHealth;
        public Transform ActorTransform => transform;

        public event Action<GlooWallSegment> OnSegmentDepleted;

        private void Awake()
        {
            _propBlock = new MaterialPropertyBlock();
            if (shieldRenderer == null)
                shieldRenderer = GetComponentInChildren<MeshRenderer>();
        }

        public void ActivateAt(Vector3 position, Quaternion rotation, float overrideMaxHp = -1f)
        {
            maxHealth = overrideMaxHp > 0f ? overrideMaxHp : maxHealth;
            _currentHealth = maxHealth;
            _expireTimer = autoExpireSeconds;
            _riseProgress = 0f;
            _targetScale = transform.localScale;
            _isAlive = true;

            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = new Vector3(_targetScale.x, 0.05f, _targetScale.z);
            gameObject.SetActive(true);
            UpdateVisualTint();
        }

        private void Update()
        {
            if (!_isAlive) return;
            float dt = Time.deltaTime;
            if (_riseProgress < 1f)
            {
                _riseProgress = Mathf.Min(1f, _riseProgress + dt * 6.5f);
                transform.localScale = new Vector3(_targetScale.x, Mathf.Lerp(0.05f, _targetScale.y, _riseProgress), _targetScale.z);
            }
            _expireTimer -= dt;
            if (_expireTimer <= 0f)
                Deplete();
        }

        public void ApplyDamage(DamageInfo info)
        {
            if (!_isAlive || info.IsZoneDamage || info.Amount <= 0f) return;

            _currentHealth = Mathf.Max(0f, _currentHealth - info.Amount);
            UpdateVisualTint();
            GameEvents.RaiseVfx(new VfxEvent(VfxType.GlooHit, info.HitPoint, info.HitPoint, info.HitNormal));

            if (_currentHealth <= 0f)
                Deplete();
        }

        private void Deplete()
        {
            _isAlive = false;
            GameEvents.RaiseVfx(new VfxEvent(VfxType.GlooShatter, transform.position + Vector3.up * 1.1f, transform.position, Vector3.up));
            GameEvents.RaiseSound(new SoundEvent(SoundType.GlooShatter, transform.position, 28f, transform));
            gameObject.SetActive(false);
            OnSegmentDepleted?.Invoke(this);
        }

        private void UpdateVisualTint()
        {
            if (shieldRenderer == null || _propBlock == null) return;
            float ratio = maxHealth > 0.01f ? _currentHealth / maxHealth : 0f;
            _propBlock.SetColor(ColorId, Color.Lerp(damagedColor, intactColor, ratio));
            _propBlock.SetFloat(DamageRatioId, 1f - ratio);
            shieldRenderer.SetPropertyBlock(_propBlock);
        }
    }
}

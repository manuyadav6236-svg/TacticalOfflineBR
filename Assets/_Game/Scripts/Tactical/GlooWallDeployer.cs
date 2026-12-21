using System;
using System.Collections.Generic;
using UnityEngine;
using TacticalBR.Combat;
using TacticalBR.Core;
using TacticalBR.Loot;

namespace TacticalBR.Tactical
{
    /// <summary>
    /// Free Fire style instant deployable Tactical Energy Shield (Gloo Wall) with preview mode,
    /// ground slope snapping, zero-GC object pool, and direct Loot/WeaponSystem integration.
    /// </summary>
    public sealed class GlooWallDeployer : MonoBehaviour
    {
        [Header("Shield Setup")]
        [SerializeField] private GlooWallSegment shieldPrefab;
        [SerializeField] private GameObject previewGhostPrefab;
        [SerializeField] private int poolSize = 8;
        [SerializeField] private float shieldHealth = 280f;

        [Header("Placement Rules")]
        [SerializeField] private Transform aimTransform;
        [SerializeField] private float deployDistance = 3.2f;
        [SerializeField] private float minDeployDistance = 1.6f;
        [SerializeField] private float groundCheckHeight = 3.5f;
        [SerializeField] private float maxGroundDrop = 8f;
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField] private bool requireInventoryCount = true;

        [Header("Connected Systems")]
        [SerializeField] private LootSpawnerAndAutoPickup lootInventory;
        [SerializeField] private WeaponSystem weaponSystem;

        private readonly List<GlooWallSegment> _pool = new List<GlooWallSegment>(8);
        private GameObject _previewGhost;
        private bool _isPreviewing;
        private Vector3 _pendingPos;
        private Quaternion _pendingRot;
        private bool _hasValidPlacement;

        public bool IsPreviewing => _isPreviewing;
        public bool HasValidPlacement => _hasValidPlacement;

        public event Action<bool> OnPreviewStateChanged;
        public event Action<GlooWallSegment> OnShieldDeployed;

        private void Awake()
        {
            if (aimTransform == null) aimTransform = transform;
            if (lootInventory == null) lootInventory = GetComponentInParent<LootSpawnerAndAutoPickup>();
            if (weaponSystem == null) weaponSystem = GetComponentInParent<WeaponSystem>();

            PrewarmPool();

            if (previewGhostPrefab != null)
            {
                _previewGhost = Instantiate(previewGhostPrefab);
                _previewGhost.SetActive(false);
            }
        }

        private void Update()
        {
            if (!_isPreviewing) return;
            ComputePlacement(out _pendingPos, out _pendingRot, out _hasValidPlacement);

            if (_previewGhost != null)
            {
                _previewGhost.SetActive(_hasValidPlacement);
                if (_hasValidPlacement)
                    _previewGhost.transform.SetPositionAndRotation(_pendingPos, _pendingRot);
            }
        }

        #region Public UI / Combat Hooks
        public void BeginPreview()
        {
            if (_isPreviewing) return;
            if (requireInventoryCount && lootInventory != null && lootInventory.GlooCount <= 0)
                return;

            _isPreviewing = true;
            OnPreviewStateChanged?.Invoke(true);
        }

        public void CancelPreview()
        {
            if (!_isPreviewing) return;
            _isPreviewing = false;
            if (_previewGhost != null) _previewGhost.SetActive(false);
            OnPreviewStateChanged?.Invoke(false);
        }

        public bool ConfirmDeploy()
        {
            if (!_isPreviewing) return false;
            ComputePlacement(out _pendingPos, out _pendingRot, out _hasValidPlacement);
            CancelPreview();
            return _hasValidPlacement && SpawnShieldInternal(_pendingPos, _pendingRot);
        }

        /// <summary>
        /// One-tap Free Fire quick-gloo deploy (skips manual preview hold).
        /// </summary>
        public bool TryDeployInstant()
        {
            ComputePlacement(out Vector3 pos, out Quaternion rot, out bool valid);
            if (!valid) return false;
            return SpawnShieldInternal(pos, rot);
        }
        #endregion

        private bool SpawnShieldInternal(Vector3 position, Quaternion rotation)
        {
            if (requireInventoryCount && lootInventory != null && !lootInventory.TryConsumeGlooShield())
                return false;

            if (weaponSystem != null && weaponSystem.IsReloading)
                weaponSystem.CancelReload();

            GlooWallSegment segment = GetOrRecycleSegment();
            if (segment == null) return false;

            segment.ActivateAt(position, rotation, shieldHealth);
            GameEvents.RaiseVfx(new VfxEvent(VfxType.GlooSpawn, position + Vector3.up * 0.6f, position, Vector3.up));
            GameEvents.RaiseSound(new SoundEvent(SoundType.GlooDeploy, position, 26f, transform.root));
            OnShieldDeployed?.Invoke(segment);
            return true;
        }

        private void ComputePlacement(out Vector3 position, out Quaternion rotation, out bool valid)
        {
            Vector3 flatForward = aimTransform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = transform.forward;
            flatForward.Normalize();

            // Clamp against nearby walls so the shield doesn't spawn behind cover
            float clampedDist = deployDistance;
            Vector3 origin = transform.position + Vector3.up * 1.1f;
            if (Physics.Raycast(origin, flatForward, out RaycastHit wallHit, deployDistance, groundMask, QueryTriggerInteraction.Ignore))
            {
                if (wallHit.transform.root != transform.root)
                    clampedDist = Mathf.Max(minDeployDistance, wallHit.distance - 0.35f);
            }

            Vector3 probe = transform.position + flatForward * clampedDist + Vector3.up * groundCheckHeight;
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit groundHit, groundCheckHeight + maxGroundDrop, groundMask, QueryTriggerInteraction.Ignore))
            {
                position = groundHit.point;
                Vector3 alignedForward = Vector3.ProjectOnPlane(flatForward, groundHit.normal).normalized;
                rotation = Quaternion.LookRotation(alignedForward.sqrMagnitude > 0.01f ? alignedForward : flatForward, groundHit.normal);
                valid = true;
            }
            else
            {
                position = transform.position + flatForward * clampedDist;
                rotation = Quaternion.LookRotation(flatForward, Vector3.up);
                valid = true;
            }
        }

        private void PrewarmPool()
        {
            if (shieldPrefab == null) return;
            for (int i = 0; i < Mathf.Max(1, poolSize); i++)
            {
                GlooWallSegment seg = Instantiate(shieldPrefab);
                seg.gameObject.SetActive(false);
                _pool.Add(seg);
            }
        }

        private GlooWallSegment GetOrRecycleSegment()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null && !_pool[i].gameObject.activeSelf)
                    return _pool[i];
            }

            // Oldest-slot recycle keeps memory strictly bounded on low-end phones
            if (_pool.Count > 0)
                return _pool[0];

            if (shieldPrefab == null) return null;
            GlooWallSegment extra = Instantiate(shieldPrefab);
            _pool.Add(extra);
            return extra;
        }
    }
}

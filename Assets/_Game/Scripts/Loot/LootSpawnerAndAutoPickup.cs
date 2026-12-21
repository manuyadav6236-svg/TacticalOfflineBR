using System;
using System.Collections.Generic;
using UnityEngine;
using TacticalBR.Combat;
using TacticalBR.Player;

namespace TacticalBR.Loot
{
    public enum LootCategory
    {
        Weapon,
        Ammo,
        ArmorVest,
        Helmet,
        Medkit,
        Scope,
        Attachment,
        Throwable,
        GlooShield
    }

    [CreateAssetMenu(menuName = "TacticalBR/Loot Table", fileName = "LootTable_")]
    public sealed class LootTableSO : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string itemId;
            public LootCategory category;
            public WeaponTier tier;
            public int quantity;
            [Range(1, 100)] public int weight;
            public GameObject worldPrefab;
            [Tooltip("Optional weapon SO if category == Weapon.")]
            public WeaponDataSO weaponData;
            [Tooltip("Optional attachment SO if category == Scope or Attachment.")]
            public AttachmentDataSO attachmentData;
        }

        public Entry[] entries;

        public Entry RollWeighted(System.Random rng)
        {
            if (entries == null || entries.Length == 0) return default;
            int total = 0;
            for (int i = 0; i < entries.Length; i++) total += Mathf.Max(1, entries[i].weight);
            int roll = rng.Next(0, total);
            int acc = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                acc += Mathf.Max(1, entries[i].weight);
                if (roll < acc) return entries[i];
            }
            return entries[0];
        }
    }

    /// <summary>
    /// Tier-weighted ground loot spawner + throttled zero-GC auto-pickup scanner.
    /// Directly connects to PlayerVitals, WeaponSystem, and GunsmithBuilder.
    /// </summary>
    public sealed class LootSpawnerAndAutoPickup : MonoBehaviour
    {
        [Header("Spawning")]
        [SerializeField] private LootTableSO biomeTable;
        [SerializeField] private Transform[] spawnPoints;
        [SerializeField] private Material[] tierMaterials; // Index 0..4 => Grey, Blue, Purple, Gold, Red
        [SerializeField] private bool spawnOnStart = true;

        [Header("Auto-Pickup Settings")]
        [SerializeField] private Transform collectorTransform;
        [SerializeField] private float scanRadius = 2.6f;
        [SerializeField] private float scanInterval = 0.15f;
        [SerializeField] private LayerMask lootLayer = ~0;
        [SerializeField] private bool autoPickupEnabled = true;
        [SerializeField] private int maxMedkits = 5;
        [SerializeField] private int maxGlooShields = 4;

        [Header("Connected Player Systems")]
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private WeaponSystem weaponSystem;
        [SerializeField] private GunsmithBuilder gunsmithBuilder;

        private readonly Collider[] _overlapBuffer = new Collider[24];
        private readonly List<GroundLootItem> _nearbyManualLoot = new List<GroundLootItem>(12);

        private int _medkitCount;
        private int _glooCount = 1;
        private float _nextScanTime;

        public int MedkitCount => _medkitCount;
        public int GlooCount => _glooCount;
        public event Action<List<GroundLootItem>> OnNearbyLootUpdated;
        public event Action<GroundLootItem> OnItemCollected;

        private void Awake()
        {
            if (collectorTransform == null) collectorTransform = transform;
            if (playerVitals == null) playerVitals = GetComponentInParent<PlayerVitals>();
            if (weaponSystem == null) weaponSystem = GetComponentInParent<WeaponSystem>();
            if (gunsmithBuilder == null) gunsmithBuilder = GetComponentInParent<GunsmithBuilder>();
        }

        private void Start()
        {
            if (spawnOnStart)
                SpawnChunkLoot(Environment.TickCount);
        }

        private void Update()
        {
            if (collectorTransform != null)
                ScanAroundCollector(collectorTransform);
        }

        public void SpawnChunkLoot(int seed)
        {
            if (biomeTable == null || biomeTable.entries == null || biomeTable.entries.Length == 0 || spawnPoints == null)
                return;

            var rng = new System.Random(seed);

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                if (spawnPoints[i] == null) continue;
                LootTableSO.Entry rolled = biomeTable.RollWeighted(rng);
                if (rolled.worldPrefab == null) continue;

                GameObject obj = Instantiate(
                    rolled.worldPrefab,
                    spawnPoints[i].position + Vector3.up * 0.08f,
                    Quaternion.Euler(0f, rng.Next(0, 360), 0f));

                if (obj.TryGetComponent(out GroundLootItem item))
                {
                    Material mat = null;
                    if (tierMaterials != null && tierMaterials.Length > 0)
                    {
                        int matIdx = Mathf.Clamp((int)rolled.tier - 1, 0, tierMaterials.Length - 1);
                        mat = tierMaterials[matIdx];
                    }
                    item.Initialize(rolled, mat);
                }
            }
        }

        public void ScanAroundCollector(Transform collector)
        {
            if (Time.time < _nextScanTime) return;
            _nextScanTime = Time.time + scanInterval;

            _nearbyManualLoot.Clear();
            int hitCount = Physics.OverlapSphereNonAlloc(
                collector.position,
                scanRadius,
                _overlapBuffer,
                lootLayer,
                QueryTriggerInteraction.Collide);

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;
                if (!col.TryGetComponent(out GroundLootItem item) || item.IsClaimed) continue;

                if (autoPickupEnabled && ShouldAutoPickup(item))
                    CollectItem(item);
                else
                    _nearbyManualLoot.Add(item);
            }

            OnNearbyLootUpdated?.Invoke(_nearbyManualLoot);
        }

        public bool TryUseMedkit(float healAmount = 75f)
        {
            if (_medkitCount <= 0 || playerVitals == null || !playerVitals.IsAlive) return false;
            if (playerVitals.CurrentHealth >= playerVitals.MaxHealth) return false;
            _medkitCount--;
            playerVitals.Heal(healAmount);
            return true;
        }

        public bool TryConsumeGlooShield()
        {
            if (_glooCount <= 0) return false;
            _glooCount--;
            return true;
        }

        private bool ShouldAutoPickup(GroundLootItem item)
        {
            int vestTier = playerVitals != null ? playerVitals.VestTier : 0;
            int helmetTier = playerVitals != null ? playerVitals.HelmetTier : 0;

            return item.Category switch
            {
                LootCategory.Ammo => true,
                LootCategory.ArmorVest => (int)item.Tier > vestTier,
                LootCategory.Helmet => (int)item.Tier > helmetTier,
                LootCategory.Medkit => _medkitCount < maxMedkits,
                LootCategory.GlooShield => _glooCount < maxGlooShields,
                _ => false // Weapons & scopes go to manual loot list unless picked explicitly
            };
        }

        public void CollectItem(GroundLootItem item)
        {
            if (item == null || item.IsClaimed) return;

            switch (item.Category)
            {
                case LootCategory.ArmorVest:
                    if (playerVitals != null && (int)item.Tier > playerVitals.VestTier)
                        playerVitals.EquipArmor(false, (int)item.Tier);
                    break;

                case LootCategory.Helmet:
                    if (playerVitals != null && (int)item.Tier > playerVitals.HelmetTier)
                        playerVitals.EquipArmor(true, (int)item.Tier);
                    break;

                case LootCategory.Ammo:
                    if (weaponSystem != null) weaponSystem.AddReserveAmmo(item.Quantity);
                    break;

                case LootCategory.Weapon:
                    if (weaponSystem != null && item.WeaponData != null)
                        weaponSystem.EquipWeapon(item.WeaponData);
                    break;

                case LootCategory.Scope:
                case LootCategory.Attachment:
                    if (gunsmithBuilder != null && item.AttachmentData != null)
                        gunsmithBuilder.TryEquipAttachment(item.AttachmentData);
                    break;

                case LootCategory.Medkit:
                    _medkitCount = Mathf.Min(maxMedkits, _medkitCount + item.Quantity);
                    break;

                case LootCategory.GlooShield:
                    _glooCount = Mathf.Min(maxGlooShields, _glooCount + item.Quantity);
                    break;
            }

            item.MarkPickedUp();
            OnItemCollected?.Invoke(item);
        }
    }
}

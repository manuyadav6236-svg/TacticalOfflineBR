using UnityEngine;
using TacticalBR.Combat;

namespace TacticalBR.Loot
{
    /// <summary>
    /// World ground-loot pickup component. Lives in its own file so Unity can attach it directly to prefabs.
    /// </summary>
    public sealed class GroundLootItem : MonoBehaviour
    {
        public string ItemId { get; private set; }
        public LootCategory Category { get; private set; }
        public WeaponTier Tier { get; private set; }
        public int Quantity { get; private set; }
        public WeaponDataSO WeaponData { get; private set; }
        public AttachmentDataSO AttachmentData { get; private set; }
        public bool IsClaimed { get; private set; }

        [SerializeField] private MeshRenderer tierGlowRing;

        public void Initialize(LootTableSO.Entry data, Material tierMat)
        {
            ItemId = data.itemId;
            Category = data.category;
            Tier = data.tier;
            Quantity = Mathf.Max(1, data.quantity);
            WeaponData = data.weaponData;
            AttachmentData = data.attachmentData;
            IsClaimed = false;
            if (tierGlowRing != null && tierMat != null) tierGlowRing.sharedMaterial = tierMat;
            gameObject.SetActive(true);
        }

        public void MarkPickedUp()
        {
            IsClaimed = true;
            gameObject.SetActive(false); // Ready to return to PoolManager
        }
    }
}

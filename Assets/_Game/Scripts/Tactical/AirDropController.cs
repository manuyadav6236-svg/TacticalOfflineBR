using UnityEngine;
using TacticalBR.Core;
using TacticalBR.Player;

namespace TacticalBR.Tactical
{
    /// <summary>
    /// BGMI-style Air Drop supply crate: descends under parachute, slams with dust shockwave,
    /// and emits billowing crimson-red smoke high into the sky until claimed.
    /// </summary>
    public sealed class AirDropController : MonoBehaviour
    {
        [SerializeField] private float dropAltitude = 55f;
        [SerializeField] private float fallSpeed = 7.5f;
        [SerializeField] private float claimRadius = 3.2f;
        [SerializeField] private float smokeInterval = 0.25f;
        [SerializeField] private LayerMask groundMask = ~0;

        private bool _active;
        private bool _landed;
        private bool _claimed;
        private Vector3 _groundTarget;
        private float _smokeTimer;
        private GameObject _crateVisual;

        public bool IsLanded => _landed;
        public bool IsClaimed => _claimed;

        public void LaunchAirDrop(Vector3 targetXZ)
        {
            if (Physics.Raycast(new Vector3(targetXZ.x, dropAltitude + 20f, targetXZ.z), Vector3.down, out RaycastHit hit, 160f, groundMask, QueryTriggerInteraction.Ignore))
                _groundTarget = hit.point + Vector3.up * 0.7f;
            else
                _groundTarget = new Vector3(targetXZ.x, 0.7f, targetXZ.z);

            transform.position = new Vector3(_groundTarget.x, _groundTarget.y + dropAltitude, _groundTarget.z);
            _active = true;
            _landed = false;
            _claimed = false;

            if (_crateVisual == null)
            {
                _crateVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _crateVisual.name = "AirDropCrate_Mesh";
                _crateVisual.transform.SetParent(transform, false);
                _crateVisual.transform.localScale = new Vector3(1.8f, 1.4f, 1.8f);
                Renderer r = _crateVisual.GetComponent<Renderer>();
                if (r != null)
                {
                    Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    Material m = new Material(sh) { color = new Color(0.82f, 0.14f, 0.14f) };
                    r.sharedMaterial = m;
                }
            }
            _crateVisual.SetActive(true);
            GameEvents.RaiseSound(new SoundEvent(SoundType.Vehicle, transform.position, 120f, transform));
        }

        private void Update()
        {
            if (!_active) return;
            float dt = Time.deltaTime;

            if (!_landed)
            {
                transform.position = Vector3.MoveTowards(transform.position, _groundTarget, fallSpeed * dt);
                if (Vector3.Distance(transform.position, _groundTarget) <= 0.08f)
                {
                    _landed = true;
                    GameEvents.RaiseVfx(new VfxEvent(VfxType.Shockwave, transform.position, transform.position, Vector3.up, 1.3f));
                    GameEvents.RaiseSound(new SoundEvent(SoundType.Explosion, transform.position, 85f, transform));
                }
                return;
            }

            if (!_claimed)
            {
                _smokeTimer -= dt;
                if (_smokeTimer <= 0f)
                {
                    _smokeTimer = smokeInterval;
                    GameEvents.RaiseVfx(new VfxEvent(VfxType.RedSmoke, transform.position + Vector3.up * 0.9f, transform.position, Vector3.up, 1.35f));
                }
            }
        }

        public bool TryClaim(PlayerVitals vitals)
        {
            if (!_landed || _claimed || vitals == null) return false;
            if (Vector3.Distance(transform.position, vitals.transform.position) > claimRadius) return false;

            _claimed = true;
            vitals.EquipArmor(false, 3);
            vitals.EquipArmor(true, 3);
            vitals.Heal(100f);
            GameEvents.RaiseSound(new SoundEvent(SoundType.UiClick, transform.position, 10f, vitals.transform));
            return true;
        }
    }
}

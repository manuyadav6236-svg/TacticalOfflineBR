using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.VFX
{
    /// <summary>
    /// BGMI-grade pooled procedural VFX manager: muzzle flash + dynamic point light, brass bouncing shells,
    /// hypersonic tracers, bullet hole decals, green/red impact mist, Gloo Wall deploy/hit/shatter,
    /// red airdrop smoke column, fire zones, smoke screens, shockwaves, and vehicle fire/explosions.
    /// </summary>
    public sealed class ProceduralVFXManager : MonoBehaviour
    {
        private struct ActiveTracer
        {
            public LineRenderer line;
            public float remaining;
            public float duration;
        }

        private struct ActiveShell
        {
            public Transform transform;
            public Vector3 velocity;
            public float remaining;
            public float groundY;
        }

        [Header("Pool Sizes (60 FPS Mobile Safe)")]
        [SerializeField] private int tracerPoolSize = 20;
        [SerializeField] private int sparkPoolSize = 18;
        [SerializeField] private int shellPoolSize = 14;
        [SerializeField] private int decalPoolSize = 24;
        [SerializeField] private float tracerDuration = 0.085f;
        [SerializeField] private bool useGreenHitMist = true; // Classic BGMI India hit-effect option

        private ActiveTracer[] _tracers;
        private ParticleSystem[] _sparks;
        private ActiveShell[] _shells;
        private GameObject[] _decals;
        private int _sparkCursor;
        private int _shellCursor;
        private int _decalCursor;
        private Material _unlitMat;
        private Material _shellMat;
        private Material _decalMat;
        private Light _muzzleFlashLight;
        private float _muzzleLightTimer;

        private void Awake()
        {
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            if (s != null)
            {
                _unlitMat = new Material(s);
                _decalMat = new Material(s);
                _decalMat.color = new Color(0.08f, 0.08f, 0.08f, 0.85f);
            }

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (lit != null)
            {
                _shellMat = new Material(lit);
                _shellMat.color = new Color(0.95f, 0.72f, 0.20f);
            }

            BuildMuzzleLight();
            BuildTracerPool();
            BuildSparkPool();
            BuildShellPool();
            BuildDecalPool();
        }

        private void OnEnable()
        {
            GameEvents.OnVfxEmitted += HandleVfxEmitted;
            GameEvents.OnHitConfirmed += HandleHitConfirmed;
        }

        private void OnDisable()
        {
            GameEvents.OnVfxEmitted -= HandleVfxEmitted;
            GameEvents.OnHitConfirmed -= HandleHitConfirmed;
        }

        public void SetGreenHitMist(bool green) => useGreenHitMist = green;

        private void HandleHitConfirmed(IDamageable target, DamageInfo info)
        {
            if (info.IsZoneDamage) return;
            Color mistColor = info.HitZone == HitZone.Head
                ? new Color(1f, 0.88f, 0.12f)
                : (useGreenHitMist ? new Color(0.18f, 0.92f, 0.34f) : new Color(0.88f, 0.12f, 0.14f));
            PlayBurst(info.HitPoint, info.HitNormal, mistColor, info.HitZone == HitZone.Head ? 16 : 10, 4.2f, 0.28f, 0.22f);
        }

        private void HandleVfxEmitted(VfxEvent evt)
        {
            switch (evt.Type)
            {
                case VfxType.Tracer:
                    SpawnTracer(evt.StartPosition, evt.EndPosition, new Color(1f, 0.92f, 0.42f, 0.95f));
                    break;

                case VfxType.MuzzleFlash:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(1f, 0.78f, 0.20f), 9, 3.0f * evt.Scale, 0.08f, 0.22f);
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(0.75f, 0.75f, 0.75f, 0.45f), 4, 1.4f, 0.35f, 0.32f);
                    TriggerMuzzleLight(evt.StartPosition);
                    break;

                case VfxType.ShellEject:
                    SpawnShell(evt.StartPosition, evt.Normal);
                    break;

                case VfxType.ImpactSpark:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(1f, 0.62f, 0.20f), 9, 4.0f, 0.20f, 0.14f);
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(0.62f, 0.58f, 0.52f, 0.55f), 4, 1.8f, 0.42f, 0.26f);
                    SpawnDecal(evt.StartPosition, evt.Normal);
                    break;

                case VfxType.BulletHoleDecal:
                    SpawnDecal(evt.StartPosition, evt.Normal);
                    break;

                case VfxType.HitMist:
                    PlayBurst(evt.StartPosition, evt.Normal, useGreenHitMist ? new Color(0.18f, 0.92f, 0.34f) : new Color(0.88f, 0.12f, 0.14f), 10, 3.6f, 0.30f, 0.24f);
                    break;

                case VfxType.HeadshotBurst:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(1f, 0.90f, 0.15f), 18, 5.2f, 0.32f, 0.22f);
                    break;

                case VfxType.GlooSpawn:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.20f, 0.85f, 1f), 22, 4.8f, 0.42f, 0.26f);
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.66f, 0.60f, 0.50f, 0.6f), 10, 2.8f, 0.55f, 0.45f);
                    break;

                case VfxType.GlooHit:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(0.28f, 0.88f, 1f), 10, 4.0f, 0.22f, 0.16f);
                    break;

                case VfxType.GlooShatter:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.32f, 0.90f, 1f), 32, 7.2f, 0.58f, 0.28f);
                    break;

                case VfxType.VehicleSmoke:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.55f, 0.56f, 0.58f, 0.65f), 6, 1.6f * evt.Scale, 0.65f, 0.45f);
                    break;

                case VfxType.VehicleFire:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(1f, 0.36f, 0.05f), 9, 2.6f * evt.Scale, 0.42f, 0.48f);
                    PlayBurst(evt.StartPosition + Vector3.up * 0.4f, Vector3.up, new Color(0.16f, 0.16f, 0.16f, 0.72f), 6, 2.2f, 0.85f, 0.62f);
                    break;

                case VfxType.Explosion:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(1f, 0.38f, 0.06f), 42, 11f * evt.Scale, 0.72f, 0.55f);
                    PlayBurst(evt.StartPosition + Vector3.up * 0.5f, Vector3.up, new Color(0.14f, 0.14f, 0.14f, 0.8f), 20, 6.2f * evt.Scale, 1.25f, 0.95f);
                    TriggerMuzzleLight(evt.StartPosition + Vector3.up * 1.2f, 5.5f, 18f, 0.24f);
                    break;

                case VfxType.Shockwave:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(1f, 0.82f, 0.55f, 0.6f), 16, 8.5f * evt.Scale, 0.32f, 0.40f);
                    break;

                case VfxType.RedSmoke:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.95f, 0.14f, 0.14f, 0.78f), 12, 4.2f * evt.Scale, 2.2f, 1.25f);
                    break;

                case VfxType.FireZone:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(1f, 0.42f, 0.06f, 0.88f), 10, 2.1f * evt.Scale, 0.55f, 0.55f);
                    break;

                case VfxType.SmokeScreen:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.84f, 0.86f, 0.88f, 0.68f), 14, 2.8f * evt.Scale, 2.4f, 2.2f);
                    break;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_muzzleLightTimer > 0f && _muzzleFlashLight != null)
            {
                _muzzleLightTimer -= dt;
                if (_muzzleLightTimer <= 0f) _muzzleFlashLight.enabled = false;
            }

            if (_tracers != null)
            {
                for (int i = 0; i < _tracers.Length; i++)
                {
                    if (_tracers[i].remaining <= 0f || _tracers[i].line == null) continue;
                    _tracers[i].remaining -= dt;
                    if (_tracers[i].remaining <= 0f)
                    {
                        _tracers[i].line.enabled = false;
                    }
                    else
                    {
                        float alpha = Mathf.Clamp01(_tracers[i].remaining / _tracers[i].duration);
                        _tracers[i].line.startColor = new Color(1f, 0.92f, 0.42f, alpha);
                        _tracers[i].line.endColor = new Color(1f, 0.55f, 0.1f, alpha * 0.3f);
                    }
                }
            }

            if (_shells != null)
            {
                for (int i = 0; i < _shells.Length; i++)
                {
                    if (_shells[i].remaining <= 0f || _shells[i].transform == null) continue;
                    ref ActiveShell sh = ref _shells[i];
                    sh.remaining -= dt;
                    sh.velocity += Physics.gravity * dt;
                    sh.transform.position += sh.velocity * dt;
                    sh.transform.Rotate(380f * dt, 520f * dt, 180f * dt);

                    if (sh.transform.position.y < sh.groundY && sh.velocity.y < 0f)
                    {
                        Vector3 p = sh.transform.position;
                        p.y = sh.groundY;
                        sh.transform.position = p;
                        sh.velocity.y = -sh.velocity.y * 0.42f;
                        sh.velocity.x *= 0.65f;
                        sh.velocity.z *= 0.65f;
                    }

                    if (sh.remaining <= 0f)
                        sh.transform.gameObject.SetActive(false);
                }
            }
        }

        private void BuildMuzzleLight()
        {
            GameObject go = new GameObject("MuzzleFlashLight");
            go.transform.SetParent(transform, false);
            _muzzleFlashLight = go.AddComponent<Light>();
            _muzzleFlashLight.type = LightType.Point;
            _muzzleFlashLight.color = new Color(1f, 0.72f, 0.25f);
            _muzzleFlashLight.intensity = 2.6f;
            _muzzleFlashLight.range = 8f;
            _muzzleFlashLight.enabled = false;
        }

        private void TriggerMuzzleLight(Vector3 pos, float intensity = 2.6f, float range = 8f, float duration = 0.06f)
        {
            if (_muzzleFlashLight == null) return;
            _muzzleFlashLight.transform.position = pos;
            _muzzleFlashLight.intensity = intensity;
            _muzzleFlashLight.range = range;
            _muzzleFlashLight.enabled = true;
            _muzzleLightTimer = duration;
        }

        private void BuildTracerPool()
        {
            _tracers = new ActiveTracer[Mathf.Max(4, tracerPoolSize)];
            for (int i = 0; i < _tracers.Length; i++)
            {
                GameObject go = new GameObject($"Tracer_{i}");
                go.transform.SetParent(transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.055f;
                lr.endWidth = 0.014f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                if (_unlitMat != null) lr.sharedMaterial = _unlitMat;
                _tracers[i] = new ActiveTracer { line = lr };
            }
        }

        private void BuildSparkPool()
        {
            _sparks = new ParticleSystem[Mathf.Max(4, sparkPoolSize)];
            for (int i = 0; i < _sparks.Length; i++)
            {
                GameObject go = new GameObject($"ParticlePool_{i}");
                go.transform.SetParent(transform, false);
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = 0.45f;
                var emission = ps.emission; emission.enabled = false;
                var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 36f; shape.radius = 0.14f;
                var rend = ps.GetComponent<ParticleSystemRenderer>();
                if (rend != null && _unlitMat != null) rend.sharedMaterial = _unlitMat;
                _sparks[i] = ps;
            }
        }

        private void BuildShellPool()
        {
            _shells = new ActiveShell[Mathf.Max(4, shellPoolSize)];
            for (int i = 0; i < _shells.Length; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = $"ShellCasing_{i}";
                go.transform.SetParent(transform, false);
                go.transform.localScale = new Vector3(0.028f, 0.028f, 0.075f);
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null && _shellMat != null) r.sharedMaterial = _shellMat;
                go.SetActive(false);
                _shells[i] = new ActiveShell { transform = go.transform };
            }
        }

        private void BuildDecalPool()
        {
            _decals = new GameObject[Mathf.Max(6, decalPoolSize)];
            for (int i = 0; i < _decals.Length; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"BulletDecal_{i}";
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * 0.14f;
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
                Renderer r = go.GetComponent<Renderer>();
                if (r != null && _decalMat != null) r.sharedMaterial = _decalMat;
                go.SetActive(false);
                _decals[i] = go;
            }
        }

        private void SpawnShell(Vector3 pos, Vector3 ejectRight)
        {
            if (_shells == null || _shells.Length == 0) return;
            ref ActiveShell sh = ref _shells[_shellCursor++ % _shells.Length];
            sh.transform.position = pos;
            sh.groundY = Mathf.Max(0.04f, pos.y - 1.4f);
            sh.velocity = ejectRight.normalized * Random.Range(2.4f, 3.8f) + Vector3.up * Random.Range(1.6f, 2.5f);
            sh.remaining = 1.6f;
            sh.transform.gameObject.SetActive(true);
        }

        private void SpawnDecal(Vector3 pos, Vector3 normal)
        {
            if (_decals == null || _decals.Length == 0) return;
            GameObject go = _decals[_decalCursor++ % _decals.Length];
            if (normal.sqrMagnitude < 0.01f) normal = Vector3.up;
            go.transform.SetPositionAndRotation(pos + normal * 0.015f, Quaternion.LookRotation(-normal));
            go.SetActive(true);
        }

        private void SpawnTracer(Vector3 start, Vector3 end, Color color)
        {
            if (_tracers == null || _tracers.Length == 0) return;
            for (int i = 0; i < _tracers.Length; i++)
            {
                if (_tracers[i].remaining <= 0f)
                {
                    LineRenderer lr = _tracers[i].line;
                    lr.SetPosition(0, start);
                    lr.SetPosition(1, end);
                    lr.startColor = color;
                    lr.endColor = new Color(color.r, color.g, color.b, 0.25f);
                    lr.enabled = true;
                    _tracers[i].duration = tracerDuration;
                    _tracers[i].remaining = tracerDuration;
                    return;
                }
            }
        }

        private void PlayBurst(Vector3 pos, Vector3 normal, Color color, int count, float speed, float lifetime, float size)
        {
            if (_sparks == null || _sparks.Length == 0) return;
            ParticleSystem ps = _sparks[_sparkCursor++ % _sparks.Length];
            if (ps == null) return;
            ps.transform.position = pos;
            ps.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.up);
            var main = ps.main;
            main.startColor = color;
            main.startSpeed = speed;
            main.startLifetime = lifetime;
            main.startSize = size;
            ps.Clear();
            ps.Emit(count);
        }
    }
}

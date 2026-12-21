using UnityEngine;
using TacticalBR.Core;

namespace TacticalBR.VFX
{
    /// <summary>
    /// Zero-external-asset pooled procedural VFX manager handling muzzle flashes, bullet tracers,
    /// shell ejections, impact/headshot sparks, Gloo Wall spawn/hit/shatter bursts, exhaust smoke, and explosions.
    /// </summary>
    public sealed class ProceduralVFXManager : MonoBehaviour
    {
        private struct ActiveTracer
        {
            public LineRenderer line;
            public float remaining;
            public float duration;
        }

        [Header("Pool Sizes (Low-End Mobile Safe)")]
        [SerializeField] private int tracerPoolSize = 18;
        [SerializeField] private int sparkPoolSize = 12;
        [SerializeField] private float tracerDuration = 0.08f;

        private ActiveTracer[] _tracers;
        private ParticleSystem[] _sparks;
        private int _sparkCursor;
        private Material _unlitMat;

        private void Awake()
        {
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color");
            if (s != null) _unlitMat = new Material(s);

            BuildTracerPool();
            BuildSparkPool();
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

        private void HandleHitConfirmed(IDamageable target, DamageInfo info)
        {
            if (info.IsZoneDamage) return;
            if (info.HitZone == HitZone.Head)
                PlayBurst(info.HitPoint, info.HitNormal, new Color(1f, 0.85f, 0.15f), 14, 4.5f, 0.25f);
            else
                PlayBurst(info.HitPoint, info.HitNormal, new Color(1f, 0.55f, 0.18f), 8, 3.0f, 0.18f);
        }

        private void HandleVfxEmitted(VfxEvent evt)
        {
            switch (evt.Type)
            {
                case VfxType.Tracer:
                    SpawnTracer(evt.StartPosition, evt.EndPosition, new Color(1f, 0.90f, 0.35f, 0.9f));
                    break;

                case VfxType.MuzzleFlash:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(1f, 0.82f, 0.25f), 7, 2.2f * evt.Scale, 0.08f);
                    break;

                case VfxType.ShellEject:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(0.88f, 0.72f, 0.32f), 2, 2.6f, 0.22f);
                    break;

                case VfxType.ImpactSpark:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(1f, 0.60f, 0.22f), 7, 3.2f, 0.18f);
                    break;

                case VfxType.HeadshotBurst:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(1f, 0.90f, 0.20f), 14, 4.5f, 0.28f);
                    break;

                case VfxType.GlooSpawn:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.20f, 0.84f, 1f), 18, 4.2f, 0.40f);
                    break;

                case VfxType.GlooHit:
                    PlayBurst(evt.StartPosition, evt.Normal, new Color(0.28f, 0.88f, 1f), 8, 3.5f, 0.20f);
                    break;

                case VfxType.GlooShatter:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.35f, 0.92f, 1f), 26, 6.2f, 0.48f);
                    break;

                case VfxType.VehicleSmoke:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(0.62f, 0.64f, 0.66f, 0.65f), 5, 1.5f * evt.Scale, 0.45f);
                    break;

                case VfxType.Explosion:
                    PlayBurst(evt.StartPosition, Vector3.up, new Color(1f, 0.38f, 0.08f), 36, 9.5f * evt.Scale, 0.65f);
                    break;
            }
        }

        private void Update()
        {
            if (_tracers == null) return;
            float dt = Time.deltaTime;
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
                    Color c = new Color(1f, 0.9f, 0.35f, alpha);
                    _tracers[i].line.startColor = c;
                    _tracers[i].line.endColor = new Color(1f, 0.55f, 0.1f, alpha * 0.4f);
                }
            }
        }

        private void BuildTracerPool()
        {
            int count = Mathf.Max(4, tracerPoolSize);
            _tracers = new ActiveTracer[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"Tracer_{i}");
                go.transform.SetParent(transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.045f;
                lr.endWidth = 0.015f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                if (_unlitMat != null) lr.sharedMaterial = _unlitMat;
                _tracers[i] = new ActiveTracer { line = lr };
            }
        }

        private void BuildSparkPool()
        {
            int count = Mathf.Max(4, sparkPoolSize);
            _sparks = new ParticleSystem[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject($"ParticlePool_{i}");
                go.transform.SetParent(transform, false);
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startSize = 0.16f;
                main.gravityModifier = 0.55f;

                var emission = ps.emission;
                emission.enabled = false;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 32f;
                shape.radius = 0.12f;

                var rend = ps.GetComponent<ParticleSystemRenderer>();
                if (rend != null && _unlitMat != null) rend.sharedMaterial = _unlitMat;
                _sparks[i] = ps;
            }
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

        private void PlayBurst(Vector3 pos, Vector3 normal, Color color, int count, float speed, float lifetime)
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

            ps.Clear();
            ps.Emit(count);
        }
    }
}

using UnityEngine;

namespace TacticalBR.Combat
{
    /// <summary>
    /// Deterministic spray-pattern recoil & spread solver supporting ADS, crouch/prone dampening,
    /// attachment modifiers, and smooth camera recovery (also powers Training & Recoil Lab).
    /// </summary>
    public sealed class RecoilPatternSolver
    {
        private int _shotIndex;
        private float _timeSinceLastShot;
        private Vector2 _currentOffset;
        private Vector2 _targetOffset;

        public int ShotIndex => _shotIndex;
        public Vector2 CurrentCameraOffset => _currentOffset;

        public Vector2 EvaluateShotKick(
            in ComputedWeaponStats stats,
            bool isAds,
            bool isCrouched,
            bool isProne,
            bool isMoving)
        {
            float stanceMult = isProne ? 0.62f : (isCrouched ? 0.78f : 1.0f);
            float adsMult = isAds ? 0.85f : 1.15f;
            float moveMult = isMoving ? 1.12f : 1.0f;
            float totalMult = stanceMult * adsMult * moveMult;

            float horiz;
            float vert;

            if (stats.recoilPattern != null && stats.recoilPattern.Length > 0)
            {
                int idx = Mathf.Min(_shotIndex, stats.recoilPattern.Length - 1);
                Vector2 patternStep = stats.recoilPattern[idx];
                horiz = patternStep.x * stats.horizontalRecoil * totalMult;
                vert = patternStep.y * stats.verticalRecoil * totalMult;
            }
            else
            {
                // Predictable fallback curve: climbs vertically first, then drifts left/right
                float swayWave = Mathf.Sin(_shotIndex * 0.75f);
                float randomJitter = Random.Range(-0.22f, 0.22f);
                horiz = (swayWave + randomJitter) * stats.horizontalRecoil * totalMult;
                vert = Mathf.Lerp(1.0f, 0.68f, Mathf.Clamp01(_shotIndex / 22f)) * stats.verticalRecoil * totalMult;
            }

            Vector2 kick = new Vector2(horiz, vert);
            _targetOffset += kick;
            _shotIndex++;
            _timeSinceLastShot = 0f;
            return kick;
        }

        public float ComputeSpreadDegrees(
            in ComputedWeaponStats stats,
            bool isAds,
            bool isCrouched,
            bool isProne,
            bool isMoving)
        {
            float baseSpread = isAds ? stats.adsSpreadDeg : stats.hipfireSpreadDeg;
            float stanceMult = isProne ? 0.65f : (isCrouched ? 0.82f : 1.0f);
            float moveMult = isMoving ? (isAds ? 1.25f : 1.45f) : 1.0f;
            float bloom = Mathf.Min(_shotIndex * (isAds ? 0.06f : 0.16f), isAds ? 0.9f : 2.8f);
            return (baseSpread * stanceMult * moveMult) + bloom;
        }

        public void TickRecovery(float deltaTime, float recoverySpeed = 12f, float patternResetDelay = 0.24f)
        {
            _timeSinceLastShot += deltaTime;

            if (_timeSinceLastShot >= patternResetDelay)
            {
                _shotIndex = 0;
                _targetOffset = Vector2.Lerp(_targetOffset, Vector2.zero, deltaTime * recoverySpeed * 0.75f);
            }

            _currentOffset = Vector2.Lerp(_currentOffset, _targetOffset, deltaTime * (recoverySpeed * 1.4f));
        }

        public void ResetPattern()
        {
            _shotIndex = 0;
            _timeSinceLastShot = 0f;
            _currentOffset = Vector2.zero;
            _targetOffset = Vector2.zero;
        }
    }
}

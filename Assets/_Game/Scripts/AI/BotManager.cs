using System;
using System.Collections.Generic;
using UnityEngine;
using TacticalBR.Core;
using TacticalBR.Match;
using TacticalBR.Player;

namespace TacticalBR.AI
{
    /// <summary>
    /// Scalable manager for 50-100 offline bots using round-robin distance LOD tick budgeting
    /// so low-end Android devices maintain smooth frame times.
    /// </summary>
    public sealed class BotManager : MonoBehaviour
    {
        [Header("Player & Zone References")]
        [SerializeField] private Transform playerTransform;
        [SerializeField] private PlayerVitals playerVitals;
        [SerializeField] private ZoneController zoneController;

        [Header("Initial Bots & Optional Spawning")]
        [SerializeField] private BotAIStateMachine[] prePlacedBots;
        [SerializeField] private BotAIStateMachine botPrefab;
        [SerializeField] private int autoSpawnCount;
        [SerializeField] private float spawnRingRadius = 180f;

        [Header("LOD Tick Scheduler (Low-End Mobile)")]
        [SerializeField] private float nearPlayerDistance = 55f;
        [SerializeField] private int lodBatchPerFrame = 12;

        private readonly List<BotAIStateMachine> _bots = new List<BotAIStateMachine>(100);
        private int _batchCursor;
        private int _aliveCount;

        public int AliveBotCount => _aliveCount;
        public IReadOnlyList<BotAIStateMachine> Bots => _bots;

        public event Action<int> OnAliveBotCountChanged;

        private void OnEnable()
        {
            GameEvents.OnActorEliminated += HandleActorEliminated;
        }

        private void OnDisable()
        {
            GameEvents.OnActorEliminated -= HandleActorEliminated;
        }

        private void Start()
        {
            if (zoneController != null && playerVitals != null)
                zoneController.RegisterActor(playerVitals);

            if (prePlacedBots != null)
            {
                for (int i = 0; i < prePlacedBots.Length; i++)
                    RegisterBot(prePlacedBots[i]);
            }

            if (botPrefab != null && autoSpawnCount > 0)
                SpawnBotsAroundMap(autoSpawnCount);
        }

        public void RegisterBot(BotAIStateMachine bot)
        {
            if (bot == null || _bots.Contains(bot)) return;
            _bots.Add(bot);

            if (zoneController != null)
            {
                bot.SetZoneInfo(zoneController.CurrentCenter, zoneController.CurrentRadius);
                if (bot.Vitals != null) zoneController.RegisterActor(bot.Vitals);
            }

            RecountAliveBots();
        }

        public void UnregisterBot(BotAIStateMachine bot)
        {
            if (bot == null) return;
            if (_bots.Remove(bot))
            {
                if (zoneController != null && bot.Vitals != null)
                    zoneController.UnregisterActor(bot.Vitals);
                RecountAliveBots();
            }
        }

        public void SpawnBotsAroundMap(int count)
        {
            if (botPrefab == null || count <= 0) return;
            Vector3 center = zoneController != null ? zoneController.CurrentCenter : transform.position;

            for (int i = 0; i < count; i++)
            {
                float angle = (Mathf.PI * 2f / count) * i;
                Vector3 pos = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * UnityEngine.Random.Range(spawnRingRadius * 0.25f, spawnRingRadius);
                BotAIStateMachine spawned = Instantiate(botPrefab, pos, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));

                BotDifficulty tier = (i % 4) switch
                {
                    0 => BotDifficulty.Rookie,
                    1 => BotDifficulty.Tactical,
                    2 => BotDifficulty.Veteran,
                    _ => BotDifficulty.Nightmare
                };
                spawned.ApplyDifficultyProfile(tier);
                RegisterBot(spawned);
            }
        }

        private void Update()
        {
            if (_bots.Count == 0 || playerTransform == null) return;

            int evaluations = Mathf.Min(lodBatchPerFrame, _bots.Count);
            float nearSq = nearPlayerDistance * nearPlayerDistance;
            Vector3 playerPos = playerTransform.position;

            for (int i = 0; i < evaluations; i++)
            {
                if (_batchCursor >= _bots.Count) _batchCursor = 0;
                BotAIStateMachine bot = _bots[_batchCursor++];
                if (bot == null || !bot.gameObject.activeInHierarchy) continue;

                float distSq = (bot.transform.position - playerPos).sqrMagnitude;
                bot.SetThinkLod(distSq <= nearSq);
            }
        }

        private void HandleActorEliminated(Transform victim, Transform killer, string weaponId)
        {
            RecountAliveBots();
        }

        private void RecountAliveBots()
        {
            int count = 0;
            for (int i = 0; i < _bots.Count; i++)
            {
                BotAIStateMachine bot = _bots[i];
                if (bot != null && bot.Vitals != null && bot.Vitals.IsAlive)
                    count++;
            }

            if (count != _aliveCount)
            {
                _aliveCount = count;
                OnAliveBotCountChanged?.Invoke(_aliveCount);
            }
        }
    }
}

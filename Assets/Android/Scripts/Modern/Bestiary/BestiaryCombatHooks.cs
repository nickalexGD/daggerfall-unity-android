// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Wires combat events into BestiaryStore: kills, encounters, immune hits.
    /// Strict player-attack-only: nearby creature infighting and enemies hitting the
    /// player never log Bestiary encounters / immunity / scholar toasts.
    /// Lightweight MonoBehaviour owned by BestiaryBootstrap.
    /// </summary>
    public class BestiaryCombatHooks : MonoBehaviour
    {
        /// <summary>Max distance (meters) for enemy→player HUD target-bar engagement.</summary>
        public const float MaxEncounterDistance = 14f;

        /// <summary>How long a player-attacked mark stays valid before pruning.</summary>
        const float PlayerAttackedTtlSeconds = 300f;

        /// <summary>Bounded set of enemy instance IDs the player personally attacked.</summary>
        static readonly Dictionary<int, float> playerAttackedEnemyTimes =
            new Dictionary<int, float>(32);

        void OnEnable()
        {
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
        }

        void OnDisable()
        {
            EnemyDeath.OnEnemyDeath -= OnEnemyDeath;
            // Clear on disable/load so marks never leak across sessions/scenes.
            playerAttackedEnemyTimes.Clear();
        }

        void OnEnemyDeath(object sender, System.EventArgs e)
        {
            EnemyDeath death = sender as EnemyDeath;
            if (death == null)
                return;

            DaggerfallEntityBehaviour beh = death.GetComponent<DaggerfallEntityBehaviour>();
            if (beh == null)
                return;

            EnemyEntity slain = beh.Entity as EnemyEntity;
            if (slain == null)
                return;

            int id = beh.GetInstanceID();
            // Only record kills for enemies the player personally attacked.
            // Nearby creature infighting must never add Bestiary entries / scholar toasts.
            if (!WasPlayerAttacked(id))
                return;

            BestiaryStore.RecordKill((MobileTypes)slain.MobileEnemy.ID);
            playerAttackedEnemyTimes.Remove(id);
        }

        /// <summary>
        /// Mark an enemy instance as personally attacked by the player.
        /// Called from melee engage / immune hit / spell damage paths only.
        /// </summary>
        public static void MarkPlayerAttacked(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return;
            if (!(enemy.Entity is EnemyEntity))
                return;

            int id = enemy.GetInstanceID();
            playerAttackedEnemyTimes[id] = Time.unscaledTime;

            if (playerAttackedEnemyTimes.Count > 64)
                PrunePlayerAttacked();
        }

        public static bool WasPlayerAttacked(int instanceId)
        {
            float t;
            if (!playerAttackedEnemyTimes.TryGetValue(instanceId, out t))
                return false;
            if (Time.unscaledTime - t > PlayerAttackedTtlSeconds)
            {
                playerAttackedEnemyTimes.Remove(instanceId);
                return false;
            }
            return true;
        }

        static void PrunePlayerAttacked()
        {
            float now = Time.unscaledTime;
            List<int> stale = null;
            foreach (var kv in playerAttackedEnemyTimes)
            {
                if (now - kv.Value > PlayerAttackedTtlSeconds)
                {
                    if (stale == null)
                        stale = new List<int>();
                    stale.Add(kv.Key);
                }
            }
            if (stale == null)
                return;
            for (int i = 0; i < stale.Count; i++)
                playerAttackedEnemyTimes.Remove(stale[i]);
        }

        /// <summary>
        /// Player melee swing engaging an enemy (hit / miss / block / immune).
        /// Marks player-attacked and logs Bestiary encounter.
        /// </summary>
        public static void OnPlayerAttackedEnemy(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return;
            MarkPlayerAttacked(enemy);
            BestiaryStore.NotifyEnemyEngaged(enemy);
        }

        /// <summary>Called from CombatFeedback when player damages a foe (melee/spell).</summary>
        public static void OnEnemyDamaged(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return;
            MarkPlayerAttacked(enemy);
            BestiaryStore.NotifyEnemyEngaged(enemy);
        }

        /// <summary>Called from WeaponManager when material is ineffective.</summary>
        public static void OnImmuneHit(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return;
            MarkPlayerAttacked(enemy);
            BestiaryStore.NotifyImmuneAgainst(enemy);
        }

        /// <summary>
        /// Called when an enemy deals actual damage to the player.
        /// Updates HUD target health bar only — never logs Bestiary encounters,
        /// immunities, or scholar toasts until the player attacks that creature.
        /// </summary>
        public static void OnPlayerAttackedBy(DaggerfallEntityBehaviour source)
        {
            if (source == null || GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;

            // Direct enemy combat only — ignore non-EnemyEntity / ambient sources.
            if (!(source.Entity is EnemyEntity))
                return;

            float dist = Vector3.Distance(
                source.transform.position,
                GameManager.Instance.PlayerObject.transform.position);
            if (dist > MaxEncounterDistance)
                return;

            // HUD target bar only — do not log Bestiary from being hit.
            CombatFeedback.MarkEnemyEngaged(source, playerAttacked: false);
        }
    }
}

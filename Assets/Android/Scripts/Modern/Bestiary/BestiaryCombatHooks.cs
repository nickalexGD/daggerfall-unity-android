// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Wires combat events into BestiaryStore: kills, encounters, immune hits.
    /// Lightweight MonoBehaviour owned by BestiaryBootstrap.
    /// </summary>
    public class BestiaryCombatHooks : MonoBehaviour
    {
        /// <summary>Max distance (meters) for enemy→player encounter logging.</summary>
        public const float MaxEncounterDistance = 14f;

        void OnEnable()
        {
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
        }

        void OnDisable()
        {
            EnemyDeath.OnEnemyDeath -= OnEnemyDeath;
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

            BestiaryStore.RecordKill((MobileTypes)slain.MobileEnemy.ID);
        }

        /// <summary>Called from CombatFeedback.MarkEnemyDamaged when player damages a foe.</summary>
        public static void OnEnemyDamaged(DaggerfallEntityBehaviour enemy)
        {
            BestiaryStore.NotifyEnemyEngaged(enemy);
        }

        /// <summary>Called from WeaponManager when material is ineffective.</summary>
        public static void OnImmuneHit(DaggerfallEntityBehaviour enemy)
        {
            BestiaryStore.NotifyImmuneAgainst(enemy);
        }

        /// <summary>
        /// Called when an enemy deals actual damage to the player.
        /// Only active EnemyEntity sources in close combat — never ambient/unattributed damage.
        /// MarkEnemyEngaged records the encounter (and immunity toast on first true-immunity foe).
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

            // Keep the HUD target bar on the attacker and record Bestiary encounter once
            // via MarkEnemyEngaged → OnEnemyDamaged (no duplicate NotifyEnemyEngaged).
            CombatFeedback.MarkEnemyEngaged(source);
        }
    }
}

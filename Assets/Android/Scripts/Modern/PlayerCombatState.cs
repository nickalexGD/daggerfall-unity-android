// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Single answer to "is the player fighting right now", shared by passive HP regen and the
    /// combat potion lock. Stricter than GameManager.AreEnemiesNearby, which also counts foes
    /// behind walls and idle spawners.
    /// </summary>
    public static class PlayerCombatState
    {
        /// <summary>Stay in combat this long after the last foe loses sight of the player.</summary>
        public const float SightGraceSeconds = 4f;
        /// <summary>Stay in combat this long after an enemy last damaged the player.</summary>
        public const float HitGraceSeconds = 6f;
        const float ScanInterval = 0.2f;

        const float Never = -1000f;

        static float lastThreatTime = Never;
        static float lastEnemyHitTime = Never;
        static float nextScanTime = Never;
        static bool threatInSight;

        /// <summary>
        /// True while a living hostile targets the player with line of sight, or within the grace
        /// windows above. Grace uses game time, so pausing in the inventory cannot run it out.
        /// </summary>
        public static bool IsInCombat
        {
            get
            {
                Refresh();
                return threatInSight
                    || Time.time - lastThreatTime < SightGraceSeconds
                    || Time.time - lastEnemyHitTime < HitGraceSeconds;
            }
        }

        /// <summary>Must be polled during gameplay so the sight grace starts when contact is lost.</summary>
        public static void Refresh()
        {
            if (Time.unscaledTime < nextScanTime)
                return;
            nextScanTime = Time.unscaledTime + ScanInterval;
            threatInSight = HasHostileInSight();
            if (threatInSight)
                lastThreatTime = Time.time;
        }

        public static void NotifyEnemyHitPlayer()
        {
            lastEnemyHitTime = Time.time;
        }

        /// <summary>Forget the previous session's fight on load / new game.</summary>
        public static void Reset()
        {
            lastThreatTime = Never;
            lastEnemyHitTime = Never;
            nextScanTime = Never;
            threatInSight = false;
        }

        static bool HasHostileInSight()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntityBehaviour == null)
                return false;

            DaggerfallEntityBehaviour player = GameManager.Instance.PlayerEntityBehaviour;
            foreach (DaggerfallEntityBehaviour behaviour in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (behaviour == null)
                    continue;
                EnemyEntity enemy = behaviour.Entity as EnemyEntity;
                if (enemy == null || enemy.CurrentHealth <= 0 || enemy.Team == MobileTeams.PlayerAlly)
                    continue;

                EnemySenses senses = behaviour.GetComponent<EnemySenses>();
                if (senses == null || senses.Target != player || !senses.TargetInSight)
                    continue;

                EnemyMotor motor = behaviour.GetComponent<EnemyMotor>();
                if (motor != null && motor.IsHostile)
                    return true;
            }
            return false;
        }
    }
}

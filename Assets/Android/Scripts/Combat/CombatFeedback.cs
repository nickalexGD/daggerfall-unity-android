// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    public enum CombatTextKind
    {
        PhysicalDamage,
        SpellDamage,
        CriticalOrBackstab,
        Miss,
        Blocked,
        Ineffective,
    }

    /// <summary>
    /// Shared combat feedback helpers for floating text + enemy health bars.
    /// </summary>
    public static class CombatFeedback
    {
        /// <summary>Set by FormulaHelper when Critical Strike to-hit roll succeeds this attack.</summary>
        public static bool LastHitWasCriticalStrike;

        /// <summary>Set by FormulaHelper when a backstab multiplies damage.</summary>
        public static bool LastHitWasBackstab;

        /// <summary>Set by FormulaHelper when weapon material cannot hurt the target.</summary>
        public static bool LastHitWasIneffective;

        /// <summary>Entity currently under the player's reticle (updated each frame).</summary>
        public static DaggerfallEntityBehaviour ReticleTarget;

        /// <summary>Recently damaged enemies (entityBehaviour → unscaledTime of last damage).</summary>
        public static readonly System.Collections.Generic.Dictionary<int, float> DamagedEnemyTimes =
            new System.Collections.Generic.Dictionary<int, float>();

        public const float DamagedEnemyShowSeconds = 4.5f;

        /// <summary>When true, DecreaseHealth will not emit floating combat text (caller already did).</summary>
        public static bool SuppressNextHealthFeedback;

        public static void BeginAttackResolution()
        {
            LastHitWasCriticalStrike = false;
            LastHitWasBackstab = false;
            LastHitWasIneffective = false;
        }

        public static void MarkEnemyDamaged(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return;
            DamagedEnemyTimes[enemy.GetInstanceID()] = Time.unscaledTime;

            // Bestiary encounter logging (Witcher-style discovery)
            BestiaryCombatHooks.OnEnemyDamaged(enemy);

            // Keep fixed HUD target bar in sync with recent hits
            if (DaggerfallUI.Instance != null && DaggerfallUI.Instance.DaggerfallHUD != null
                && DaggerfallUI.Instance.DaggerfallHUD.TargetHealthBar != null)
            {
                DaggerfallUI.Instance.DaggerfallHUD.TargetHealthBar.NotifyDamaged(enemy);
            }
        }

        public static bool WasRecentlyDamaged(DaggerfallEntityBehaviour enemy)
        {
            if (enemy == null)
                return false;
            float t;
            if (!DamagedEnemyTimes.TryGetValue(enemy.GetInstanceID(), out t))
                return false;
            return Time.unscaledTime - t <= DamagedEnemyShowSeconds;
        }

        public static void Spawn(Vector3 worldPosition, int amount, CombatTextKind kind)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.ShowFloatingCombatText)
                return;

            FloatingCombatTextOverlay.EnsureExists();
            FloatingCombatTextOverlay.Instance.Spawn(worldPosition, amount, kind);
        }

        public static void SpawnLabel(Vector3 worldPosition, string text, CombatTextKind kind)
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.ShowFloatingCombatText)
                return;

            FloatingCombatTextOverlay.EnsureExists();
            FloatingCombatTextOverlay.Instance.SpawnLabel(worldPosition, text, kind);
        }

        public static bool UseClassicCombatPopups
        {
            get
            {
                return DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.ShowFloatingCombatText;
            }
        }

        public static Vector3 GetEntityAnchor(DaggerfallEntityBehaviour behaviour)
        {
            if (behaviour == null)
                return Vector3.zero;

            CharacterController cc = behaviour.GetComponent<CharacterController>();
            Vector3 pos = behaviour.transform.position;
            float height = cc != null ? cc.height : 1.8f;
            return pos + Vector3.up * (height * 0.55f);
        }
    }
}

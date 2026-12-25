// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Tap RT = light alternating swing; hold RT ≥0.35s = charged heavy overhead.
    /// Consumes RT so InjectSpecialActions does not auto-fire SwingWeapon every frame.
    /// </summary>
    public class ModernMeleeController : MonoBehaviour
    {
        public const float HeavyHoldSeconds = 0.35f;

        public static ModernMeleeController Instance { get; private set; }

        /// <summary>True while a heavy attack is queued for damage bonus.</summary>
        public static bool PendingHeavyAttack { get; private set; }

        /// <summary>Forced swing direction consumed by WeaponManager (None = unused).</summary>
        public static WeaponManager.MouseDirections ForcedSwingDirection { get; private set; }

        // Skip left-to-right (Right / DownRight) — Fold 8 playtest found that swing confusing.
        // Keep right-to-left slash, stab, and overhead (heavy) only.
        static readonly WeaponManager.MouseDirections[] LightCycle =
        {
            WeaponManager.MouseDirections.Left,
            WeaponManager.MouseDirections.Down,
            WeaponManager.MouseDirections.DownLeft,
            WeaponManager.MouseDirections.UpLeft,
        };

        int lightIndex;
        float holdStart = -1f;
        bool heavyFired;
        bool triggerWasDown;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public static bool TryConsumeForcedSwing(out WeaponManager.MouseDirections direction)
        {
            direction = ForcedSwingDirection;
            if (direction == WeaponManager.MouseDirections.None)
                return false;
            ForcedSwingDirection = WeaponManager.MouseDirections.None;
            return true;
        }

        public static void ClearHeavyFlag()
        {
            PendingHeavyAttack = false;
        }

        /// <summary>True when modern melee owns RT and InjectSpecialActions should skip SwingWeapon.</summary>
        public static bool SuppressTriggerSwingInjection
        {
            get
            {
                return DaggerfallUnity.Settings != null
                    && DaggerfallUnity.Settings.EnableModernMelee
                    && AndroidXboxGamepadAdapter.IsGamepadConnected;
            }
        }

        void Update()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableModernMelee)
            {
                ForcedSwingDirection = WeaponManager.MouseDirections.None;
                PendingHeavyAttack = false;
                holdStart = -1f;
                heavyFired = false;
                triggerWasDown = false;
                return;
            }

            if (GameManager.IsGamePaused || GameManager.Instance == null)
                return;

            if (RadialWheelController.IsOpen)
                return;

            bool rtDown = AndroidXboxGamepadAdapter.RightTriggerDown;
            bool rtHeld = AndroidXboxGamepadAdapter.RightTriggerHeld;
            bool rtUp = AndroidXboxGamepadAdapter.RightTriggerUp;

            if (rtDown)
            {
                holdStart = Time.unscaledTime;
                heavyFired = false;
                triggerWasDown = true;
            }

            if (rtHeld && triggerWasDown && !heavyFired && holdStart > 0f
                && (Time.unscaledTime - holdStart) >= HeavyHoldSeconds)
            {
                QueueSwing(WeaponManager.MouseDirections.Up, heavy: true);
                heavyFired = true;
            }

            if (rtUp && triggerWasDown)
            {
                if (!heavyFired)
                    QueueSwing(LightCycle[lightIndex++ % LightCycle.Length], heavy: false);
                holdStart = -1f;
                triggerWasDown = false;
            }
        }

        void QueueSwing(WeaponManager.MouseDirections dir, bool heavy)
        {
            ForcedSwingDirection = dir;
            PendingHeavyAttack = heavy;
        }

        /// <summary>True when a forced modern melee swing is waiting to be consumed.</summary>
        public static bool HasPendingSwing
        {
            get { return ForcedSwingDirection != WeaponManager.MouseDirections.None; }
        }
    }
}

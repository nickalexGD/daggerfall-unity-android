// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Hold RT to continuously cycle light swings; release does not queue an extra swing.
    /// Consumes RT so InjectSpecialActions does not auto-fire SwingWeapon every frame.
    /// Bows stay on the classic RT → SwingWeapon injection path.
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
                if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableModernMelee)
                    return false;
                if (!AndroidXboxGamepadAdapter.IsGamepadConnected)
                    return false;
                // Bows / ranged stay on classic RT → SwingWeapon path.
                if (IsBowEquipped())
                    return false;
                return true;
            }
        }

        static bool IsBowEquipped()
        {
            if (GameManager.Instance == null || GameManager.Instance.WeaponManager == null)
                return false;
            FPSWeapon screenWeapon = GameManager.Instance.WeaponManager.ScreenWeapon;
            return screenWeapon != null && screenWeapon.WeaponType == WeaponTypes.Bow;
        }

        static bool IsWeaponAttacking()
        {
            if (GameManager.Instance == null || GameManager.Instance.WeaponManager == null)
                return false;
            FPSWeapon screenWeapon = GameManager.Instance.WeaponManager.ScreenWeapon;
            return screenWeapon != null && screenWeapon.IsAttacking();
        }

        void Update()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableModernMelee)
            {
                ForcedSwingDirection = WeaponManager.MouseDirections.None;
                PendingHeavyAttack = false;
                triggerWasDown = false;
                return;
            }

            if (GameManager.IsGamePaused || GameManager.Instance == null)
                return;

            if (RadialWheelController.IsOpen)
                return;

            // Leave bow / ranged on the existing SwingWeapon injection path.
            if (IsBowEquipped())
            {
                ForcedSwingDirection = WeaponManager.MouseDirections.None;
                PendingHeavyAttack = false;
                triggerWasDown = false;
                return;
            }

            bool rtDown = AndroidXboxGamepadAdapter.RightTriggerDown;
            bool rtHeld = AndroidXboxGamepadAdapter.RightTriggerHeld;
            bool rtUp = AndroidXboxGamepadAdapter.RightTriggerUp;

            if (rtDown)
            {
                triggerWasDown = true;
                QueueSwing(LightCycle[lightIndex++ % LightCycle.Length], heavy: false);
            }

            // While held, keep cycling the light attack as soon as the previous swing finishes.
            if (rtHeld && triggerWasDown && !HasPendingSwing && !IsWeaponAttacking())
            {
                QueueSwing(LightCycle[lightIndex++ % LightCycle.Length], heavy: false);
            }

            // Do not queue an extra swing on RT release.
            if (rtUp && triggerWasDown)
            {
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

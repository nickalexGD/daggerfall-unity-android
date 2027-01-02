// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Out-of-combat natural health regeneration, up to half of max health and never beyond.
    /// Also keeps PlayerCombatState polled, since it runs every gameplay frame.
    /// </summary>
    public class PassiveHealthRegen50 : MonoBehaviour
    {
        /// <summary>Regen waits this long after any health loss, including falls and poison.</summary>
        const float DamageGraceSeconds = 4f;

        float accumulator;
        int lastHealth = -1;
        float lastLossTime = -1000f;
        static int lastGainFrame = -1000;

        /// <summary>
        /// True when health rose from passive regen this frame or the last one. HUDVitals uses it to
        /// fill the health bar directly instead of showing the rest / potion gain overlay.
        /// </summary>
        public static bool GainedRecently
        {
            get { return Time.frameCount - lastGainFrame <= 1; }
        }

        void Update()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null)
                return;

            bool inCombat = PlayerCombatState.IsInCombat;

            int health = player.CurrentHealth;
            if (lastHealth >= 0 && health < lastHealth)
                lastLossTime = Time.time;
            lastHealth = health;

            int cap = RestorationFlaskMath.GetOutOfCombatRegenCap(player.MaxHealth);
            if (inCombat || health <= 0 || health >= cap || player.IsResting
                || Time.time - lastLossTime < DamageGraceSeconds)
            {
                accumulator = 0f;
                return;
            }

            // 0.8%-1.6% of max health per second from Endurance: empty to half in ~30-60 seconds.
            float endurance = Mathf.Clamp01(player.Stats.LiveEndurance / 100f);
            accumulator += player.MaxHealth * Mathf.Lerp(0.008f, 0.016f, endurance) * Time.deltaTime;
            if (accumulator < 1f)
                return;

            int grant = Mathf.FloorToInt(accumulator);
            accumulator -= grant;
            player.CurrentHealth = RestorationFlaskMath.ApplyOutOfCombatRegen(health, player.MaxHealth, grant, false);
            lastHealth = player.CurrentHealth;
            lastGainFrame = Time.frameCount;
        }
    }
}

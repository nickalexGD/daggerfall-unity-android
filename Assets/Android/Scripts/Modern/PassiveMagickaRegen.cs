// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Skyrim/Oblivion-style passive magicka regeneration while awake and able.
    /// Rate scales with Intelligence &amp; Willpower; halved when enemies are nearby.
    /// </summary>
    public class PassiveMagickaRegen : MonoBehaviour
    {
        float accumulator;

        /// <summary>
        /// Magicka points granted by the most recent passive tick, consumed by HUDVitals
        /// so the normal blue bar fills without the rest-style dual gain overlay.
        /// </summary>
        public static int PendingPassiveGain { get; private set; }

        public static void ConsumePendingPassiveGain()
        {
            PendingPassiveGain = 0;
        }

        void Update()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.PassiveMagickaRegen)
                return;

            if (GameManager.IsGamePaused || GameManager.Instance == null)
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null || player.CurrentHealth <= 0)
                return;

            if (player.IsResting || player.IsParalyzed)
                return;

            if (player.Career != null && player.Career.NoRegenSpellPoints)
                return;

            int max = player.MaxMagicka;
            if (max <= 0 || player.CurrentMagicka >= max)
            {
                accumulator = 0f;
                return;
            }

            // ~1.5%–3.5% of max SP / sec out of combat from INT/WIL (classic 0–100 stats)
            float intN = Mathf.Clamp01(player.Stats.LiveIntelligence / 100f);
            float wilN = Mathf.Clamp01(player.Stats.LiveWillpower / 100f);
            float statBlend = 0.55f * intN + 0.45f * wilN;
            float baseFracPerSec = Mathf.Lerp(0.015f, 0.035f, statBlend);

            if (GameManager.Instance.AreEnemiesNearby())
                baseFracPerSec *= 0.5f;

            float mult = Mathf.Clamp(DaggerfallUnity.Settings.PassiveMagickaRegenSpeed, 0.5f, 2.0f);
            float perSec = max * baseFracPerSec * mult;

            accumulator += perSec * Time.deltaTime;
            if (accumulator >= 1f)
            {
                int grant = Mathf.FloorToInt(accumulator);
                accumulator -= grant;
                // Direct CurrentMagicka write (not IncreaseMagicka) + HUD flag so HUDVitals
                // fills the single regular magicka bar instead of the rest/potion gain overlay.
                int next = Mathf.Min(max, player.CurrentMagicka + grant);
                int actual = next - player.CurrentMagicka;
                if (actual > 0)
                {
                    player.CurrentMagicka = next;
                    PendingPassiveGain += actual;
                }
            }
        }
    }
}

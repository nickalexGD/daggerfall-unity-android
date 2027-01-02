// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>Flask state written into each DFU save folder.</summary>
    [Serializable]
    public class RestorationFlaskSaveData
    {
        public int Version = 1;
        public int CapacityUpgrades;
        public int PotencyUpgrades;
        public int Charges = RestorationFlaskMath.BaseMaxCharges;
    }

    /// <summary>
    /// Restoration Flask state for the current playthrough.
    /// Written by SaveLoadManager alongside the other files of each save rather than to a
    /// per-character file: charges and upgrade items have to rewind together when an older save
    /// is loaded, otherwise reloading duplicates upgrades. Nothing is written outside a real save,
    /// so Playtest Lab / Showcase sessions never touch another character's flask.
    /// </summary>
    public static class RestorationFlaskStore
    {
        static RestorationFlaskSaveData data = new RestorationFlaskSaveData();

        public static int CapacityUpgrades { get { return data.CapacityUpgrades; } }
        public static int PotencyUpgrades { get { return data.PotencyUpgrades; } }
        public static int TotalUpgrades { get { return data.CapacityUpgrades + data.PotencyUpgrades; } }
        public static int Charges { get { return data.Charges; } }
        public static int MaxCharges { get { return RestorationFlaskMath.GetMaxCharges(data.CapacityUpgrades); } }
        public static int PotencyPercent { get { return RestorationFlaskMath.GetHealPercent(data.PotencyUpgrades); } }

        /// <summary>New Game: three full charges, no upgrades.</summary>
        public static void Reset()
        {
            data = new RestorationFlaskSaveData();
        }

        public static string SerializeForSave()
        {
            return JsonUtility.ToJson(data, false);
        }

        /// <summary>Restore from a save. Saves made before the flask existed start with a fresh one.</summary>
        public static void RestoreFromSave(string json)
        {
            RestorationFlaskSaveData loaded = null;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    loaded = JsonUtility.FromJson<RestorationFlaskSaveData>(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("RestorationFlaskStore: could not read saved flask data - " + ex.Message);
                }
            }

            data = loaded ?? new RestorationFlaskSaveData();
            data.CapacityUpgrades = Mathf.Clamp(data.CapacityUpgrades, 0, RestorationFlaskMath.MaxChargeUpgrades);
            data.PotencyUpgrades = Mathf.Clamp(data.PotencyUpgrades, 0, RestorationFlaskMath.MaxPotencyUpgrades);
            data.Charges = Mathf.Clamp(data.Charges, 0, MaxCharges);
        }

        public static bool TryConsumeCharge(int currentHealth, int maxHealth)
        {
            return RestorationFlaskMath.TryConsumeCharge(ref data.Charges, currentHealth, maxHealth);
        }

        /// <returns>True when at least one charge was restored.</returns>
        public static bool Refill()
        {
            if (data.Charges >= MaxCharges)
                return false;
            data.Charges = MaxCharges;
            return true;
        }

        public static bool CanUpgrade(FlaskUpgradeKind kind)
        {
            return kind == FlaskUpgradeKind.Capacity
                ? data.CapacityUpgrades < RestorationFlaskMath.MaxChargeUpgrades
                : data.PotencyUpgrades < RestorationFlaskMath.MaxPotencyUpgrades;
        }

        /// <summary>Raise a track by one. A capacity upgrade arrives with its new charge filled.</summary>
        public static bool TryUpgrade(FlaskUpgradeKind kind)
        {
            if (!CanUpgrade(kind))
                return false;
            if (kind == FlaskUpgradeKind.Capacity)
            {
                data.CapacityUpgrades++;
                data.Charges++;
            }
            else
            {
                data.PotencyUpgrades++;
            }
            return true;
        }
    }
}

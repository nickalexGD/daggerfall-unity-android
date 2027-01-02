// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Boots Pass-1 modern combat / exploration controllers once per session.
    /// </summary>
    public static class ModernUXBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            Ensure<ModernMeleeController>("ModernMeleeController");
            Ensure<CombatJuiceController>("CombatJuiceController");
            Ensure<SoftLockOnController>("SoftLockOnController");
            Ensure<RadialWheelController>("RadialWheelController");
            Ensure<SmartAutoSaveController>("SmartAutoSaveController");
            Ensure<QuestPinStore>("QuestPinStore");
            Ensure<TownWaypointStore>("TownWaypointStore");
            // Pass 2
            Ensure<PassiveMagickaRegen>("PassiveMagickaRegen");
            Ensure<PassiveHealthRegen50>("PassiveHealthRegen50");
            Ensure<RestorationFlaskController>("RestorationFlaskController");
            Ensure<FoldableLayoutAdapter>("FoldableLayoutAdapter");
            // Phase 1 — console-grade menu nav
            Ensure<UniversalMenuGamepadNav>("UniversalMenuGamepadNav");
            Ensure<GamepadTalkNavigator>("GamepadTalkNavigator");
            // Phase 2 — world atmosphere, regional dressing, interior dressing
            Ensure<WorldAtmosphereController>("WorldAtmosphereController");
            Ensure<TownRegionalDressing>("TownRegionalDressing");
            Ensure<InteriorDressingController>("InteriorDressingController");
            // Phase 3 — unique loot, custom weapon visuals, branching quests / contracts
            Ensure<ModernQuestStateStore>("ModernQuestStateStore");
            Ensure<ModernQuestToast>("ModernQuestToast");
            Ensure<UniqueLootManager>("UniqueLootManager");
            Ensure<CustomWeaponVisualController>("CustomWeaponVisualController");
            Ensure<DynamicQuestDirector>("DynamicQuestDirector");
            Ensure<ModernContractEncounterController>("ModernContractEncounterController");
            Ensure<ContractObjectivePropSpawner>("ContractObjectivePropSpawner");
            Ensure<QuestSetPieceEncounterController>("QuestSetPieceEncounterController");
            Ensure<ModernQuestClueSpawner>("ModernQuestClueSpawner");
            Ensure<CityHappeningsDirector>("CityHappeningsDirector");
            Ensure<ModernDungeonTutorialController>("ModernDungeonTutorialController");
            // Phase 4 — dungeon immersion (lighting/fog/acoustics/waymarks/map/boss)
            Ensure<DungeonImmersionController>("DungeonImmersionController");
            Ensure<DungeonWayfindingController>("DungeonWayfindingController");
            Ensure<DungeonAutomapEnhancer>("DungeonAutomapEnhancer");
            Ensure<DungeonBossChamberController>("DungeonBossChamberController");

            // Warm the Phase 2 open-world zone catalog off the accept / camp hot path.
            try
            {
                OpenCampLayoutCatalog.Warm();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernUXBootstrap: OpenCampLayoutCatalog warm failed — " + ex.Message);
            }

            // Apply thermal / FPS profile from settings (defaults to Balanced 45fps).
            try
            {
                if (DaggerfallUnity.Settings != null)
                    VisualPresetApplier.ApplyThermalProfile(DaggerfallUnity.Settings.AndroidThermalMode);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernUXBootstrap: thermal profile apply failed — " + ex.Message);
            }

            MigrateSmallerDungeonsDefault();
            MigrateTownRegionalDressingDefault();
            MigrateDungeonImmersionDefault();
        }

        /// <summary>
        /// One-time upgrade: existing installs that already have a saved settings.ini
        /// get SmallerDungeons enabled once. Users can still toggle it off afterward.
        /// </summary>
        static void MigrateSmallerDungeonsDefault()
        {
            const string key = "dfu_android_migrated_smaller_dungeons_v1";
            if (PlayerPrefs.GetInt(key, 0) != 0)
                return;

            try
            {
                if (DaggerfallUnity.Settings == null)
                    return;

                DaggerfallUnity.Settings.SmallerDungeons = true;
                DaggerfallUnity.Settings.SaveSettings();
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernUXBootstrap: SmallerDungeons migration failed — " + ex.Message);
            }
        }

        /// <summary>
        /// One-time upgrade: installs whose settings.ini predate Town Regional Dressing (or
        /// had it False because GetBool falls back to false when the key is missing) get it
        /// enabled once. Users can still toggle it off afterward in Advanced Settings.
        /// </summary>
        static void MigrateTownRegionalDressingDefault()
        {
            const string key = "dfu_android_migrated_town_regional_dressing_v1";
            if (PlayerPrefs.GetInt(key, 0) != 0)
                return;

            try
            {
                if (DaggerfallUnity.Settings == null)
                    return;

                DaggerfallUnity.Settings.EnableTownRegionalDressing = true;
                DaggerfallUnity.Settings.SaveSettings();
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernUXBootstrap: TownRegionalDressing migration failed — " + ex.Message);
            }
        }

        /// <summary>
        /// One-time upgrade: installs predating Dungeon Immersion get it enabled once.
        /// </summary>
        static void MigrateDungeonImmersionDefault()
        {
            const string key = "dfu_android_migrated_dungeon_immersion_v1";
            if (PlayerPrefs.GetInt(key, 0) != 0)
                return;

            try
            {
                if (DaggerfallUnity.Settings == null)
                    return;

                DaggerfallUnity.Settings.EnableDungeonImmersion = true;
                DaggerfallUnity.Settings.SaveSettings();
                PlayerPrefs.SetInt(key, 1);
                PlayerPrefs.Save();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("ModernUXBootstrap: DungeonImmersion migration failed — " + ex.Message);
            }
        }

        static void Ensure<T>(string name) where T : Component
        {
            if (Object.FindObjectOfType<T>() != null)
                return;
            var go = new GameObject(name);
            Object.DontDestroyOnLoad(go);
            go.AddComponent<T>();
        }
    }
}

// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Deterministic per-town City Happenings: ~32% of towns have an active bulletin,
    /// the rest stay quiet. Hooks enter-location toasts and investigate / rumor APIs.
    /// </summary>
    public class CityHappeningsDirector : MonoBehaviour
    {
        public static CityHappeningsDirector Instance { get; private set; }

        /// <summary>Active happening threshold — MapId hash % 100 below this is live.</summary>
        const int ActivePercent = 32;

        int sessionToastMapId = int.MinValue;
        int cachedMapId = int.MinValue;
        bool cachedQuiet = true;
        CityHappening cachedHappening;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnEnable()
        {
            PlayerGPS.OnEnterLocationRect += PlayerGPS_OnEnterLocationRect;
        }

        void OnDisable()
        {
            PlayerGPS.OnEnterLocationRect -= PlayerGPS_OnEnterLocationRect;
        }

        void PlayerGPS_OnEnterLocationRect(DFLocation location)
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return;
            if (!GameManager.Instance.PlayerGPS.IsPlayerInTown())
                return;
            if (ModernQuestStateStore.Instance == null)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return;

            CityHappening happening;
            bool isQuiet;
            if (!TryGetCurrentHappening(out happening, out isQuiet) || isQuiet)
                return;

            int mapId = CurrentMapId();
            if (mapId == int.MinValue)
                return;

            // Once per town visit this session, and once ever via TriggeredHooks.
            string toastKey = ToastHookKey(mapId);
            if (sessionToastMapId == mapId)
                return;
            if (ModernQuestStateStore.Instance.HasTriggeredHook(toastKey))
            {
                sessionToastMapId = mapId;
                return;
            }

            string town = !string.IsNullOrEmpty(location.Name) ? location.Name : "this town";
            string msg = "Whispers stir in " + town + " — open Chronicle → Town to see what's happening.";
            ModernQuestToast.Show(msg);
            ModernQuestStateStore.Instance.MarkHook(toastKey);
            ModernQuestStateStore.Instance.Save();
            sessionToastMapId = mapId;
        }

        /// <summary>
        /// Resolves the current town's happening. Returns false if not in a town / no GPS.
        /// When true, <paramref name="isQuiet"/> is set; <paramref name="h"/> is filled only when active.
        /// </summary>
        public bool TryGetCurrentHappening(out CityHappening h, out bool isQuiet)
        {
            h = default(CityHappening);
            isQuiet = true;

            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return false;
            if (!GameManager.Instance.PlayerGPS.IsPlayerInTown())
                return false;
            if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return false;

            int mapId = CurrentMapId();
            if (mapId == int.MinValue)
                return false;

            ResolveForMapId(mapId, out h, out isQuiet);
            return true;
        }

        /// <summary>
        /// Investigate the current town happening once.
        /// Linked arcs call <see cref="DynamicQuestDirector.BeginArc"/>; atmospheric entries grant tiny flavor rewards.
        /// </summary>
        public bool InvestigateCurrent()
        {
            CityHappening h;
            bool isQuiet;
            if (!TryGetCurrentHappening(out h, out isQuiet) || isQuiet)
                return false;
            if (string.IsNullOrEmpty(h.Id))
                return false;

            int mapId = CurrentMapId();
            if (mapId == int.MinValue || ModernQuestStateStore.Instance == null)
                return false;

            string investKey = InvestigateHookKey(mapId, h.Id);
            if (ModernQuestStateStore.Instance.HasTriggeredHook(investKey))
            {
                ModernQuestToast.Show("You've already looked into this. The town has moved on.");
                return false;
            }

            if (!string.IsNullOrEmpty(h.LinkedArcId))
            {
                ModernQuestStateStore.Instance.MarkHook(investKey);
                ModernQuestStateStore.Instance.Save();

                if (DynamicQuestDirector.Instance != null)
                {
                    bool began = DynamicQuestDirector.Instance.BeginArc(h.LinkedArcId);
                    if (!began)
                        ModernQuestToast.Show("This thread is already woven into your Chronicle — or waiting its turn.");
                    return began;
                }

                ModernQuestToast.Show(string.IsNullOrEmpty(h.ToastHint) ? h.Title : h.ToastHint);
                return true;
            }

            // Atmospheric — once-only tiny gold / rep
            ModernQuestStateStore.Instance.MarkHook(investKey);
            ApplyFlavorRewards(h);
            ModernQuestStateStore.Instance.Save();

            if (!string.IsNullOrEmpty(h.FlavorOutcome))
                ModernQuestToast.Show(h.FlavorOutcome);
            else if (!string.IsNullOrEmpty(h.ToastHint))
                ModernQuestToast.Show(h.ToastHint);
            else
                ModernQuestToast.Show("You ask around. The town rewards a quiet look.");

            return true;
        }

        /// <summary>
        /// NPC talk rumor for the current town happening, or null if quiet / already shown this visit.
        /// </summary>
        public string GetRumorLine()
        {
            CityHappening h;
            bool isQuiet;
            if (!TryGetCurrentHappening(out h, out isQuiet) || isQuiet)
                return null;
            if (string.IsNullOrEmpty(h.RumorLine))
                return null;

            int mapId = CurrentMapId();
            if (mapId == int.MinValue || ModernQuestStateStore.Instance == null)
                return h.RumorLine;

            if (ModernQuestStateStore.Instance.HasTriggeredHook(RumorHookKey(mapId)))
                return null;

            return h.RumorLine;
        }

        /// <summary>
        /// Marks that talk already surfaced the town rumor for this visit (persisted via TriggeredHooks).
        /// </summary>
        public void MarkTalkRumorShownForVisit()
        {
            int mapId = CurrentMapId();
            if (mapId == int.MinValue || ModernQuestStateStore.Instance == null)
                return;
            string key = RumorHookKey(mapId);
            if (ModernQuestStateStore.Instance.HasTriggeredHook(key))
                return;
            ModernQuestStateStore.Instance.MarkHook(key);
            ModernQuestStateStore.Instance.Save();
        }

        void ResolveForMapId(int mapId, out CityHappening h, out bool isQuiet)
        {
            if (mapId == cachedMapId)
            {
                h = cachedHappening;
                isQuiet = cachedQuiet;
                return;
            }

            uint hash = MixMapId((uint)mapId);
            uint roll = hash % 100u;
            if (roll >= (uint)ActivePercent)
            {
                h = default(CityHappening);
                isQuiet = true;
            }
            else
            {
                int count = CityHappeningsCatalog.Count;
                int index = (int)((hash / 100u) % (uint)count);
                h = CityHappeningsCatalog.GetByIndex(index);
                isQuiet = false;
            }

            cachedMapId = mapId;
            cachedHappening = h;
            cachedQuiet = isQuiet;
        }

        static uint MixMapId(uint x)
        {
            // SplitMix-style avalanche — stable across sessions, well-distributed.
            x += 0x9e3779b9u;
            x = (x ^ (x >> 16)) * 0x85ebca6bu;
            x = (x ^ (x >> 13)) * 0xc2b2ae35u;
            x = x ^ (x >> 16);
            return x;
        }

        static int CurrentMapId()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return int.MinValue;
            if (!GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return int.MinValue;
            return GameManager.Instance.PlayerGPS.CurrentLocation.MapTableData.MapId;
        }

        static string ToastHookKey(int mapId)
        {
            return "city_happen_toast_" + mapId;
        }

        static string InvestigateHookKey(int mapId, string happeningId)
        {
            return "city_happen_invest_" + mapId + "_" + happeningId;
        }

        static string RumorHookKey(int mapId)
        {
            return "city_happen_rumor_" + mapId;
        }

        static void ApplyFlavorRewards(CityHappening h)
        {
            int gold = h.FlavorGold;
            if (gold < 0)
                gold = 0;
            if (gold > 25)
                gold = 25;
            // Catalog values sit in 5–25; clamp for safety if a quiet default slips through.
            if (gold > 0 && gold < 5)
                gold = 5;

            int rep = h.FlavorRep;

            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (pe == null)
                return;

            if (DynamicQuestDirector.Instance != null)
            {
                if (gold > 0)
                    pe.GoldPieces += gold;
                if (rep != 0)
                {
                    try
                    {
                        pe.FactionData.ChangeReputation(
                            (int)FactionFile.FactionIDs.Generic_Knightly_Order, rep, false);
                    }
                    catch { /* faction table may omit id in some installs */ }
                }
            }
            else if (gold > 0)
            {
                pe.GoldPieces += gold;
            }
        }
    }
}

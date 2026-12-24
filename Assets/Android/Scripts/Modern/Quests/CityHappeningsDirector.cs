// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Deterministic ~32% town happenings. Once-per-visit toasts; Chronicle Town + NPC rumor hooks.
    /// </summary>
    public class CityHappeningsDirector : MonoBehaviour
    {
        public static CityHappeningsDirector Instance { get; private set; }

        const int ActiveThreshold = 32; // ~32% of MapIds
        int visitMapId = int.MinValue;
        bool toastShownThisVisit;
        bool talkRumorShownThisVisit;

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
            if (!location.Loaded)
                return;
            int mapId = location.MapTableData.MapId;
            if (mapId != visitMapId)
            {
                visitMapId = mapId;
                toastShownThisVisit = false;
                talkRumorShownThisVisit = false;
            }

            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return;
            if (!GameManager.Instance.PlayerGPS.IsPlayerInTown())
                return;

            CityHappening happening;
            bool quiet;
            if (!TryGetHappeningForMapId(mapId, out happening, out quiet) || quiet)
                return;
            if (toastShownThisVisit)
                return;
            toastShownThisVisit = true;

            string town = location.Name;
            string hint = !string.IsNullOrEmpty(happening.ToastHint)
                ? happening.ToastHint
                : string.Format("Whispers stir in {0} — open Chronicle → Town to see what's happening.", town);
            ModernQuestToast.Show(hint);
        }

        public bool TryGetCurrentHappening(out CityHappening happening, out bool isQuiet)
        {
            happening = default(CityHappening);
            isQuiet = true;
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null)
                return false;
            if (!GameManager.Instance.PlayerGPS.IsPlayerInTown() || !GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return false;

            int mapId = GameManager.Instance.PlayerGPS.CurrentLocation.MapTableData.MapId;
            return TryGetHappeningForMapId(mapId, out happening, out isQuiet);
        }

        public static bool TryGetHappeningForMapId(int mapId, out CityHappening happening, out bool isQuiet)
        {
            happening = default(CityHappening);
            uint hash = unchecked((uint)mapId * 2654435761u);
            int roll = (int)(hash % 100u);
            if (roll >= ActiveThreshold)
            {
                isQuiet = true;
                return true;
            }

            isQuiet = false;
            int index = (int)((hash / 100u) % (uint)CityHappeningsCatalog.All.Length);
            happening = CityHappeningsCatalog.GetByIndex(index);
            return true;
        }

        public string GetRumorLine()
        {
            CityHappening h;
            bool quiet;
            if (!TryGetCurrentHappening(out h, out quiet) || quiet)
                return "A quiet town — nothing unusual is stirring here.";
            return string.IsNullOrEmpty(h.RumorLine) ? h.Bulletin : h.RumorLine;
        }

        /// <summary>
        /// Marks that a town happening rumor was already shown this visit
        /// (e.g. via Local Leads "Ask more"), so NotifyNpcTalkOpened won't re-toast.
        /// </summary>
        public void MarkTalkRumorShownForVisit()
        {
            talkRumorShownThisVisit = true;
        }

        public void NotifyNpcTalkOpened()
        {
            if (talkRumorShownThisVisit)
                return;
            CityHappening h;
            bool quiet;
            if (!TryGetCurrentHappening(out h, out quiet))
                return;
            talkRumorShownThisVisit = true;
            if (quiet)
            {
                if (Random.value < 0.15f)
                    ModernQuestToast.Show("Locals shrug — a quiet town today.");
                return;
            }

            ModernQuestToast.Show("Rumor: " + Truncate(GetRumorLine(), 88));
        }

        public bool InvestigateCurrent()
        {
            CityHappening h;
            bool quiet;
            if (!TryGetCurrentHappening(out h, out quiet) || quiet)
            {
                ModernQuestToast.Show("A quiet town — nothing unusual is stirring here.");
                return false;
            }

            string hookKey = "happening_invest_" + h.Id + "_" + CurrentMapId();
            if (ModernQuestStateStore.Instance != null && ModernQuestStateStore.Instance.HasTriggeredHook(hookKey))
            {
                ModernQuestToast.Show("You've already poked this local matter.");
                return false;
            }

            if (!string.IsNullOrEmpty(h.LinkedArcId))
            {
                if (ModernQuestStateStore.Instance != null)
                    ModernQuestStateStore.Instance.MarkHook(hookKey);
                if (DynamicQuestDirector.Instance != null)
                {
                    if (DynamicQuestDirector.Instance.IsArcStartedOrDone(h.LinkedArcId))
                    {
                        ModernQuestToast.Show("That trail is already in your Chronicle.");
                        return true;
                    }
                    if (DynamicQuestDirector.Instance.BeginArc(h.LinkedArcId))
                        return true;
                    // Cooldown blocked — force start bypassing cooldown for happening investigate
                    ForceBeginArc(h.LinkedArcId);
                    return true;
                }
            }

            // Atmospheric flavor outcome
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.MarkHook(hookKey);

            if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null && h.FlavorGold > 0)
                GameManager.Instance.PlayerEntity.GoldPieces += h.FlavorGold;
            if (h.FlavorRep != 0)
                DynamicQuestDirector.ApplyRep(h.FlavorRep);

            string outcome = !string.IsNullOrEmpty(h.FlavorOutcome)
                ? h.FlavorOutcome
                : "You dig a little — the town notices.";
            ModernQuestToast.Show(outcome);
            if (ModernQuestStateStore.Instance != null)
            {
                ModernQuestStateStore.Instance.MarkHook("happening_done_" + h.Id);
                ModernQuestStateStore.Instance.Save();
            }
            return true;
        }

        void ForceBeginArc(string arcId)
        {
            if (DynamicQuestDirector.Instance == null || ModernQuestStateStore.Instance == null)
                return;
            if (DynamicQuestDirector.Instance.IsArcStartedOrDone(arcId))
                return;
            ModernQuestArc def;
            if (!ModernQuestCatalog.TryGetArc(arcId, out def))
                return;
            var state = ModernQuestStateStore.Instance.GetOrCreateArc(arcId);
            state.StageId = def.IntroStageId;
            state.StageFoesBaseline = ModernQuestStateStore.Instance.Data.EnemiesSlain;
            state.StageDungeonMet = false;
            state.StageBuildingMet = false;
            state.StageTalkMet = false;
            state.StageRestMet = false;
            state.StageNightMet = false;
            state.ObjectiveToastShown = false;
            ModernQuestStateStore.Instance.MarkHook(arcId);
            ModernQuestStateStore.Instance.Save();
            ModernQuestToast.Show(def.HookToast);
            if (QuestPinStore.Instance != null)
                QuestPinStore.Instance.RefreshModernPin();
        }

        int CurrentMapId()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerGPS == null
                || !GameManager.Instance.PlayerGPS.HasCurrentLocation)
                return 0;
            return GameManager.Instance.PlayerGPS.CurrentLocation.MapTableData.MapId;
        }

        static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max)
                return s;
            return s.Substring(0, max - 1) + "…";
        }
    }
}

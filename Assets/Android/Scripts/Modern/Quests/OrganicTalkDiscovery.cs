// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>NPC context used to match organic Talk leads to plausible sources.</summary>
    public enum OrganicTalkBucket
    {
        Tavern = 0,
        GuildOrScholar = 1,
        Temple = 2,
        CourtOrWealth = 3,
        StreetLocal = 4,
    }

    /// <summary>
    /// Conversation-first organic quest discovery inside vanilla Talk.
    /// Weaves natural rumor lines into answers, injects follow-up topics, and only
    /// starts arcs when the player explicitly accepts — never on Talk-open alone.
    /// </summary>
    public static class OrganicTalkDiscovery
    {
        public const string LeadKeyPrefix = "modern_lead:";
        public const string AcceptKeyPrefix = "modern_accept:";
        public const string DeclineKeyPrefix = "modern_decline:";

        const float TownVisitCooldownSeconds = 180f;
        const float DomainWeaveChance = 0.35f;
        const float StreetWeaveChance = 0.20f;
        const float StreetUnsuspectingChance = 0.15f;

        static string conversationKey = string.Empty;
        static string pendingFollowUpArcId = string.Empty;
        static bool choiceTopicsActive;
        static bool leadWovenThisConversation;
        static float lastWeaveRealtime = -999f;
        static int lastWeaveMapId = int.MinValue;

        public static bool HasPendingFollowUp
        {
            get { return !string.IsNullOrEmpty(pendingFollowUpArcId); }
        }

        public static void OnTalkClosed()
        {
            conversationKey = string.Empty;
            pendingFollowUpArcId = string.Empty;
            choiceTopicsActive = false;
            leadWovenThisConversation = false;
        }

        public static void EnsureConversationBound()
        {
            string key = BuildConversationKey();
            if (key != conversationKey)
            {
                conversationKey = key;
                pendingFollowUpArcId = string.Empty;
                choiceTopicsActive = false;
                leadWovenThisConversation = false;
            }
        }

        static string BuildConversationKey()
        {
            if (TalkManager.Instance == null)
                return "none";
            if (TalkManager.Instance.CurrentNPCType == TalkManager.NPCType.Static
                && TalkManager.Instance.StaticNPC != null)
                return "s:" + TalkManager.Instance.StaticNPC.GetInstanceID();
            if (TalkManager.Instance.CurrentNPCType == TalkManager.NPCType.Mobile
                && TalkManager.Instance.MobileNPC != null)
                return "m:" + TalkManager.Instance.MobileNPC.GetInstanceID();
            return "talk:" + Time.frameCount;
        }

        public static OrganicTalkBucket ResolveContextBucket()
        {
            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee != null && pee.IsPlayerInsideBuilding)
            {
                if (pee.IsPlayerInsideTavern)
                    return OrganicTalkBucket.Tavern;

                DFLocation.BuildingTypes bt = pee.BuildingType;
                switch (bt)
                {
                    case DFLocation.BuildingTypes.Temple:
                        return OrganicTalkBucket.Temple;
                    case DFLocation.BuildingTypes.GuildHall:
                    case DFLocation.BuildingTypes.Library:
                    case DFLocation.BuildingTypes.Bookseller:
                        return OrganicTalkBucket.GuildOrScholar;
                    case DFLocation.BuildingTypes.Palace:
                    case DFLocation.BuildingTypes.Bank:
                        return OrganicTalkBucket.CourtOrWealth;
                }
            }

            // Faction hints for static NPCs when building type is ambiguous.
            if (TalkManager.Instance != null
                && TalkManager.Instance.CurrentNPCType == TalkManager.NPCType.Static
                && TalkManager.Instance.StaticNPC != null)
            {
                int factionId = TalkManager.Instance.StaticNPC.Data.factionID;
                FactionFile.FactionData factionData;
                if (GameManager.Instance != null
                    && GameManager.Instance.PlayerEntity != null
                    && GameManager.Instance.PlayerEntity.FactionData.GetFactionData(factionId, out factionData))
                {
                    switch ((FactionFile.GuildGroups)factionData.ggroup)
                    {
                        case FactionFile.GuildGroups.HolyOrder:
                            return OrganicTalkBucket.Temple;
                        case FactionFile.GuildGroups.FightersGuild:
                        case FactionFile.GuildGroups.MagesGuild:
                        case FactionFile.GuildGroups.DarkBrotherHood:
                        case FactionFile.GuildGroups.KnightlyOrder:
                            return OrganicTalkBucket.GuildOrScholar;
                    }

                    switch ((FactionFile.FactionTypes)factionData.type)
                    {
                        case FactionFile.FactionTypes.Temple:
                            return OrganicTalkBucket.Temple;
                        case FactionFile.FactionTypes.Courts:
                        case FactionFile.FactionTypes.Individual:
                            return OrganicTalkBucket.CourtOrWealth;
                        case FactionFile.FactionTypes.Group:
                            return OrganicTalkBucket.GuildOrScholar;
                    }
                }
            }

            return OrganicTalkBucket.StreetLocal;
        }

        /// <summary>
        /// Intercept custom modern_lead / modern_accept / modern_decline topics before GetAnswerText.
        /// </summary>
        public static bool TryHandleCustomTopic(TalkManager.ListItem listItem, out string answer)
        {
            answer = null;
            if (listItem == null || string.IsNullOrEmpty(listItem.key))
                return false;

            EnsureConversationBound();

            if (listItem.key.StartsWith(LeadKeyPrefix))
            {
                string arcId = listItem.key.Substring(LeadKeyPrefix.Length);
                ModernQuestArc arc;
                if (!TryResolveTalkScript(arcId, out arc))
                    return false;

                answer = GetFollowUpReply(arc);
                ReplaceLeadWithChoices(arcId, arc);
                choiceTopicsActive = true;
                return true;
            }

            if (listItem.key.StartsWith(AcceptKeyPrefix))
            {
                string arcId = listItem.key.Substring(AcceptKeyPrefix.Length);
                ModernQuestArc arc;
                TryResolveTalkScript(arcId, out arc);
                answer = GetAcceptReply(arc);
                if (DynamicQuestDirector.Instance != null)
                    DynamicQuestDirector.Instance.BeginArc(arcId, respectHookCooldown: false);
                ClearCustomTopics();
                pendingFollowUpArcId = string.Empty;
                choiceTopicsActive = false;
                return true;
            }

            if (listItem.key.StartsWith(DeclineKeyPrefix))
            {
                string arcId = listItem.key.Substring(DeclineKeyPrefix.Length);
                ModernQuestArc arc;
                TryResolveTalkScript(arcId, out arc);
                answer = GetDeclineReply(arc);
                if (ModernQuestStateStore.Instance != null)
                {
                    ModernQuestStateStore.Instance.MarkHook("declined_" + arcId);
                    ModernQuestStateStore.Instance.Save();
                }
                ClearCustomTopics();
                pendingFollowUpArcId = string.Empty;
                choiceTopicsActive = false;
                return true;
            }

            return false;
        }

        /// <summary>
        /// After a normal answer, maybe append a rumor paragraph and inject a follow-up topic.
        /// </summary>
        public static string MaybeWeaveRumor(TalkManager.ListItem listItem, string answer)
        {
            EnsureConversationBound();
            if (leadWovenThisConversation || choiceTopicsActive || HasPendingFollowUp)
                return answer;
            if (!IsEligibleQuestion(listItem))
                return answer;
            if (!CanWeaveNow())
                return answer;

            OrganicTalkBucket bucket = ResolveContextBucket();
            string arcId;
            if (!TryPickArcForBucket(bucket, out arcId))
                return answer;

            ModernQuestArc arc;
            if (!TryResolveTalkScript(arcId, out arc))
                return answer;

            string rumor = GetRumorLine(arc);
            if (string.IsNullOrEmpty(rumor))
                return answer;

            pendingFollowUpArcId = arcId;
            leadWovenThisConversation = true;
            lastWeaveRealtime = Time.unscaledTime;
            lastWeaveMapId = CurrentMapId();
            InjectFollowUpTopic(arcId, GetTopicCaption(arc));

            if (string.IsNullOrEmpty(answer))
                return rumor;
            return answer.TrimEnd() + "\n\n" + rumor;
        }

        /// <summary>Re-inject pending follow-up / choice topics after AssembleTopicLists rebuilds.</summary>
        public static void EnsureFollowUpTopicsInjected()
        {
            if (TalkManager.Instance == null || TalkManager.Instance.ListTopicTellMeAbout == null)
                return;

            if (choiceTopicsActive && !string.IsNullOrEmpty(pendingFollowUpArcId))
            {
                ModernQuestArc arc;
                if (TryResolveTalkScript(pendingFollowUpArcId, out arc))
                    ReplaceLeadWithChoices(pendingFollowUpArcId, arc);
                return;
            }

            if (string.IsNullOrEmpty(pendingFollowUpArcId))
                return;

            ModernQuestArc script;
            if (!TryResolveTalkScript(pendingFollowUpArcId, out script))
                return;

            string key = LeadKeyPrefix + pendingFollowUpArcId;
            List<TalkManager.ListItem> list = TalkManager.Instance.ListTopicTellMeAbout;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].key == key)
                    return;
            }

            InjectFollowUpTopic(pendingFollowUpArcId, GetTopicCaption(script));
        }

        static bool IsEligibleQuestion(TalkManager.ListItem listItem)
        {
            if (listItem == null)
                return false;
            switch (listItem.questionType)
            {
                case TalkManager.QuestionType.News:
                case TalkManager.QuestionType.Work:
                case TalkManager.QuestionType.OrganizationInfo:
                case TalkManager.QuestionType.Person:
                    return true;
                default:
                    return false;
            }
        }

        static bool CanWeaveNow()
        {
            if (DynamicQuestDirector.Instance == null || ModernQuestStateStore.Instance == null)
                return false;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.EnableModernChronicleQuests)
                return false;

            int mapId = CurrentMapId();
            if (mapId == lastWeaveMapId && (Time.unscaledTime - lastWeaveRealtime) < TownVisitCooldownSeconds)
                return false;
            if ((Time.unscaledTime - lastWeaveRealtime) < TownVisitCooldownSeconds && lastWeaveMapId != int.MinValue)
            {
                // Still respect a short global cooldown across towns.
                if ((Time.unscaledTime - lastWeaveRealtime) < 90f)
                    return false;
            }
            return true;
        }

        static bool TryPickArcForBucket(OrganicTalkBucket bucket, out string arcId)
        {
            arcId = null;
            float roll = Random.value;
            float chance = bucket == OrganicTalkBucket.StreetLocal ? StreetWeaveChance : DomainWeaveChance;
            if (roll > chance)
                return false;

            bool streetUnsuspecting = bucket == OrganicTalkBucket.StreetLocal && Random.value < StreetUnsuspectingChance;

            List<string> candidates = new List<string>(16);
            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                if (string.IsNullOrEmpty(arc.Id))
                    continue;
                if (DynamicQuestDirector.Instance.IsArcStartedOrDone(arc.Id))
                    continue;
                if (ModernQuestStateStore.Instance.HasTriggeredHook("declined_" + arc.Id))
                    continue;
                if (ModernQuestStateStore.Instance.HasTriggeredHook("offered_" + arc.Id)
                    && ModernQuestStateStore.Instance.HasTriggeredHook("lead_" + arc.Id))
                    continue;

                if (!ArcMatchesBucket(arc, bucket, streetUnsuspecting))
                    continue;

                candidates.Add(arc.Id);
            }

            if (candidates.Count == 0)
                return false;

            // Prefer arcs with authored Talk scripts when available.
            List<string> authored = new List<string>(candidates.Count);
            for (int i = 0; i < candidates.Count; i++)
            {
                ModernQuestArc a;
                if (ModernQuestCatalog.TryGetArc(candidates[i], out a) && !string.IsNullOrEmpty(a.TalkRumorLine))
                    authored.Add(candidates[i]);
            }
            List<string> pool = authored.Count > 0 ? authored : candidates;
            arcId = pool[Random.Range(0, pool.Count)];
            return true;
        }

        static bool ArcMatchesBucket(ModernQuestArc arc, OrganicTalkBucket bucket, bool streetUnsuspecting)
        {
            if (arc.TalkBuckets != null && arc.TalkBuckets.Length > 0)
            {
                bool listed = false;
                for (int i = 0; i < arc.TalkBuckets.Length; i++)
                {
                    if (arc.TalkBuckets[i] == bucket)
                    {
                        listed = true;
                        break;
                    }
                }
                if (!listed)
                    return false;
                if (bucket == OrganicTalkBucket.StreetLocal && !streetUnsuspecting)
                {
                    // Street locals mostly share small/local leads; pilot StreetLocal is rare.
                    return arc.Tier == ModernQuestTier.Small || arc.TalkBuckets.Length > 2;
                }
                return true;
            }

            // Fallback mapping for Expanded / HighFantasy / Wave2 by Hook + Tier.
            if (arc.Tier == ModernQuestTier.Small)
            {
                return bucket == OrganicTalkBucket.StreetLocal
                    || bucket == OrganicTalkBucket.Tavern
                    || (bucket == OrganicTalkBucket.GuildOrScholar && arc.Hook == ModernQuestHookKind.BuildingVisit);
            }

            switch (arc.Hook)
            {
                case ModernQuestHookKind.TavernRumor:
                case ModernQuestHookKind.CityHappening:
                    return bucket == OrganicTalkBucket.Tavern
                        || bucket == OrganicTalkBucket.StreetLocal
                        || (streetUnsuspecting && bucket == OrganicTalkBucket.StreetLocal);
                case ModernQuestHookKind.RareDiscovery:
                case ModernQuestHookKind.ItemDiscovery:
                case ModernQuestHookKind.RelicDrop:
                    return bucket == OrganicTalkBucket.GuildOrScholar
                        || bucket == OrganicTalkBucket.Temple
                        || (streetUnsuspecting && bucket == OrganicTalkBucket.StreetLocal);
                case ModernQuestHookKind.ReputationMilestone:
                    return bucket == OrganicTalkBucket.CourtOrWealth
                        || bucket == OrganicTalkBucket.Tavern
                        || (streetUnsuspecting && bucket == OrganicTalkBucket.StreetLocal);
                case ModernQuestHookKind.CombatMilestone:
                    return bucket == OrganicTalkBucket.GuildOrScholar
                        || bucket == OrganicTalkBucket.Tavern
                        || bucket == OrganicTalkBucket.CourtOrWealth;
                case ModernQuestHookKind.BuildingVisit:
                    return bucket == OrganicTalkBucket.GuildOrScholar
                        || bucket == OrganicTalkBucket.Temple
                        || bucket == OrganicTalkBucket.CourtOrWealth
                        || bucket == OrganicTalkBucket.Tavern;
                case ModernQuestHookKind.NightWalk:
                case ModernQuestHookKind.RestDiscovery:
                    return bucket == OrganicTalkBucket.Tavern
                        || bucket == OrganicTalkBucket.StreetLocal;
                default:
                    return bucket == OrganicTalkBucket.Tavern || bucket == OrganicTalkBucket.StreetLocal;
            }
        }

        static bool TryResolveTalkScript(string arcId, out ModernQuestArc arc)
        {
            return ModernQuestCatalog.TryGetArc(arcId, out arc);
        }

        static string GetRumorLine(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkRumorLine))
                return arc.TalkRumorLine;
            string hook = CleanFallback(arc.HookToast);
            if (!string.IsNullOrEmpty(hook))
                return hook;
            string title = CleanFallback(arc.Title);
            if (!string.IsNullOrEmpty(title))
                return "Folks around here have been talking about " + title + ".";
            return string.Empty;
        }

        static string GetTopicCaption(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkTopicCaption))
                return arc.TalkTopicCaption;
            string title = CleanFallback(arc.Title);
            if (!string.IsNullOrEmpty(title))
                return title;
            return "A local rumor";
        }

        static string GetFollowUpReply(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkFollowUpReply))
                return arc.TalkFollowUpReply;
            string hook = CleanFallback(arc.HookToast);
            if (!string.IsNullOrEmpty(hook))
                return hook;
            return "There's more to it than tavern talk. Someone ought to look into it.";
        }

        static string GetAcceptOption(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkAcceptOption))
                return arc.TalkAcceptOption;
            return "I'll look into it.";
        }

        static string GetAcceptReply(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkAcceptReply))
                return arc.TalkAcceptReply;
            return "Good luck, then.";
        }

        static string GetDeclineOption(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkDeclineOption))
                return arc.TalkDeclineOption;
            return "Not my concern.";
        }

        static string GetDeclineReply(ModernQuestArc arc)
        {
            if (!string.IsNullOrEmpty(arc.TalkDeclineReply))
                return arc.TalkDeclineReply;
            return "Fair enough.";
        }

        static string CleanFallback(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            string s = text.Trim();
            if (s.StartsWith("[Epic]", System.StringComparison.OrdinalIgnoreCase))
                s = s.Substring(6).TrimStart();
            else if (s.StartsWith("[Side]", System.StringComparison.OrdinalIgnoreCase))
                s = s.Substring(6).TrimStart();
            else if (s.StartsWith("[Short]", System.StringComparison.OrdinalIgnoreCase))
                s = s.Substring(7).TrimStart();
            if (s.StartsWith("Start Quest:", System.StringComparison.OrdinalIgnoreCase))
                s = s.Substring("Start Quest:".Length).TrimStart();
            return s;
        }

        static void InjectFollowUpTopic(string arcId, string caption)
        {
            if (TalkManager.Instance == null || TalkManager.Instance.ListTopicTellMeAbout == null)
                return;

            string key = LeadKeyPrefix + arcId;
            List<TalkManager.ListItem> list = TalkManager.Instance.ListTopicTellMeAbout;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] != null && !string.IsNullOrEmpty(list[i].key)
                    && (list[i].key.StartsWith(LeadKeyPrefix)
                        || list[i].key.StartsWith(AcceptKeyPrefix)
                        || list[i].key.StartsWith(DeclineKeyPrefix)))
                {
                    list.RemoveAt(i);
                }
            }

            TalkManager.ListItem item = new TalkManager.ListItem();
            item.type = TalkManager.ListItemType.Item;
            item.questionType = TalkManager.QuestionType.News;
            item.key = key;
            item.caption = caption;
            // Insert after Any News / Where Am I when present.
            int insertAt = Mathf.Min(2, list.Count);
            list.Insert(insertAt, item);
        }

        static void ReplaceLeadWithChoices(string arcId, ModernQuestArc arc)
        {
            if (TalkManager.Instance == null || TalkManager.Instance.ListTopicTellMeAbout == null)
                return;

            ClearCustomTopics();

            TalkManager.ListItem accept = new TalkManager.ListItem();
            accept.type = TalkManager.ListItemType.Item;
            accept.questionType = TalkManager.QuestionType.News;
            accept.key = AcceptKeyPrefix + arcId;
            accept.caption = GetAcceptOption(arc);

            TalkManager.ListItem decline = new TalkManager.ListItem();
            decline.type = TalkManager.ListItemType.Item;
            decline.questionType = TalkManager.QuestionType.News;
            decline.key = DeclineKeyPrefix + arcId;
            decline.caption = GetDeclineOption(arc);

            List<TalkManager.ListItem> list = TalkManager.Instance.ListTopicTellMeAbout;
            int insertAt = Mathf.Min(2, list.Count);
            list.Insert(insertAt, accept);
            list.Insert(insertAt + 1, decline);
            pendingFollowUpArcId = arcId;
            choiceTopicsActive = true;
        }

        static void ClearCustomTopics()
        {
            if (TalkManager.Instance == null || TalkManager.Instance.ListTopicTellMeAbout == null)
                return;
            List<TalkManager.ListItem> list = TalkManager.Instance.ListTopicTellMeAbout;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null || string.IsNullOrEmpty(list[i].key))
                    continue;
                if (list[i].key.StartsWith(LeadKeyPrefix)
                    || list[i].key.StartsWith(AcceptKeyPrefix)
                    || list[i].key.StartsWith(DeclineKeyPrefix))
                {
                    list.RemoveAt(i);
                }
            }
        }

        static int CurrentMapId()
        {
            try
            {
                if (GameManager.Instance != null
                    && GameManager.Instance.PlayerGPS != null
                    && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    return GameManager.Instance.PlayerGPS.CurrentLocation.MapTableData.MapId;
                }
            }
            catch { /* location may be unset */ }
            return -1;
        }
    }
}

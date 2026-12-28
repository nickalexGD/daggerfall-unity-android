// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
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
    /// Weaves natural rumor lines into answers, queues follow-up replies for the
    /// right-hand conversation pane only (never the left-hand topic list), and only
    /// starts arcs when the player explicitly accepts — never on Talk-open alone.
    /// </summary>
    public static class OrganicTalkDiscovery
    {
        public const string LeadKeyPrefix = "modern_lead:";
        public const string AcceptKeyPrefix = "modern_accept:";
        public const string DeclineKeyPrefix = "modern_decline:";
        public const string HowKnowMeKey = "modern_how_know_me";

        const float TownVisitCooldownSeconds = 480f; // 8 minutes — entering a town shouldn't fire an arc on the first chat
        const float DomainWeaveChance = 0.22f;
        const float StreetWeaveChance = 0.07f;
        const float StreetUnsuspectingChance = 0.04f;
        /// <summary>Distinct NPC conversations in this town before street can offer Medium+ without an unsuspecting roll.</summary>
        const int MinTownEngagementForMajorStreet = 3;

        static string conversationKey = string.Empty;
        static string pendingFollowUpArcId = string.Empty;
        static bool choiceTopicsActive;
        static bool leadWovenThisConversation;
        static float lastWeaveRealtime = -999f;
        static int lastWeaveMapId = int.MinValue;
        static int engagementMapId = int.MinValue;
        static int townEngagementCount;
        static string lastEngagementConversationKey = string.Empty;
        /// <summary>
        /// Pending lead / accept / decline choices for the right-hand conversation pane only.
        /// Never injected into TalkManager's left-hand topic list.
        /// </summary>
        static readonly List<TalkManager.ListItem> activeFollowUpTopics = new List<TalkManager.ListItem>(4);

        public static bool HasPendingFollowUp
        {
            get { return !string.IsNullOrEmpty(pendingFollowUpArcId); }
        }

        /// <summary>True when accept/decline choice topics are active after a lead.</summary>
        public static bool HasActiveChoices
        {
            get { return choiceTopicsActive && !string.IsNullOrEmpty(pendingFollowUpArcId); }
        }

        public static void OnTalkClosed()
        {
            conversationKey = string.Empty;
            pendingFollowUpArcId = string.Empty;
            choiceTopicsActive = false;
            leadWovenThisConversation = false;
            activeFollowUpTopics.Clear();
        }

        /// <summary>
        /// Exact Grok Bot player spoken lines for "Have we met?" / "How do you know me?" and "Any news?".
        /// Also returns the topic caption for modern lead/accept/decline follow-ups.
        /// Returns null when the topic should use vanilla question text.
        /// </summary>
        public static string TryGetModernQuestionText(TalkManager.ListItem listItem, DaggerfallTalkWindow.TalkTone talkTone)
        {
            if (listItem == null)
                return null;

            if (!string.IsNullOrEmpty(listItem.key))
            {
                if (listItem.key == HowKnowMeKey)
                    return GetHowKnowMeQuestion(talkTone, listItem.caption);

                if (listItem.key.StartsWith(LeadKeyPrefix)
                    || listItem.key.StartsWith(AcceptKeyPrefix)
                    || listItem.key.StartsWith(DeclineKeyPrefix))
                {
                    return string.IsNullOrEmpty(listItem.caption) ? null : listItem.caption;
                }
            }

            if (listItem.questionType == TalkManager.QuestionType.News)
                return GetAnyNewsQuestion(talkTone);

            return null;
        }

        /// <summary>
        /// Active modern follow-up / choice topics for the right-hand conversation panel.
        /// Reads OrganicTalkDiscovery pending state directly — does not require entries in
        /// TalkManager.ListTopicTellMeAbout (left-hand topic list stays free of reply options).
        /// </summary>
        public static List<TalkManager.ListItem> GetActiveFollowUpTopics()
        {
            List<TalkManager.ListItem> result = new List<TalkManager.ListItem>(activeFollowUpTopics.Count);
            if (string.IsNullOrEmpty(pendingFollowUpArcId) || activeFollowUpTopics.Count == 0)
                return result;

            for (int i = 0; i < activeFollowUpTopics.Count; i++)
            {
                TalkManager.ListItem item = activeFollowUpTopics[i];
                if (item == null || string.IsNullOrEmpty(item.key))
                    continue;
                if (item.key.StartsWith(LeadKeyPrefix)
                    || item.key.StartsWith(AcceptKeyPrefix)
                    || item.key.StartsWith(DeclineKeyPrefix))
                {
                    result.Add(item);
                }
            }
            return result;
        }

        static string GetHowKnowMeQuestion(DaggerfallTalkWindow.TalkTone talkTone, string caption)
        {
            bool howKnowMe = !string.IsNullOrEmpty(caption)
                && caption.IndexOf("know me", System.StringComparison.OrdinalIgnoreCase) >= 0;
            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;
            bool useAlt = ((uint)seed & 1u) == 1u;

            switch (talkTone)
            {
                case DaggerfallTalkWindow.TalkTone.Polite:
                    if (howKnowMe || useAlt)
                        return "Do you know who I am?";
                    return "Forgive me, friend - have we met before?";
                case DaggerfallTalkWindow.TalkTone.Blunt:
                    return useAlt ? "Have we crossed paths before?" : "Do I know you?";
                default:
                    if (howKnowMe || useAlt)
                        return "You seem to know my face. Have we met?";
                    return "Have we met somewhere before?";
            }
        }

        static string GetAnyNewsQuestion(DaggerfallTalkWindow.TalkTone talkTone)
        {
            switch (talkTone)
            {
                case DaggerfallTalkWindow.TalkTone.Polite:
                    return "Might I ask what news is going around town?";
                case DaggerfallTalkWindow.TalkTone.Blunt:
                    return "Any news worth hearing?";
                default:
                    return "What's the word around town lately?";
            }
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
                activeFollowUpTopics.Clear();
                NoteTownEngagement(key);
            }
        }

        /// <summary>
        /// Count distinct NPC conversations in the current town so street Major/Epic leads
        /// feel earned (or rare) rather than firing on the first townsfolk chat.
        /// </summary>
        static void NoteTownEngagement(string key)
        {
            if (string.IsNullOrEmpty(key) || key == "none" || key.StartsWith("talk:"))
                return;

            int mapId = CurrentMapId();
            if (mapId != engagementMapId)
            {
                engagementMapId = mapId;
                townEngagementCount = 0;
                lastEngagementConversationKey = string.Empty;
            }

            if (key == lastEngagementConversationKey)
                return;

            lastEngagementConversationKey = key;
            townEngagementCount++;
        }

        static bool StreetCanOfferMajorArc(bool streetUnsuspecting)
        {
            // Rare unsuspecting roll, or the player has already talked to several townsfolk.
            return streetUnsuspecting || townEngagementCount >= MinTownEngagementForMajorStreet;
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
        /// Consumes the pending follow-up so the same rumor/choice cannot be looped in this conversation.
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
                // Lead already consumed (advanced to accept/decline) or stale after clear.
                if (choiceTopicsActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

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
                if (!choiceTopicsActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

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
                if (!choiceTopicsActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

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

            if (listItem.key == HowKnowMeKey)
            {
                answer = BuildHowKnowMeReply();
                return true;
            }

            return false;
        }

        static bool IsActiveFollowUpKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;
            for (int i = 0; i < activeFollowUpTopics.Count; i++)
            {
                TalkManager.ListItem item = activeFollowUpTopics[i];
                if (item != null && item.key == key)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// After a normal answer, maybe append a rumor paragraph and queue a right-pane follow-up.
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

        /// <summary>
        /// Keep normal conversation starters (HowKnowMe) on the left-hand topic list after
        /// AssembleTopicLists rebuilds, and scrub any leftover lead/accept/decline options so
        /// follow-up replies stay strictly in the right-hand conversation pane.
        /// </summary>
        public static void EnsureFollowUpTopicsInjected()
        {
            EnsureHowKnowMeTopicInjected();
            ScrubFollowUpsFromTopicList();
            EnsurePendingFollowUpsMaterialized();
        }

        /// <summary>
        /// Rebuild in-memory follow-up ListItems from pending state when the list was cleared
        /// but the lead/choices are still active (e.g. after Talk list rebuilds).
        /// Does not touch TalkManager.ListTopicTellMeAbout.
        /// </summary>
        static void EnsurePendingFollowUpsMaterialized()
        {
            if (string.IsNullOrEmpty(pendingFollowUpArcId))
            {
                activeFollowUpTopics.Clear();
                return;
            }

            if (activeFollowUpTopics.Count > 0)
                return;

            ModernQuestArc arc;
            if (!TryResolveTalkScript(pendingFollowUpArcId, out arc))
                return;

            if (choiceTopicsActive)
                ReplaceLeadWithChoices(pendingFollowUpArcId, arc);
            else
                InjectFollowUpTopic(pendingFollowUpArcId, GetTopicCaption(arc));
        }

        /// <summary>Remove modern lead/accept/decline entries from the left-hand Tell Me About list.</summary>
        static void ScrubFollowUpsFromTopicList()
        {
            if (TalkManager.Instance == null || TalkManager.Instance.ListTopicTellMeAbout == null)
                return;

            List<TalkManager.ListItem> list = TalkManager.Instance.ListTopicTellMeAbout;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                TalkManager.ListItem item = list[i];
                if (item == null || string.IsNullOrEmpty(item.key))
                    continue;
                if (item.key.StartsWith(LeadKeyPrefix)
                    || item.key.StartsWith(AcceptKeyPrefix)
                    || item.key.StartsWith(DeclineKeyPrefix))
                {
                    list.RemoveAt(i);
                }
            }
        }

        /// <summary>Keep the "How do you know me?" / "Have we met?" topic present after list rebuilds.</summary>
        public static void EnsureHowKnowMeTopicInjected()
        {
            if (TalkManager.Instance == null || TalkManager.Instance.ListTopicTellMeAbout == null)
                return;

            List<TalkManager.ListItem> list = TalkManager.Instance.ListTopicTellMeAbout;
            string caption = ResolveHowKnowMeCaption();
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].key == HowKnowMeKey)
                {
                    list[i].caption = caption;
                    // Keep pinned at the top of the visible Talk topic list.
                    if (i != 0)
                    {
                        TalkManager.ListItem existing = list[i];
                        list.RemoveAt(i);
                        list.Insert(0, existing);
                    }
                    return;
                }
            }

            TalkManager.ListItem item = new TalkManager.ListItem();
            item.type = TalkManager.ListItemType.Item;
            item.questionType = TalkManager.QuestionType.News;
            item.key = HowKnowMeKey;
            item.caption = caption;
            // Top of the immediately visible Talk topic list — no hunting through submenus.
            list.Insert(0, item);
        }

        static string ResolveHowKnowMeCaption()
        {
            int reaction = TalkManager.Instance != null ? TalkManager.Instance.ReactionToPlayer : 0;
            bool recognized = reaction <= -10 || reaction >= 10
                || HasWorldTitle()
                || HasSharedGuildMembership()
                || GetRegionalLegalRep() <= -15
                || GetRegionalLegalRep() >= 15
                || GetSocialGroupRep() >= 10;
            return recognized ? "How do you know me?" : "Have we met?";
        }

        static string BuildHowKnowMeReply()
        {
            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;
            // Most specific true-to-state reply first.
            string title;
            if (TryGetWorldTitle(out title))
            {
                string[] lines =
                {
                    "Hard not to hear of someone folks are calling " + title + ". Word travels fast along the Iliac Bay when a job gets settled like that.",
                    "People around here still talk about " + title + ". You made enough noise that even quiet towns caught wind of it.",
                };
                return PickDeterministic(lines, seed);
            }

            string guild;
            if (TryGetSharedGuildName(out guild))
            {
                string[] lines =
                {
                    "We wear the same colors, don't we? Anyone who puts in work for the " + guild + " gets their name passed around the hall.",
                    "Your name's on the " + guild + " rolls. Even if we haven't shared a table, folks here know who's pulling their weight.",
                };
                return PickDeterministic(lines, seed);
            }

            int regional = GetRegionalLegalRep();
            string region = GetCurrentRegionName();
            if (regional >= 15)
            {
                string[] lines =
                {
                    "You've made a good name for yourself around " + region + ". Shopkeepers and tavern folk remember someone who actually gets things done.",
                    "Folks in " + region + " speak well of you. That's rare enough around here that people pay attention when you walk in.",
                };
                return PickDeterministic(lines, seed);
            }
            if (regional <= -15)
            {
                string[] lines =
                {
                    "Half the watch in " + region + " knows your face by now. People keep an eye out when trouble walks down the street.",
                    "Your name comes up whenever folks talk about who to stay clear of in " + region + ". I'd rather keep this brief.",
                };
                return PickDeterministic(lines, seed);
            }

            string socialLine;
            if (TryGetSocialGroupReply(out socialLine))
                return socialLine;

            string[] stranger =
            {
                "I don't, really. You've got the look of someone fresh off the road, and word travels quickly in a town this size.",
                "Never met you before today, stranger. Just heard your name tossed around the square earlier.",
                "Couldn't say I know you at all. Folks here just like to size up every new face that passes through the gates.",
            };
            return PickDeterministic(stranger, seed);
        }

        static bool HasWorldTitle()
        {
            string unused;
            return TryGetWorldTitle(out unused);
        }

        static bool TryGetWorldTitle(out string title)
        {
            title = null;
            if (ModernQuestStateStore.Instance == null || ModernQuestStateStore.Instance.Data == null)
                return false;
            List<string> titles = ModernQuestStateStore.Instance.Data.WorldTitles;
            if (titles == null || titles.Count == 0)
                return false;
            // Prefer the most recently earned title.
            for (int i = titles.Count - 1; i >= 0; i--)
            {
                if (!string.IsNullOrEmpty(titles[i]))
                {
                    title = titles[i];
                    return true;
                }
            }
            return false;
        }

        static bool HasSharedGuildMembership()
        {
            string unused;
            return TryGetSharedGuildName(out unused);
        }

        static bool TryGetSharedGuildName(out string guildName)
        {
            guildName = null;
            if (GameManager.Instance == null || GameManager.Instance.GuildManager == null)
                return false;

            // Prefer shared membership with the NPC's guild / building context.
            TalkManager.NPCData npc = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCData : null;
            if (npc != null && npc.guildGroup != FactionFile.GuildGroups.None
                && GameManager.Instance.GuildManager.HasJoined(npc.guildGroup))
            {
                IGuild shared = GameManager.Instance.GuildManager.GetGuild(npc.guildGroup);
                if (shared != null && shared.IsMember())
                {
                    guildName = shared.GetGuildName();
                    if (!string.IsNullOrEmpty(guildName))
                        return true;
                }
            }

            // Inside a guildhall / temple — any membership counts as shared hall recognition.
            OrganicTalkBucket bucket = ResolveContextBucket();
            if (bucket == OrganicTalkBucket.GuildOrScholar || bucket == OrganicTalkBucket.Temple)
            {
                List<IGuild> memberships = GameManager.Instance.GuildManager.GetMemberships();
                if (memberships != null)
                {
                    for (int i = 0; i < memberships.Count; i++)
                    {
                        if (memberships[i] != null && memberships[i].IsMember())
                        {
                            guildName = memberships[i].GetGuildName();
                            if (!string.IsNullOrEmpty(guildName))
                                return true;
                        }
                    }
                }
            }

            return false;
        }

        static int GetRegionalLegalRep()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null
                    || GameManager.Instance.PlayerGPS == null)
                    return 0;
                int idx = GameManager.Instance.PlayerGPS.CurrentRegionIndex;
                var pe = GameManager.Instance.PlayerEntity;
                if (pe.RegionData != null && idx >= 0 && idx < pe.RegionData.Length)
                    return pe.RegionData[idx].LegalRep;
            }
            catch { /* region data unavailable */ }
            return 0;
        }

        static string GetCurrentRegionName()
        {
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null)
                {
                    string name = GameManager.Instance.PlayerGPS.CurrentLocalizedRegionName;
                    if (!string.IsNullOrEmpty(name))
                        return name;
                }
            }
            catch { /* GPS unavailable */ }
            return "these parts";
        }

        static int GetSocialGroupRep()
        {
            try
            {
                if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null
                    || TalkManager.Instance == null)
                    return 0;
                TalkManager.NPCData npc = TalkManager.Instance.CurrentNPCData;
                if (npc == null)
                    return 0;
                int sgroup = (int)npc.socialGroup;
                short[] reps = GameManager.Instance.PlayerEntity.SGroupReputations;
                if (reps != null && sgroup >= 0 && sgroup < reps.Length)
                    return reps[sgroup];
            }
            catch { /* sgroup unavailable */ }
            return 0;
        }

        static bool TryGetSocialGroupReply(out string reply)
        {
            reply = null;
            if (GetSocialGroupRep() < 10 || TalkManager.Instance == null)
                return false;

            TalkManager.NPCData npc = TalkManager.Instance.CurrentNPCData;
            if (npc == null)
                return false;

            switch (npc.socialGroup)
            {
                case FactionFile.SocialGroups.Nobility:
                    reply = "The courts keep track of capable outsiders. Your name came up in decent company recently.";
                    return true;
                case FactionFile.SocialGroups.Merchants:
                    reply = "Caravan masters and shopkeepers talk. Word is you're reliable when coin's on the line.";
                    return true;
                case FactionFile.SocialGroups.Scholars:
                    reply = "Word gets around the halls of learning faster than you'd think. Someone mentioned your name in passing.";
                    return true;
                case FactionFile.SocialGroups.Underworld:
                    reply = "In my line of work, it pays to know who's moving through town. Let's just say your name's been mentioned.";
                    return true;
                case FactionFile.SocialGroups.Commoners:
                    reply = "Ordinary folk notice when someone treats them decently. People around town have a good word for you.";
                    return true;
                default:
                    return false;
            }
        }

        static string PickDeterministic(string[] lines, int seed)
        {
            if (lines == null || lines.Length == 0)
                return string.Empty;
            int idx = (int)((uint)seed % (uint)lines.Length);
            if (idx < 0)
                idx = -idx % lines.Length;
            return lines[idx];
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
            bool streetAllowsMajor = StreetCanOfferMajorArc(streetUnsuspecting);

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

                // Street townsfolk: grounded Small/local color by default.
                // Medium/Epic (e.g. Pale Sovereign) only via rare unsuspecting roll or earned engagement.
                // Never treat "listed in many TalkBuckets" as a free Major pass on the street.
                if (bucket == OrganicTalkBucket.StreetLocal)
                {
                    if (arc.Tier == ModernQuestTier.Small)
                        return true;
                    return streetAllowsMajor;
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

            // Medium / Epic: keep primarily on fitting domain NPCs.
            switch (arc.Hook)
            {
                case ModernQuestHookKind.TavernRumor:
                case ModernQuestHookKind.CityHappening:
                    if (bucket == OrganicTalkBucket.Tavern)
                        return true;
                    if (bucket == OrganicTalkBucket.StreetLocal)
                    {
                        // Engagement can unlock Medium street color; Epic only on rare unsuspecting.
                        if (arc.Tier == ModernQuestTier.Epic)
                            return streetUnsuspecting;
                        return streetAllowsMajor;
                    }
                    return false;
                case ModernQuestHookKind.RareDiscovery:
                case ModernQuestHookKind.ItemDiscovery:
                case ModernQuestHookKind.RelicDrop:
                    if (bucket == OrganicTalkBucket.GuildOrScholar || bucket == OrganicTalkBucket.Temple)
                        return true;
                    return bucket == OrganicTalkBucket.StreetLocal && streetUnsuspecting;
                case ModernQuestHookKind.ReputationMilestone:
                    if (bucket == OrganicTalkBucket.CourtOrWealth || bucket == OrganicTalkBucket.Tavern)
                        return true;
                    return bucket == OrganicTalkBucket.StreetLocal && streetUnsuspecting;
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
                    if (bucket == OrganicTalkBucket.Tavern)
                        return true;
                    // Street: Small already handled above; Medium only with engagement / unsuspecting.
                    return bucket == OrganicTalkBucket.StreetLocal && streetAllowsMajor
                        && arc.Tier != ModernQuestTier.Epic;
                default:
                    if (bucket == OrganicTalkBucket.Tavern)
                        return true;
                    return bucket == OrganicTalkBucket.StreetLocal && arc.Tier == ModernQuestTier.Medium
                        && streetAllowsMajor;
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

        /// <summary>
        /// Store a pending lead follow-up for the right-hand conversation pane only.
        /// Does not inject into TalkManager.ListTopicTellMeAbout.
        /// </summary>
        static void InjectFollowUpTopic(string arcId, string caption)
        {
            activeFollowUpTopics.Clear();
            ScrubFollowUpsFromTopicList();

            TalkManager.ListItem item = new TalkManager.ListItem();
            item.type = TalkManager.ListItemType.Item;
            item.questionType = TalkManager.QuestionType.News;
            item.key = LeadKeyPrefix + arcId;
            item.caption = caption;
            activeFollowUpTopics.Add(item);
        }

        /// <summary>
        /// After the player picks a lead, replace it with accept/decline choices in the
        /// right-hand conversation pane only (not the left-hand topic list).
        /// </summary>
        static void ReplaceLeadWithChoices(string arcId, ModernQuestArc arc)
        {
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

            activeFollowUpTopics.Add(accept);
            activeFollowUpTopics.Add(decline);
            pendingFollowUpArcId = arcId;
            choiceTopicsActive = true;
        }

        /// <summary>
        /// Clear pending follow-up / choice topics so the same rumor cannot be chosen twice
        /// in this conversation. Also scrubs any leftovers from the left-hand topic list.
        /// </summary>
        static void ClearCustomTopics()
        {
            activeFollowUpTopics.Clear();
            ScrubFollowUpsFromTopicList();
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

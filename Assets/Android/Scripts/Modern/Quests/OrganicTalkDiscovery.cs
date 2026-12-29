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
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// NPC context used to match organic Talk leads to purposeful interior hubs.
    /// StreetLocal remains for classification only — custom quest leads never weave there.
    /// </summary>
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
    /// Custom leads cluster at interior hubs (taverns, guilds, temples, courts, shops)
    /// and never on random exterior street pedestrians. Follow-up replies stay in the
    /// right-hand conversation pane only (never the left-hand topic list).
    /// Asking about a rumor arms a Heard Rumor in the world; the Quest Journal stays
    /// clean until the player discovers a physical clue or matching dungeon. Optional
    /// Witcher-style personality replies are pure roleplay and never accept/decline.
    /// </summary>
    public static class OrganicTalkDiscovery
    {
        public const string LeadKeyPrefix = "modern_lead:";
        public const string ReplyCuriousKeyPrefix = "modern_reply_curious:";
        public const string ReplyWryKeyPrefix = "modern_reply_wry:";
        public const string ReplyKindKeyPrefix = "modern_reply_kind:";
        // Legacy prefixes kept for scrubbing mid-conversation leftovers from older builds.
        public const string AcceptKeyPrefix = "modern_accept:";
        public const string DeclineKeyPrefix = "modern_decline:";
        public const string HowKnowMeKey = "modern_how_know_me";

        const float TownVisitCooldownSeconds = 480f; // 8 minutes — one hub lead per town visit window

        static string conversationKey = string.Empty;
        static string pendingFollowUpArcId = string.Empty;
        static bool personalityRepliesActive;
        static bool leadWovenThisConversation;
        static float lastWeaveRealtime = -999f;
        static int lastWeaveMapId = int.MinValue;
        /// <summary>
        /// Pending lead / personality-reply topics for the right-hand conversation pane only.
        /// Never injected into TalkManager's left-hand topic list.
        /// </summary>
        static readonly List<TalkManager.ListItem> activeFollowUpTopics = new List<TalkManager.ListItem>(4);

        public static bool HasPendingFollowUp
        {
            get { return !string.IsNullOrEmpty(pendingFollowUpArcId); }
        }

        /// <summary>True when optional personality replies are active after a lead follow-up.</summary>
        public static bool HasActiveChoices
        {
            get { return personalityRepliesActive && !string.IsNullOrEmpty(pendingFollowUpArcId); }
        }

        public static void OnTalkClosed()
        {
            conversationKey = string.Empty;
            pendingFollowUpArcId = string.Empty;
            personalityRepliesActive = false;
            leadWovenThisConversation = false;
            activeFollowUpTopics.Clear();
        }

        /// <summary>
        /// Exact Grok Bot player spoken lines for "Have we met?" / "How do you know me?" and "Any news?".
        /// Also returns the topic caption for modern lead / personality-reply follow-ups.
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

                if (IsModernFollowUpKey(listItem.key))
                    return string.IsNullOrEmpty(listItem.caption) ? null : listItem.caption;
            }

            if (listItem.questionType == TalkManager.QuestionType.News)
                return GetAnyNewsQuestion(talkTone);

            return null;
        }

        /// <summary>
        /// Active modern follow-up / personality topics for the right-hand conversation panel.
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
                if (IsModernFollowUpKey(item.key))
                    result.Add(item);
            }
            return result;
        }

        static bool IsModernFollowUpKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return false;
            return key.StartsWith(LeadKeyPrefix)
                || key.StartsWith(ReplyCuriousKeyPrefix)
                || key.StartsWith(ReplyWryKeyPrefix)
                || key.StartsWith(ReplyKindKeyPrefix)
                || key.StartsWith(AcceptKeyPrefix)
                || key.StartsWith(DeclineKeyPrefix);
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
                personalityRepliesActive = false;
                leadWovenThisConversation = false;
                activeFollowUpTopics.Clear();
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

        /// <summary>
        /// True for purposeful interior hubs that may carry custom quest leads.
        /// Exterior street pedestrians and ordinary houses are never hubs.
        /// </summary>
        public static bool IsPurposefulHubBucket(OrganicTalkBucket bucket)
        {
            return bucket == OrganicTalkBucket.Tavern
                || bucket == OrganicTalkBucket.GuildOrScholar
                || bucket == OrganicTalkBucket.Temple
                || bucket == OrganicTalkBucket.CourtOrWealth;
        }

        public static OrganicTalkBucket ResolveContextBucket()
        {
            PlayerEnterExit pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;

            // Exterior street pedestrians stay StreetLocal — custom quest leads never weave there.
            if (pee == null || !pee.IsPlayerInsideBuilding)
                return OrganicTalkBucket.StreetLocal;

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

            // Shopkeepers / trade counters — merchant and trade-route leads.
            // Bookseller already mapped to GuildOrScholar above.
            if (RMBLayout.IsShop(bt))
                return OrganicTalkBucket.CourtOrWealth;

            // Ordinary residences stay non-hub (vanilla talk only).
            if (RMBLayout.IsResidence(bt)
                || (bt >= DFLocation.BuildingTypes.House1 && bt <= DFLocation.BuildingTypes.House6)
                || bt == DFLocation.BuildingTypes.HouseForSale)
                return OrganicTalkBucket.StreetLocal;

            // Faction hints for static NPCs when building type is ambiguous public interiors.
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
                        case FactionFile.GuildGroups.Necromancers:
                        case FactionFile.GuildGroups.Witches:
                            return OrganicTalkBucket.GuildOrScholar;
                        case FactionFile.GuildGroups.GeneralPopulace:
                            // Thieves Guild uses GeneralPopulace + Underworld social group.
                            if (factionData.sgroup == (int)FactionFile.SocialGroups.Underworld)
                                return OrganicTalkBucket.GuildOrScholar;
                            break;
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

                    if (factionData.sgroup == (int)FactionFile.SocialGroups.Merchants
                        || factionData.sgroup == (int)FactionFile.SocialGroups.Nobility)
                        return OrganicTalkBucket.CourtOrWealth;
                    if (factionData.sgroup == (int)FactionFile.SocialGroups.Scholars
                        || factionData.sgroup == (int)FactionFile.SocialGroups.GuildMembers
                        || factionData.sgroup == (int)FactionFile.SocialGroups.Underworld)
                        return OrganicTalkBucket.GuildOrScholar;
                }
            }

            return OrganicTalkBucket.StreetLocal;
        }

        /// <summary>
        /// Intercept custom modern_lead / personality-reply topics before GetAnswerText.
        /// Asking the lead arms a Heard Rumor (no Journal entry). Personality replies are
        /// optional roleplay only and never start or reject the quest.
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
                // Lead already consumed (advanced to personality replies) or stale after clear.
                if (personalityRepliesActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

                ModernQuestArc arc;
                if (!TryResolveTalkScript(arcId, out arc))
                    return false;

                answer = NormalizeAsciiTalk(GetFollowUpReply(arc));
                ArmHeardRumor(arcId, arc);
                ReplaceLeadWithPersonalityReplies(arcId, arc);
                personalityRepliesActive = true;
                return true;
            }

            if (listItem.key.StartsWith(ReplyCuriousKeyPrefix))
            {
                string arcId = listItem.key.Substring(ReplyCuriousKeyPrefix.Length);
                if (!personalityRepliesActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

                ModernQuestArc arc;
                TryResolveTalkScript(arcId, out arc);
                answer = NormalizeAsciiTalk(GetCuriousNpcReply(arc));
                ClearPersonalityReplies();
                return true;
            }

            if (listItem.key.StartsWith(ReplyWryKeyPrefix))
            {
                string arcId = listItem.key.Substring(ReplyWryKeyPrefix.Length);
                if (!personalityRepliesActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

                ModernQuestArc arc;
                TryResolveTalkScript(arcId, out arc);
                answer = NormalizeAsciiTalk(GetWryNpcReply(arc));
                ClearPersonalityReplies();
                return true;
            }

            if (listItem.key.StartsWith(ReplyKindKeyPrefix))
            {
                string arcId = listItem.key.Substring(ReplyKindKeyPrefix.Length);
                if (!personalityRepliesActive || pendingFollowUpArcId != arcId || !IsActiveFollowUpKey(listItem.key))
                    return false;

                ModernQuestArc arc;
                TryResolveTalkScript(arcId, out arc);
                answer = NormalizeAsciiTalk(GetKindNpcReply(arc));
                ClearPersonalityReplies();
                return true;
            }

            if (listItem.key == HowKnowMeKey)
            {
                answer = NormalizeAsciiTalk(BuildHowKnowMeReply());
                return true;
            }

            return false;
        }

        static void ClearPersonalityReplies()
        {
            ClearCustomTopics();
            pendingFollowUpArcId = string.Empty;
            personalityRepliesActive = false;
        }

        /// <summary>
        /// Record the rumor as heard-in-world without opening a Journal entry.
        /// Optionally discovers the assigned dungeon when the intro stage is dungeon-led.
        /// </summary>
        static void ArmHeardRumor(string arcId, ModernQuestArc arc)
        {
            if (ModernQuestStateStore.Instance == null || string.IsNullOrEmpty(arcId))
                return;

            ModernQuestStateStore.Instance.MarkHeardRumor(arcId);
            ModernQuestStateStore.Instance.MarkHook("lead_" + arcId);
            ModernQuestStateStore.Instance.Save();

            if (DynamicQuestDirector.Instance != null)
                DynamicQuestDirector.Instance.QuietlyPrepareHeardRumor(arcId);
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
        /// After a normal answer, maybe surface a standalone custom rumor and queue a right-pane follow-up.
        /// Street / exterior pedestrians never receive custom quest leads — only purposeful hubs.
        /// When a custom hub rumor fires, return ONLY the rumor (never mash onto the vanilla answer):
        /// Talk TextLabels strip newlines and would otherwise glue unrelated topics into one paragraph.
        /// </summary>
        public static string MaybeWeaveRumor(TalkManager.ListItem listItem, string answer)
        {
            EnsureConversationBound();
            if (leadWovenThisConversation || personalityRepliesActive || HasPendingFollowUp)
                return NormalizeAsciiTalk(answer);
            if (!IsEligibleQuestion(listItem))
                return NormalizeAsciiTalk(answer);
            if (!CanWeaveNow())
                return NormalizeAsciiTalk(answer);

            OrganicTalkBucket bucket = ResolveContextBucket();
            // Keep exterior street talk (and ordinary houses) vanilla — no custom leads.
            if (!IsPurposefulHubBucket(bucket))
                return NormalizeAsciiTalk(answer);

            string arcId;
            if (!TryPickArcForBucket(bucket, out arcId))
                return NormalizeAsciiTalk(answer);

            ModernQuestArc arc;
            if (!TryResolveTalkScript(arcId, out arc))
                return NormalizeAsciiTalk(answer);

            string rumor = NormalizeAsciiTalk(GetRumorLine(arc));
            if (string.IsNullOrEmpty(rumor))
                return NormalizeAsciiTalk(answer);

            pendingFollowUpArcId = arcId;
            leadWovenThisConversation = true;
            lastWeaveRealtime = Time.unscaledTime;
            lastWeaveMapId = CurrentMapId();
            InjectFollowUpTopic(arcId, GetTopicCaption(arc));

            // Standalone NPC response — do not concatenate onto the unrelated vanilla answer.
            return rumor;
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

            if (personalityRepliesActive)
                ReplaceLeadWithPersonalityReplies(pendingFollowUpArcId, arc);
            else
                InjectFollowUpTopic(pendingFollowUpArcId, GetTopicCaption(arc));
        }

        /// <summary>Remove modern lead/personality/legacy accept-decline entries from the left-hand Tell Me About list.</summary>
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
                if (IsModernFollowUpKey(item.key))
                    list.RemoveAt(i);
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
                || GetSocialGroupRep() >= 10
                || HasNotableFactionStanding();
            return recognized ? "How do you know me?" : "Have we met?";
        }

        static bool HasNotableFactionStanding()
        {
            string unused;
            return TryGetFactionStandingReply(out unused);
        }

        static string BuildHowKnowMeReply()
        {
            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;

            // Non-binary faction recognition — react to the NPC's own social group standing first.
            string factionLine;
            if (TryGetFactionStandingReply(out factionLine))
                return factionLine;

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

        static bool TryGetFactionStandingReply(out string reply)
        {
            reply = null;
            if (TalkManager.Instance == null)
                return false;
            TalkManager.NPCData npc = TalkManager.Instance.CurrentNPCData;
            if (npc == null)
                return false;
            return ModernFactionStanding.TryGetRecognitionLine(npc.socialGroup, out reply);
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
            if (!IsPurposefulHubBucket(bucket))
                return false;

            // CanWeaveNow already enforced the town/global cooldown. When a matching hub has
            // eligible arcs, the first News/Work/etc. inquiry surfaces a lead reliably —
            // no spam-talking required, and no random street fishing.
            List<string> candidates = CollectEligibleArcsForBucket(bucket);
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

        static List<string> CollectEligibleArcsForBucket(OrganicTalkBucket bucket)
        {
            List<string> candidates = new List<string>(16);
            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                if (string.IsNullOrEmpty(arc.Id))
                    continue;
                if (DynamicQuestDirector.Instance.IsArcStartedOrDone(arc.Id))
                    continue;
                if (ModernQuestStateStore.Instance.HasHeardRumor(arc.Id))
                    continue;
                if (ModernQuestStateStore.Instance.HasTriggeredHook("declined_" + arc.Id))
                    continue;
                if (ModernQuestStateStore.Instance.HasTriggeredHook("offered_" + arc.Id)
                    && ModernQuestStateStore.Instance.HasTriggeredHook("lead_" + arc.Id))
                    continue;

                if (!ArcMatchesBucket(arc, bucket))
                    continue;

                candidates.Add(arc.Id);
            }
            return candidates;
        }

        /// <summary>
        /// Match an arc to a purposeful hub. StreetLocal never matches — former street/town
        /// arcs remount to Tavern (general Iliac Bay) or their thematic hub via Hook/TalkBuckets.
        /// </summary>
        static bool ArcMatchesBucket(ModernQuestArc arc, OrganicTalkBucket bucket)
        {
            if (!IsPurposefulHubBucket(bucket))
                return false;

            if (arc.TalkBuckets != null && arc.TalkBuckets.Length > 0)
            {
                for (int i = 0; i < arc.TalkBuckets.Length; i++)
                {
                    OrganicTalkBucket listed = arc.TalkBuckets[i];
                    // Legacy StreetLocal catalog entries remount to Tavern hubs.
                    if (listed == OrganicTalkBucket.StreetLocal)
                        listed = OrganicTalkBucket.Tavern;
                    if (listed == bucket)
                        return true;
                }
                return false;
            }

            // Fallback mapping for Expanded / HighFantasy / Wave2 by Hook + Tier.
            // Former StreetLocal Small arcs now surface at Tavern (and fitting domain hubs).
            if (arc.Tier == ModernQuestTier.Small)
            {
                if (bucket == OrganicTalkBucket.Tavern)
                    return true;
                if (bucket == OrganicTalkBucket.GuildOrScholar
                    && (arc.Hook == ModernQuestHookKind.BuildingVisit
                        || arc.Hook == ModernQuestHookKind.RareDiscovery
                        || arc.Hook == ModernQuestHookKind.ItemDiscovery
                        || arc.Hook == ModernQuestHookKind.RelicDrop))
                    return true;
                if (bucket == OrganicTalkBucket.Temple
                    && (arc.Hook == ModernQuestHookKind.BuildingVisit
                        || arc.Hook == ModernQuestHookKind.ItemDiscovery
                        || arc.Hook == ModernQuestHookKind.RelicDrop))
                    return true;
                if (bucket == OrganicTalkBucket.CourtOrWealth
                    && (arc.Hook == ModernQuestHookKind.BuildingVisit
                        || arc.Hook == ModernQuestHookKind.CityHappening
                        || arc.Hook == ModernQuestHookKind.ReputationMilestone))
                    return true;
                return false;
            }

            // Medium / Epic: domain NPCs only (no street fallback).
            switch (arc.Hook)
            {
                case ModernQuestHookKind.TavernRumor:
                case ModernQuestHookKind.CityHappening:
                    return bucket == OrganicTalkBucket.Tavern
                        || (arc.Hook == ModernQuestHookKind.CityHappening
                            && bucket == OrganicTalkBucket.CourtOrWealth);
                case ModernQuestHookKind.RareDiscovery:
                case ModernQuestHookKind.ItemDiscovery:
                case ModernQuestHookKind.RelicDrop:
                    return bucket == OrganicTalkBucket.GuildOrScholar
                        || bucket == OrganicTalkBucket.Temple;
                case ModernQuestHookKind.ReputationMilestone:
                    return bucket == OrganicTalkBucket.CourtOrWealth
                        || bucket == OrganicTalkBucket.Tavern;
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
                    // Night/rest color now told by innkeepers and tavern patrons.
                    return bucket == OrganicTalkBucket.Tavern;
                default:
                    return bucket == OrganicTalkBucket.Tavern;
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
            string placeHint = AtmosphericPlaceHintForArc(arc);
            if (!string.IsNullOrEmpty(hook) && !string.IsNullOrEmpty(placeHint))
                return hook + " " + placeHint;
            if (!string.IsNullOrEmpty(hook))
                return hook;
            if (!string.IsNullOrEmpty(placeHint))
                return "There's more to it than tavern talk. " + placeHint;
            return "There's more to it than tavern talk. Someone ought to look into it.";
        }

        /// <summary>
        /// Vague-but-useful lead about the kind of place or crowd worth checking — never a marker spoiler.
        /// </summary>
        static string AtmosphericPlaceHintForArc(ModernQuestArc arc)
        {
            ModernQuestStage stage;
            if (!string.IsNullOrEmpty(arc.IntroStageId)
                && ModernQuestCatalog.TryGetStage(arc, arc.IntroStageId, out stage))
            {
                if (stage.RequiresDungeon || stage.IsDungeonHint)
                {
                    var theme = QuestEntranceAlignment.InferThemeFromStage(stage);
                    if (theme == QuestEntranceAlignment.EntranceTheme.None)
                        theme = QuestEntranceAlignment.InferThemeFromText(
                            (arc.Title ?? string.Empty) + " " + (arc.HookToast ?? string.Empty));
                    string themeBit = QuestEntranceAlignment.ThemeObjectiveLabel(theme);
                    return "If you chase it, " + themeBit + ".";
                }

                if (stage.RequireAnyHouse)
                    return "If you chase it, a quiet town house may hold what the street will not say.";

                DFLocation.BuildingTypes building = stage.RequiredBuilding;
                if (building == DFLocation.BuildingTypes.None)
                    building = DynamicQuestDirector.InferBuildingFromArc(arc);
                return "If you chase it, " + LowerFirstAscii(DynamicQuestDirector.AtmosphericBuildingSeek(building, false)) + ".";
            }

            DFLocation.BuildingTypes inferred = DynamicQuestDirector.InferBuildingFromArc(arc);
            return "If you chase it, " + LowerFirstAscii(DynamicQuestDirector.AtmosphericBuildingSeek(inferred, false)) + ".";
        }

        static string LowerFirstAscii(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;
            char c = text[0];
            if (c >= 'A' && c <= 'Z')
                return (char)(c + 32) + text.Substring(1);
            return text;
        }

        static string GetCuriousOption(ModernQuestArc arc, int seed)
        {
            string[] lines =
            {
                "What spooked them so badly?",
                "You sound like you've seen this before.",
                "Any detail folks are leaving out?",
            };
            return PickDeterministic(lines, seed ^ 0x11);
        }

        static string GetCuriousNpcReply(ModernQuestArc arc)
        {
            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;
            string topic = !string.IsNullOrEmpty(arc.TalkTopicCaption) ? arc.TalkTopicCaption : "it";
            string placeHint = AtmosphericPlaceHintForArc(arc);
            string[] lines =
            {
                "Enough to keep quiet folk glancing over their shoulders. Ask around carefully - the wrong ears make this worse. " + placeHint,
                "I've heard worse, and that still chilled me. Watch the alleys after dark if you chase " + topic + ". " + placeHint,
                "They wouldn't say it outright, but something about it smelled wrong. " + placeHint,
            };
            return PickDeterministic(lines, seed ^ 0x21);
        }

        static string GetWryOption(ModernQuestArc arc, int seed)
        {
            string[] lines =
            {
                "Sounds like trouble I'd rather not buy.",
                "People always leave out the ugly part.",
                "Every town has a story like that.",
            };
            return PickDeterministic(lines, seed ^ 0x31);
        }

        static string GetWryNpcReply(ModernQuestArc arc)
        {
            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;
            string[] lines =
            {
                "Ha. Maybe so. Still, the notes and footprints don't care if you believe them.",
                "Suit yourself. I'm just the messenger - the mess stays whether you buy it or not.",
                "Fair. Keep walking if you like. Just don't say nobody warned you.",
            };
            return PickDeterministic(lines, seed ^ 0x41);
        }

        static string GetKindOption(ModernQuestArc arc, int seed)
        {
            string[] lines =
            {
                "Someone ought to look after them.",
                "Keep your head down, then.",
                "Thanks for the warning.",
            };
            return PickDeterministic(lines, seed ^ 0x51);
        }

        static string GetKindNpcReply(ModernQuestArc arc)
        {
            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;
            string[] lines =
            {
                "Aye. Kind words travel farther than gold around here. Watch yourself out there.",
                "I will. And if you do look into it, start quiet - loud heroes make short graves.",
                "You're welcome. May the road be kinder to you than it was to them.",
            };
            return PickDeterministic(lines, seed ^ 0x61);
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
        /// Collapse newlines/whitespace and drop non-ASCII so DaggerfallFont never shows '?'.
        /// </summary>
        static string NormalizeAsciiTalk(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            System.Text.StringBuilder sb = new System.Text.StringBuilder(text.Length);
            bool pendingSpace = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\r' || c == '\n' || c == '\t' || c == ' ')
                {
                    pendingSpace = true;
                    continue;
                }
                if (c > 127)
                {
                    pendingSpace = true;
                    continue;
                }
                if (pendingSpace && sb.Length > 0)
                    sb.Append(' ');
                pendingSpace = false;
                sb.Append(c);
            }
            return sb.ToString();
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
        /// After the player hears lead details, replace the lead with optional Witcher-style
        /// personality replies in the right-hand pane only. None of these start or reject the quest.
        /// </summary>
        static void ReplaceLeadWithPersonalityReplies(string arcId, ModernQuestArc arc)
        {
            ClearCustomTopics();

            int seed = TalkManager.Instance != null ? TalkManager.Instance.CurrentNPCNameSeed : 0;

            TalkManager.ListItem curious = new TalkManager.ListItem();
            curious.type = TalkManager.ListItemType.Item;
            curious.questionType = TalkManager.QuestionType.News;
            curious.key = ReplyCuriousKeyPrefix + arcId;
            curious.caption = GetCuriousOption(arc, seed);

            TalkManager.ListItem wry = new TalkManager.ListItem();
            wry.type = TalkManager.ListItemType.Item;
            wry.questionType = TalkManager.QuestionType.News;
            wry.key = ReplyWryKeyPrefix + arcId;
            wry.caption = GetWryOption(arc, seed);

            TalkManager.ListItem kind = new TalkManager.ListItem();
            kind.type = TalkManager.ListItemType.Item;
            kind.questionType = TalkManager.QuestionType.News;
            kind.key = ReplyKindKeyPrefix + arcId;
            kind.caption = GetKindOption(arc, seed);

            activeFollowUpTopics.Add(curious);
            activeFollowUpTopics.Add(wry);
            activeFollowUpTopics.Add(kind);
            pendingFollowUpArcId = arcId;
            personalityRepliesActive = true;
        }

        /// <summary>
        /// Clear pending follow-up / personality topics so the same rumor cannot be chosen twice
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

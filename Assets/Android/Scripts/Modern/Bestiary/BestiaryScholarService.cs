// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallWorkshop.Game.Guilds;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Opens the town-scholar research overlay from guild / bookshop service popups.
    /// </summary>
    public static class BestiaryScholarService
    {
        public static void EnsureRegistered()
        {
            // Reserved for future service registration; currently used as a init gate.
        }

        public static bool IsScholarGuild(FactionFile.GuildGroups guildGroup)
        {
            return guildGroup == FactionFile.GuildGroups.MagesGuild
                || guildGroup == FactionFile.GuildGroups.HolyOrder;
        }

        public static bool IsBooksellerBuilding()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEnterExit == null)
                return false;
            if (!GameManager.Instance.PlayerEnterExit.IsPlayerInside)
                return false;
            return GameManager.Instance.PlayerEnterExit.BuildingDiscoveryData.buildingType
                == DFLocation.BuildingTypes.Bookseller;
        }

        public static string ResearchButtonLabel()
        {
            int n = BestiaryStore.CountUnstudied();
            if (n > 0)
                return string.Format("Research Bestiary ({0})", n);
            return "Research Bestiary";
        }

        public static bool IsGuildMember(IGuild guild)
        {
            return guild != null && guild.IsMember();
        }

        public static void OpenResearch(IUserInterfaceManager uiManager, bool freeForMember, string scholarTitle)
        {
            if (uiManager == null)
                uiManager = DaggerfallUI.UIManager;
            if (uiManager == null)
                return;
            uiManager.PushWindow(new BestiaryScholarOverlay(uiManager, freeForMember, scholarTitle));
        }

        public static void OpenFromGuild(IGuild guild, FactionFile.GuildGroups guildGroup)
        {
            if (!IsScholarGuild(guildGroup))
                return;

            bool free = IsGuildMember(guild);
            string title = guildGroup == FactionFile.GuildGroups.MagesGuild
                ? "Mages Guild Scholar"
                : "Temple Sage";
            OpenResearch(DaggerfallUI.UIManager, free, title);
        }

        public static void OpenFromBookseller()
        {
            OpenResearch(DaggerfallUI.UIManager, false, "Bookshop Scholar");
        }
    }
}

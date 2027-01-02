// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Export / upload of playtest logs from the pause menu on real saves. Never enters Playtest Lab
    /// or changes the running game.
    /// </summary>
    public static class PlaytestLogActions
    {
        public static void Export()
        {
            PlaytestStatusToast.Show(PlaytestLogExporter.ExportLatest().Message);
        }

        public static void Upload(IUserInterfaceManager uiManager, IUserInterfaceWindow previous)
        {
            if (PlaytestGitHubUploader.HasToken)
            {
                StartUpload();
                return;
            }

            // The token is normally pasted in Playtest Lab, which real saves cannot open.
            var box = new DaggerfallMessageBox(
                uiManager,
                DaggerfallMessageBox.CommonMessageBoxButtons.YesNo,
                "No GitHub upload token is saved. Use the token on your clipboard?",
                previous);
            box.OnButtonClick += (sender, button) =>
            {
                sender.CloseWindow();
                if (button != DaggerfallMessageBox.MessageBoxButtons.Yes)
                    return;
                string status;
                bool saved = PlaytestGitHubUploader.SaveTokenFromClipboard(out status);
                PlaytestStatusToast.Show(status);
                if (saved)
                    StartUpload();
            };
            box.Show();
        }

        static void StartUpload()
        {
            if (DaggerfallUI.Instance == null)
            {
                PlaytestStatusToast.Show("Upload failed: UI host unavailable.");
                return;
            }
            PlaytestTelemetryLogger.WriteSnapshotNow("pre_upload");
            PlaytestGitHubUploader.UploadLatest(DaggerfallUI.Instance, PlaytestStatusToast.Show);
        }
    }
}

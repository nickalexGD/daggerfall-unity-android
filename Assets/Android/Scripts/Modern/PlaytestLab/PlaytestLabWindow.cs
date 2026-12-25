// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallConnect.Arena2;
using DaggerfallConnect.Utility;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.Utility;
using DaggerfallWorkshop.Utility;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Dedicated Android playtest sandbox: menu launchers + telemetry controls.
    /// Charcoal/gold Fold 8 layout, touch + controller navigable.
    /// </summary>
    public class PlaytestLabWindow : DaggerfallPopupWindow
    {
        Panel card;
        TextLabel titleLabel;
        TextLabel statusLabel;
        TextLabel telemetryLabel;
        TextLabel tokenLabel;
        readonly List<Button> focusButtons = new List<Button>();
        readonly List<BaseScreenComponent> focusables = new List<BaseScreenComponent>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        int focusIndex;
        bool gamepadFocusActive;
        string statusMessage = string.Empty;

        public PlaytestLabWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 318f : 300f;
            float height = unfolded ? 188f : 182f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            titleLabel = ModernMenuStyle.Label(card, new Vector2(8, 3), "Playtest Lab", ModernMenuStyle.GoldSoft, 0.9f);
            Button closeBtn = ModernMenuStyle.MakeCloseButton(card, width);
            WireButton(closeBtn, CloseWindow);

            // Left column header
            ModernMenuStyle.Label(card, new Vector2(8, 16), "Instant Menu Launchers", ModernMenuStyle.MutedText, 0.62f);
            // Right column header
            ModernMenuStyle.Label(card, new Vector2(width * 0.52f, 16), "Sandbox & Telemetry", ModernMenuStyle.MutedText, 0.62f);

            float leftX = 6f;
            float rightX = width * 0.52f;
            float bw = width * 0.45f;
            float rw = width * 0.46f;
            float bh = 11f;
            float y = 26f;
            float gap = 12.2f;

            // Left — menu launchers
            AddLabButton(leftX, y, bw, bh, "Chronicle & Contracts", OpenChronicle); y += gap;
            AddLabButton(leftX, y, bw * 0.62f, bh, "Bestiary", OpenBestiary);
            AddLabButton(leftX + bw * 0.64f, y, bw * 0.34f, bh, "Seed", SeedBestiary); y += gap;
            AddLabButton(leftX, y, bw, bh, "Rest / Wait", () => Post(DaggerfallUIMessages.dfuiOpenRestWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Spellbook", () => Post(DaggerfallUIMessages.dfuiOpenSpellBookWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Spellmaker", () => Post(DaggerfallUIMessages.dfuiOpenSpellMakerWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Inventory", () => Post(DaggerfallUIMessages.dfuiOpenInventoryWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Character Sheet", () => Post(DaggerfallUIMessages.dfuiOpenCharacterSheetWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Quest Journal", () => Post(DaggerfallUIMessages.dfuiOpenQuestJournalWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Save / Load", OpenSaveLoad); y += gap;
            AddLabButton(leftX, y, bw, bh, "World Map", () => Post(DaggerfallUIMessages.dfuiOpenTravelMapWindow)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Local / Dungeon Map", () => Post(DaggerfallUIMessages.dfuiOpenAutomap)); y += gap;
            AddLabButton(leftX, y, bw, bh, "Adventurer's Guide", () => uiManager.PushWindow(new AdventurersGuideWindow(uiManager))); y += gap;
            AddLabButton(leftX, y, bw * 0.32f, bh, "Potion", () => Post(DaggerfallUIMessages.dfuiOpenPotionMakerWindow));
            AddLabButton(leftX + bw * 0.34f, y, bw * 0.32f, bh, "Item", () => Post(DaggerfallUIMessages.dfuiOpenItemMakerWindow));
            AddLabButton(leftX + bw * 0.68f, y, bw * 0.3f, bh, "Bank", OpenBanking);

            // Right — sandbox & telemetry
            y = 26f;
            AddLabButton(rightX, y, rw, bh, "Spawn: Dungeon Entrance", () => TeleportDungeonEntrance()); y += gap;
            AddLabButton(rightX, y, rw, bh, "Spawn: Town (Daggerfall)", () => TeleportTown()); y += gap;
            AddLabButton(rightX, y, rw, bh, "Telemetry Logging: toggle", ToggleTelemetry); y += gap;
            AddLabButton(rightX, y, rw, bh, "On-Screen Input Pill: toggle", ToggleOverlay); y += gap;
            AddLabButton(rightX, y, rw, bh, "Drop Timestamp Marker", () =>
            {
                if (!PlaytestTelemetryLogger.IsRecording)
                {
                    SetStatus("Turn Telemetry Logging ON first.");
                    return;
                }
                PlaytestTelemetryLogger.DropMarker();
                SetStatus("Marker dropped at t=" + PlaytestTelemetryLogger.SessionElapsedSeconds.ToString("0.00"));
            }); y += gap;
            AddLabButton(rightX, y, rw, bh, "Copy / Share Log", ExportLog); y += gap;
            AddLabButton(rightX, y, rw, bh, "Upload Log to GitHub", UploadLog); y += gap;
            AddLabButton(rightX, y, rw * 0.58f, bh, "Paste GitHub Token", PasteToken);
            AddLabButton(rightX + rw * 0.6f, y, rw * 0.38f, bh, "Clear Token", ClearToken); y += gap + 2f;

            telemetryLabel = ModernMenuStyle.Label(card, new Vector2(rightX, y), string.Empty, ModernMenuStyle.BodyText, 0.55f);
            telemetryLabel.WrapText = true;
            telemetryLabel.WrapWords = true;
            telemetryLabel.MaxWidth = (int)rw;
            y += 18f;

            tokenLabel = ModernMenuStyle.Label(card, new Vector2(rightX, y), PlaytestGitHubUploader.MaskedTokenStatus, ModernMenuStyle.MutedText, 0.55f);
            y += 12f;

            statusLabel = ModernMenuStyle.Label(card, new Vector2(8, height - 14f), string.Empty, new Color(0.75f, 0.88f, 1f), 0.55f);
            statusLabel.WrapText = true;
            statusLabel.WrapWords = true;
            statusLabel.MaxWidth = (int)(width - 16);

            ModernMenuStyle.Label(card, new Vector2(8, height - 24f),
                ModernMenuStyle.GamepadPrompt("A Activate   B Close   D-Pad Navigate", "Tap any button  ·  ✕ Close"),
                ModernMenuStyle.MutedText, 0.5f);

            focusables.Clear();
            for (int i = 0; i < focusButtons.Count; i++)
                focusables.Add(focusButtons[i]);

            focusIndex = 0;
            gamepadFocusActive = false;
            navigator.Reset();
            ApplyFocusHighlight();
            RefreshTelemetryLabels();
        }

        void AddLabButton(float x, float y, float w, float h, string label, System.Action action)
        {
            Button b = ModernMenuStyle.MakeCompactButton(card, new Rect(x, y, w, h), label, 0.52f);
            b.UseFocus = true;
            b.HasFocusOutlineColor = ModernMenuStyle.FocusGold;
            b.LostFocusOutlineColor = ModernMenuStyle.Gold;
            int buttonIndex = focusButtons.Count;
            System.Action captured = action;
            b.OnMouseClick += (s, p) =>
            {
                focusIndex = buttonIndex;
                gamepadFocusActive = AndroidXboxGamepadAdapter.IsGamepadMode;
                ApplyFocusHighlight();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (captured != null)
                    captured();
                RefreshTelemetryLabels();
            };
            focusButtons.Add(b);
        }

        void WireButton(Button b, System.Action action)
        {
            int buttonIndex = focusButtons.Count;
            System.Action captured = action;
            b.OnMouseClick += (s, p) =>
            {
                focusIndex = buttonIndex;
                gamepadFocusActive = AndroidXboxGamepadAdapter.IsGamepadMode;
                ApplyFocusHighlight();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (captured != null)
                    captured();
            };
            focusButtons.Add(b);
        }

        public override void Update()
        {
            base.Update();
            HandleGamepadNavigation();
            RefreshTelemetryLabels();
        }

        void HandleGamepadNavigation()
        {
            if (focusButtons.Count == 0)
                return;

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                if (gamepadFocusActive)
                {
                    gamepadFocusActive = false;
                    ClearFocusHighlight();
                }
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                return;

            if (!gamepadFocusActive)
            {
                gamepadFocusActive = true;
                ApplyFocusHighlight();
                navigator.Reset();
            }

            GamepadMapInput.SuppressVirtualCursor();

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                || (InputManager.Instance != null && InputManager.Instance.GetBackButtonUp()))
            {
                ModernMenuStyle.ConsumeBAndBack();
                CloseWindow();
                return;
            }

            int dx, dy;
            if (navigator.TryGetNavigationStep(out dx, out dy))
            {
                int next = GamepadMenuNavigator.FindNextIndex(focusables, focusIndex, dx, dy, wrap: true);
                if (next != focusIndex)
                {
                    focusIndex = next;
                    ApplyFocusHighlight();
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                ModernMenuStyle.ConsumeA();
                if (focusIndex >= 0 && focusIndex < focusButtons.Count && focusButtons[focusIndex] != null)
                    focusButtons[focusIndex].TriggerMouseClick();
            }
        }

        void ApplyFocusHighlight()
        {
            for (int i = 0; i < focusButtons.Count; i++)
            {
                Button b = focusButtons[i];
                if (b == null)
                    continue;
                bool on = gamepadFocusActive && i == focusIndex;
                b.BackgroundColor = on
                    ? ModernMenuStyle.FocusFill
                    : new Color(0.12f, 0.14f, 0.18f, 0.95f);
                b.Outline.Color = on ? ModernMenuStyle.FocusGold : ModernMenuStyle.Gold;
            }
        }

        void ClearFocusHighlight()
        {
            for (int i = 0; i < focusButtons.Count; i++)
            {
                Button b = focusButtons[i];
                if (b == null)
                    continue;
                b.BackgroundColor = new Color(0.12f, 0.14f, 0.18f, 0.95f);
                b.Outline.Color = ModernMenuStyle.Gold;
            }
        }

        void RefreshTelemetryLabels()
        {
            if (telemetryLabel != null)
            {
                string onOff = PlaytestTelemetryLogger.IsRecording ? "ON" : "OFF";
                string pill = PlaytestTelemetryLogger.ShowOnScreenOverlay ? "ON" : "OFF";
                string file = PlaytestTelemetryLogger.CurrentLogFileName ?? "—";
                telemetryLabel.Text = string.Format(
                    "Log: {0}  ·  Pill: {1}\nEvents: {2}  ·  {3}",
                    onOff, pill, PlaytestTelemetryLogger.EventCount, file);
            }
            if (tokenLabel != null)
                tokenLabel.Text = PlaytestGitHubUploader.MaskedTokenStatus;
            if (statusLabel != null)
                statusLabel.Text = statusMessage ?? string.Empty;
        }

        void SetStatus(string msg)
        {
            statusMessage = msg ?? string.Empty;
            RefreshTelemetryLabels();
        }

        void Post(string message)
        {
            DaggerfallUI.PostMessage(message);
        }

        void OpenChronicle()
        {
            uiManager.PushWindow(new ModernChronicleWindow(uiManager));
        }

        void OpenBestiary()
        {
            uiManager.PushWindow(new ModernBestiaryWindow(uiManager));
        }

        void SeedBestiary()
        {
            // In-memory sample entries for ephemeral / lab testing
            // Prefer immunity / steel+ foes so BestiaryStore.IsBestiaryEligible accepts them
            MobileTypes[] samples =
            {
                MobileTypes.Ghost,
                MobileTypes.Wraith,
                MobileTypes.SkeletalWarrior,
                MobileTypes.Mummy,
                MobileTypes.FireAtronach,
                MobileTypes.Vampire,
                MobileTypes.Lich,
                MobileTypes.AncientLich,
                MobileTypes.Gargoyle,
                MobileTypes.Werewolf,
            };

            int seeded = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                try
                {
                    BestiaryStore.RecordKill(samples[i]);
                    if (i % 2 == 0)
                        BestiaryStore.MarkStudied(samples[i]);
                    seeded++;
                }
                catch { /* ignore ineligible */ }
            }
            SetStatus(string.Format("Seeded {0} sample bestiary entries (in-memory if ephemeral).", seeded));
        }

        void OpenSaveLoad()
        {
            uiManager.PushWindow(UIWindowFactory.GetInstanceWithArgs(
                UIWindowType.UnitySaveGame,
                new object[] { uiManager, DaggerfallUnitySaveGameWindow.Modes.SaveGame, this, false }));
        }

        void OpenBanking()
        {
            uiManager.PushWindow(UIWindowFactory.GetInstance(UIWindowType.Banking, uiManager, this));
        }

        void ToggleTelemetry()
        {
            PlaytestTelemetryLogger.ToggleRecording();
            if (PlaytestTelemetryLogger.IsRecording)
                PlaytestTelemetryLogger.ShowOnScreenOverlay = true;
            SetStatus(PlaytestTelemetryLogger.IsRecording
                ? "Telemetry Logging: ON — " + (PlaytestTelemetryLogger.CurrentLogFileName ?? string.Empty)
                : "Telemetry Logging: OFF");
        }

        void ToggleOverlay()
        {
            PlaytestTelemetryLogger.ShowOnScreenOverlay = !PlaytestTelemetryLogger.ShowOnScreenOverlay;
            SetStatus("On-Screen Input Pill: " + (PlaytestTelemetryLogger.ShowOnScreenOverlay ? "ON" : "OFF"));
        }

        void ExportLog()
        {
            PlaytestLogExporter.ExportResult result = PlaytestLogExporter.ExportLatest();
            SetStatus(result.Message);
        }

        void UploadLog()
        {
            if (DaggerfallUI.Instance == null)
            {
                SetStatus("Upload failed: UI host unavailable.");
                return;
            }
            SetStatus("Uploading...");
            PlaytestGitHubUploader.UploadLatest(DaggerfallUI.Instance, msg => SetStatus(msg));
        }

        void PasteToken()
        {
            string status;
            PlaytestGitHubUploader.SaveTokenFromClipboard(out status);
            SetStatus(status);
            RefreshTelemetryLabels();
        }

        void ClearToken()
        {
            PlaytestGitHubUploader.ClearToken();
            SetStatus("GitHub Token cleared.");
            RefreshTelemetryLabels();
        }

        void TeleportTown()
        {
            TeleportToLocation("Daggerfall", "Daggerfall", false);
        }

        void TeleportDungeonEntrance()
        {
            if (GameManager.Instance == null)
                return;
            TownRegionalDressing.ClearShowcaseArchetypeOverride();
            var host = new GameObject("PlaytestLabDungeonEntrance");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<LabTeleportRunner>().Begin(DungeonEntranceRoutine(host));
        }

        void TeleportToLocation(string regionName, string locationName, bool enterDungeonIfPresent)
        {
            if (GameManager.Instance == null || GameManager.Instance.StreamingWorld == null)
                return;

            DFLocation location;
            if (!DaggerfallUnity.Instance.ContentReader.GetLocation(regionName, locationName, out location)
                || !location.Loaded)
            {
                SetStatus(string.Format("Location not found: {0}/{1}", regionName, locationName));
                return;
            }

            EnsureExterior();
            DFPosition mapPixel = MapsFile.LongitudeLatitudeToMapPixel(
                location.MapTableData.Longitude, location.MapTableData.Latitude);
            StreamingWorld world = GameManager.Instance.StreamingWorld;
            GameManager.Instance.PlayerEnterExit.EnableExteriorParent();

            if (enterDungeonIfPresent && location.HasDungeon)
            {
                world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.None);
                GameManager.Instance.PlayerEnterExit.StartDungeonInterior(location);
            }
            else
            {
                world.TeleportToCoordinates(mapPixel.X, mapPixel.Y, StreamingWorld.RepositionMethods.RandomStartMarker);
            }

            if (GameManager.Instance.PlayerGPS != null)
                GameManager.Instance.PlayerGPS.DiscoverLocation(regionName, locationName);

            SetStatus("Teleported to " + locationName);
            CloseToHud();
        }

        IEnumerator DungeonEntranceRoutine(GameObject host)
        {
            TeleportToLocation("Daggerfall", "Privateer's Hold", false);
            yield return null;
            yield return null;
            // Nudge toward authentic gatehouse standing spot when dressing exists
            if (TownRegionalDressing.EnsureInstance() != null)
                SetStatus("Spawned at Privateer's Hold exterior entrance.");
            if (host != null)
                UnityEngine.Object.Destroy(host);
        }

        static void EnsureExterior()
        {
            var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee == null)
                return;
            if (pee.IsPlayerInsideDungeon || pee.IsPlayerInside)
            {
                pee.EnableExteriorParent();
                ExteriorAutomap.EnsureExteriorAutomapActive();
            }
        }

        void CloseToHud()
        {
            if (DaggerfallUI.Instance != null)
                DaggerfallUI.Instance.PopToHUD();
        }

        class LabTeleportRunner : MonoBehaviour
        {
            public void Begin(IEnumerator routine)
            {
                StartCoroutine(routine);
            }
        }
    }

    /// <summary>
    /// Starts an ephemeral Jacari Vincent playtest session from the title screen,
    /// then opens <see cref="PlaytestLabWindow"/> once gameplay HUD is ready.
    /// </summary>
    public static class PlaytestLabLauncher
    {
        public static bool OpenLabAfterSpawn { get; set; }

        public static void StartJacariPlaytestSession()
        {
            if (GameManager.Instance == null || GameManager.Instance.StartGameBehaviour == null)
            {
                DaggerfallUI.AddHUDText("Cannot start playtest session.");
                return;
            }

            ModernQuestStateStore.EnterEphemeralPreviewSession();
            OpenLabAfterSpawn = true;

            var start = GameManager.Instance.StartGameBehaviour;
            start.CharacterDocument = JacariVincentPreset.Build();
            start.StartMethod = StartGameBehaviour.StartMethods.NewCharacter;
        }

        public static void OpenLabWindow()
        {
            if (DaggerfallUI.UIManager == null)
                return;

            PlaytestTelemetryLogger.StartRecording(enableOverlay: true);
            PlaytestTelemetryLogger.ShowOnScreenOverlay = true;
            BoostStarterResources();
            DaggerfallUI.UIManager.PushWindow(new PlaytestLabWindow(DaggerfallUI.UIManager));
        }

        public static void OpenLabFromPauseOrHud()
        {
            if (DaggerfallUI.UIManager == null)
                return;
            if (!PlaytestTelemetryLogger.IsRecording && ModernQuestStateStore.IsEphemeralPreviewSession)
                PlaytestTelemetryLogger.StartRecording(enableOverlay: true);
            DaggerfallUI.UIManager.PushWindow(new PlaytestLabWindow(DaggerfallUI.UIManager));
        }

        static void BoostStarterResources()
        {
            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            if (pe == null)
                return;
            // Ensure banking / crafting menus have something to work with during lab tests
            if (pe.GoldPieces < 2500)
                pe.GoldPieces = 2500;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchForSpawn()
        {
            var go = new GameObject("PlaytestLabLauncher");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Watcher>();
        }

        class Watcher : MonoBehaviour
        {
            void Update()
            {
                if (!OpenLabAfterSpawn)
                    return;
                if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                    return;
                if (DaggerfallUI.UIManager == null || DaggerfallUI.UIManager.TopWindow == null)
                    return;
                if (!(DaggerfallUI.UIManager.TopWindow is DaggerfallHUD))
                    return;

                OpenLabAfterSpawn = false;
                OpenLabWindow();
            }
        }
    }
}

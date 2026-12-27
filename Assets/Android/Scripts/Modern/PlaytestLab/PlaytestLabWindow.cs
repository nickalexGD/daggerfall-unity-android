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
        readonly List<int> focusCol = new List<int>();
        readonly List<int> focusRow = new List<int>();
        readonly List<int> focusSub = new List<int>();
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        int focusIndex;
        int lastNavColumn;
        bool gamepadFocusActive;
        string statusMessage = string.Empty;
        string lastTelemetryText;
        string lastTokenText;
        string lastStatusText;

        Panel controllerLegendBar;
        Panel controllerLegendAccent;
        TextLabel controllerLegendLabel;
        bool controllerLegendAdded;
        static readonly Color ControllerLegendBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color ControllerLegendGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color ControllerLegendText = new Color(0.95f, 0.92f, 0.78f, 1f);

        public PlaytestLabWindow(IUserInterfaceManager uiManager)
            : base(uiManager)
        {
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 318f : 312f;
            float height = 198f;
            const float footerTop = 182f;

            card = ModernMenuStyle.MakeCard(new Vector2(width, height));
            NativePanel.Components.Add(card);

            focusButtons.Clear();
            focusables.Clear();
            focusCol.Clear();
            focusRow.Clear();
            focusSub.Clear();

            titleLabel = ModernMenuStyle.Label(card, new Vector2(8, 2), "Playtest Lab", ModernMenuStyle.GoldSoft, 0.95f);
            Button closeBtn = ModernMenuStyle.MakeCompactButton(card, new Rect(width - 54f, 2f, 50f, 13f), "X Close", 0.72f);
            closeBtn.BackgroundColor = new Color(0.22f, 0.1f, 0.1f, 0.95f);
            WireButton(closeBtn, CloseWindow, 0, -1, 0);

            ModernMenuStyle.Label(card, new Vector2(8, 15), "Instant Menu Launchers", ModernMenuStyle.MutedText, 0.72f);
            ModernMenuStyle.Label(card, new Vector2(width * 0.52f, 15), "Sandbox & Telemetry", ModernMenuStyle.MutedText, 0.72f);

            float leftX = 6f;
            float rightX = width * 0.52f;
            float bw = width * 0.45f;
            float rw = width * 0.46f;
            float bh = 11.4f;
            float y = 26f;
            float gap = 12.0f;
            int row = 0;

            AddLabButton(leftX, y, bw, bh, "Chronicle & Contracts", OpenChronicle, 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw * 0.62f, bh, "Bestiary", OpenBestiary, 0, row, 0);
            AddLabButton(leftX + bw * 0.64f, y, bw * 0.34f, bh, "Seed", SeedBestiary, 0, row, 1); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Rest / Wait", () => Post(DaggerfallUIMessages.dfuiOpenRestWindow), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Spellbook", () => Post(DaggerfallUIMessages.dfuiOpenSpellBookWindow), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Spellmaker", () => Post(DaggerfallUIMessages.dfuiOpenSpellMakerWindow), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Inventory", () => Post(DaggerfallUIMessages.dfuiOpenInventoryWindow), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Character Sheet", () => Post(DaggerfallUIMessages.dfuiOpenCharacterSheetWindow), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Quest Journal", () => Post(DaggerfallUIMessages.dfuiOpenQuestJournalWindow), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Save / Load", OpenSaveLoad, 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "World Map", OpenWorldMap, 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Local / Dungeon Map", () => Post(DaggerfallUIMessages.dfuiOpenAutomap), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw, bh, "Adventurer's Guide", () => uiManager.PushWindow(new AdventurersGuideWindow(uiManager)), 0, row, 0); y += gap; row++;
            AddLabButton(leftX, y, bw * 0.32f, bh, "Potion", () => Post(DaggerfallUIMessages.dfuiOpenPotionMakerWindow), 0, row, 0);
            AddLabButton(leftX + bw * 0.34f, y, bw * 0.32f, bh, "Item", () => Post(DaggerfallUIMessages.dfuiOpenItemMakerWindow), 0, row, 1);
            AddLabButton(leftX + bw * 0.68f, y, bw * 0.3f, bh, "Bank", OpenBanking, 0, row, 2);

            y = 26f;
            row = 0;
            AddLabButton(rightX, y, rw, bh, "Spawn: Dungeon Entrance", () => TeleportDungeonEntrance(), 1, row, 0); y += gap; row++;
            AddLabButton(rightX, y, rw, bh, "Spawn: Town (Daggerfall)", () => TeleportTown(), 1, row, 0); y += gap; row++;
            AddLabButton(rightX, y, rw, bh, "Telemetry Logging: toggle", ToggleTelemetry, 1, row, 0); y += gap; row++;
            AddLabButton(rightX, y, rw, bh, "On-Screen Input Pill: toggle", ToggleOverlay, 1, row, 0); y += gap; row++;
            AddLabButton(rightX, y, rw, bh, "Drop Timestamp Marker", () =>
            {
                if (!PlaytestTelemetryLogger.IsRecording)
                {
                    SetStatus("Turn Telemetry Logging ON first.");
                    return;
                }
                PlaytestTelemetryLogger.DropMarker();
                SetStatus("Marker dropped at t=" + PlaytestTelemetryLogger.SessionElapsedSeconds.ToString("0.00"));
            }, 1, row, 0); y += gap; row++;
            AddLabButton(rightX, y, rw, bh, "Copy / Share Log", ExportLog, 1, row, 0); y += gap; row++;
            // Slightly taller tap target for the primary upload action.
            AddLabButton(rightX, y, rw, bh + 2.2f, "Upload Log to GitHub", UploadLog, 1, row, 0); y += gap + 2.2f; row++;
            AddLabButton(rightX, y, rw * 0.58f, bh, "Paste GitHub Token", PasteToken, 1, row, 0);
            AddLabButton(rightX + rw * 0.6f, y, rw * 0.38f, bh, "Clear Token", ClearToken, 1, row, 1);
            y += gap + 2f;

            telemetryLabel = ModernMenuStyle.Label(card, new Vector2(rightX, y), string.Empty, ModernMenuStyle.BodyText, 0.70f);
            telemetryLabel.WrapText = true;
            telemetryLabel.WrapWords = true;
            telemetryLabel.MaxWidth = (int)rw;
            y += 22f;

            tokenLabel = ModernMenuStyle.Label(card, new Vector2(rightX, y), PlaytestGitHubUploader.MaskedTokenStatus, ModernMenuStyle.MutedText, 0.70f);

            // Compact in-card status strip (controller legend lives on ParentPanel letterbox).
            Panel footer = new Panel
            {
                Position = new Vector2(4, footerTop),
                Size = new Vector2(width - 8f, height - footerTop - 2f),
                BackgroundColor = new Color(0.05f, 0.06f, 0.09f, 0.92f)
            };
            card.Components.Add(footer);

            statusLabel = ModernMenuStyle.Label(footer, new Vector2(4, 3), string.Empty, new Color(0.75f, 0.88f, 1f), 0.70f);
            statusLabel.WrapText = true;
            statusLabel.WrapWords = true;
            statusLabel.MaxWidth = (int)(width - 16);

            // Surface last auto-upload result on open when no local status yet.
            if (string.IsNullOrEmpty(statusMessage)
                && !string.IsNullOrEmpty(PlaytestGitHubUploader.LastAutoUploadStatus))
                statusMessage = PlaytestGitHubUploader.LastAutoUploadStatus;

            EnsureControllerLegend();

            focusables.Clear();
            for (int i = 0; i < focusButtons.Count; i++)
                focusables.Add(focusButtons[i]);

            focusIndex = 1;
            lastNavColumn = 0;
            gamepadFocusActive = false;
            navigator.Reset();
            ApplyFocusHighlight();
            RefreshTelemetryLabels();
        }

        void AddLabButton(float x, float y, float w, float h, string label, System.Action action, int col, int row, int sub)
        {
            Button b = ModernMenuStyle.MakeCompactButton(card, new Rect(x, y, w, h), label, 0.74f);
            b.UseFocus = true;
            b.HasFocusOutlineColor = ModernMenuStyle.FocusGold;
            b.LostFocusOutlineColor = ModernMenuStyle.Gold;
            int buttonIndex = focusButtons.Count;
            System.Action captured = action;
            b.OnMouseClick += (s, p) =>
            {
                focusIndex = buttonIndex;
                if (col >= 0)
                    lastNavColumn = col;
                gamepadFocusActive = AndroidXboxGamepadAdapter.IsGamepadMode;
                ApplyFocusHighlight();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                if (captured != null)
                    captured();
                RefreshTelemetryLabels();
            };
            focusButtons.Add(b);
            focusCol.Add(col);
            focusRow.Add(row);
            focusSub.Add(sub);
        }

        void WireButton(Button b, System.Action action, int col, int row, int sub)
        {
            int buttonIndex = focusButtons.Count;
            System.Action captured = action;
            b.UseFocus = true;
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
            focusCol.Add(col);
            focusRow.Add(row);
            focusSub.Add(sub);
        }

        public override void Update()
        {
            base.Update();
            HandleGamepadNavigation();
            EnsureControllerLegend();
            ApplyControllerLegendLayout();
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
                int next = MoveLabFocus(dx, dy);
                if (next != focusIndex)
                {
                    focusIndex = next;
                    if (focusIndex >= 0 && focusIndex < focusCol.Count && focusCol[focusIndex] >= 0)
                        lastNavColumn = focusCol[focusIndex];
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

        int MoveLabFocus(int dx, int dy)
        {
            if (focusButtons.Count == 0)
                return focusIndex;
            if (focusIndex < 0 || focusIndex >= focusButtons.Count)
                focusIndex = 0;

            int col = focusCol[focusIndex];
            int row = focusRow[focusIndex];
            int sub = focusSub[focusIndex];

            if (row < 0)
            {
                if (dy > 0)
                    return FindSlot(lastNavColumn, 0, 0);
                return focusIndex;
            }

            if (dy != 0)
            {
                int nextRow = row + dy;
                int maxRow = MaxRowInColumn(col);
                if (nextRow < 0)
                    return 0; // Close
                if (nextRow > maxRow)
                    return focusIndex;
                int found = FindSlot(col, nextRow, 0);
                return found >= 0 ? found : focusIndex;
            }

            if (dx != 0)
            {
                int sameRow = FindSlot(col, row, sub + dx);
                if (sameRow >= 0)
                    return sameRow;

                int other = col == 0 ? 1 : 0;
                int targetRow = row;
                int otherMax = MaxRowInColumn(other);
                if (otherMax < 0)
                    return focusIndex;
                if (targetRow > otherMax)
                    targetRow = otherMax;
                int match = FindSlot(other, targetRow, 0);
                return match >= 0 ? match : focusIndex;
            }

            return focusIndex;
        }

        int FindSlot(int col, int row, int sub)
        {
            for (int i = 0; i < focusButtons.Count; i++)
            {
                if (focusCol[i] == col && focusRow[i] == row && focusSub[i] == sub)
                    return i;
            }
            return -1;
        }

        int MaxRowInColumn(int col)
        {
            int max = -1;
            for (int i = 0; i < focusRow.Count; i++)
            {
                if (focusCol[i] == col && focusRow[i] > max)
                    max = focusRow[i];
            }
            return max;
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

            if (gamepadFocusActive && focusIndex >= 0 && focusIndex < focusButtons.Count && focusButtons[focusIndex] != null)
                SetFocus(focusButtons[focusIndex]);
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
                string file = PlaytestTelemetryLogger.CurrentLogFileName ?? "-";
                string telemetry = string.Format(
                    "Log: {0}  |  Pill: {1}\nEvents: {2}  |  {3}",
                    onOff, pill, PlaytestTelemetryLogger.EventCount, file);
                if (!string.Equals(telemetry, lastTelemetryText, System.StringComparison.Ordinal))
                {
                    lastTelemetryText = telemetry;
                    telemetryLabel.Text = telemetry;
                }
            }
            if (tokenLabel != null)
            {
                string token = PlaytestGitHubUploader.MaskedTokenStatus;
                if (!string.Equals(token, lastTokenText, System.StringComparison.Ordinal))
                {
                    lastTokenText = token;
                    tokenLabel.Text = token;
                }
            }
            if (statusLabel != null)
            {
                string status = statusMessage ?? string.Empty;
                if (string.IsNullOrEmpty(status)
                    && !string.IsNullOrEmpty(PlaytestGitHubUploader.LastAutoUploadStatus))
                    status = PlaytestGitHubUploader.LastAutoUploadStatus;
                if (!string.Equals(status, lastStatusText, System.StringComparison.Ordinal))
                {
                    lastStatusText = status;
                    statusLabel.Text = status;
                }
            }
        }

        void SetStatus(string msg)
        {
            statusMessage = msg ?? string.Empty;
            RefreshTelemetryLabels();
            // Mirror upload/status lines into the fixed bottom-left toast stack (no upward drift).
            if (!string.IsNullOrEmpty(msg)
                && (msg.IndexOf("[OK]", System.StringComparison.Ordinal) >= 0
                    || msg.StartsWith("Uploaded", System.StringComparison.Ordinal)
                    || msg.StartsWith("Auto-uploaded", System.StringComparison.Ordinal)
                    || msg.StartsWith("Upload", System.StringComparison.Ordinal)))
            {
                PlaytestStatusToast.Show(msg);
            }
        }

        void EnsureControllerLegend()
        {
            bool show = GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);

            if (!show)
            {
                if (controllerLegendBar != null)
                    controllerLegendBar.Enabled = false;
                return;
            }

            if (!controllerLegendAdded)
            {
                controllerLegendBar = new Panel
                {
                    BackgroundColor = ControllerLegendBg,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None,
                    Enabled = false
                };
                controllerLegendAccent = new Panel
                {
                    BackgroundColor = ControllerLegendGold,
                    HorizontalAlignment = HorizontalAlignment.None,
                    VerticalAlignment = VerticalAlignment.None
                };
                controllerLegendBar.Components.Add(controllerLegendAccent);
                controllerLegendLabel = new TextLabel
                {
                    TextColor = ControllerLegendText,
                    ShadowColor = Color.clear,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Middle,
                    Position = Vector2.zero,
                    Text = "A Activate   B Close   D-Pad Navigate"
                };
                controllerLegendBar.Components.Add(controllerLegendLabel);
                ParentPanel.Components.Add(controllerLegendBar);
                controllerLegendAdded = true;
            }
        }

        void ApplyControllerLegendLayout()
        {
            if (controllerLegendBar == null || controllerLegendLabel == null || ParentPanel == null)
                return;

            bool gamepad = GamepadMapInput.IsActive
                || (AndroidXboxGamepadAdapter.IsGamepadMode && !AndroidXboxGamepadAdapter.HasRecentTouchActivity);
            if (!gamepad)
            {
                controllerLegendBar.Enabled = false;
                return;
            }

            float letterboxBelow = 0f;
            Rect parentR = ParentPanel.Rectangle;
            Rect nativeR = parentR;
            if (NativePanel != null)
            {
                _ = NativePanel.Rectangle;
                nativeR = NativePanel.Rectangle;
                letterboxBelow = Mathf.Max(0f, parentR.yMax - nativeR.yMax);
            }

            const float minBottomLetterbox = 18f;
            float parentW = ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;
            float parentH = ParentPanel.Size.y;
            if (parentH < 8f)
                parentH = parentR.height;

            float barY;
            float barH;
            if (letterboxBelow >= minBottomLetterbox)
            {
                barY = nativeR.yMax - parentR.yMin;
                barH = letterboxBelow;
            }
            else
            {
                // Compact opaque strip inside the bottom edge when letterbox is tiny.
                barH = Mathf.Clamp(parentH * 0.09f, 14f, 22f);
                barY = parentH - barH;
            }

            Vector2 nativeScale = Vector2.one;
            if (NativePanel != null)
                nativeScale = NativePanel.LocalScale;
            float sx = Mathf.Max(1f, nativeScale.x);
            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);

            controllerLegendBar.Enabled = true;
            controllerLegendBar.BackgroundColor = ControllerLegendBg;
            controllerLegendBar.HorizontalAlignment = HorizontalAlignment.None;
            controllerLegendBar.VerticalAlignment = VerticalAlignment.None;
            controllerLegendBar.Position = new Vector2(0f, barY);
            controllerLegendBar.Size = new Vector2(parentW, barH);

            if (controllerLegendAccent != null)
            {
                controllerLegendAccent.Position = new Vector2(0f, 0f);
                controllerLegendAccent.Size = new Vector2(parentW, accentH);
                controllerLegendAccent.BackgroundColor = ControllerLegendGold;
            }

            const string promptText = "A Activate   B Close   D-Pad Navigate";
            float maxScaleForHeight = Mathf.Max(1.0f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.62f * sx, 1.0f, Mathf.Min(4.2f, maxScaleForHeight));
            controllerLegendLabel.TextColor = ControllerLegendText;
            controllerLegendLabel.TextScale = textScale;
            controllerLegendLabel.Text = promptText;
            controllerLegendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            controllerLegendLabel.VerticalAlignment = VerticalAlignment.Middle;
            controllerLegendLabel.Position = new Vector2(0f, accentH * 0.5f);
        }

        void Post(string message)
        {
            DaggerfallUI.PostMessage(message);
        }

        void OpenWorldMap()
        {
            if (GameManager.Instance != null && GameManager.Instance.IsPlayerInside)
            {
                SetStatus("World Map is unavailable indoors or in a dungeon. Exit to the exterior first.");
                return;
            }

            CloseToHud();
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenTravelMapWindow);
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
            // In-memory sample entries spanning Early → Vitals → Lethality → Studied → Mastered.
            MobileTypes[] samples =
            {
                MobileTypes.Rat,
                MobileTypes.Imp,
                MobileTypes.Ghost,
                MobileTypes.Wraith,
                MobileTypes.SkeletalWarrior,
                MobileTypes.Mummy,
                MobileTypes.FireAtronach,
                MobileTypes.Vampire,
                MobileTypes.Lich,
                MobileTypes.Werewolf,
            };

            int seeded = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                try
                {
                    // Seed graduated progress without exposing kill counters in the UI.
                    int killTarget = 1;
                    if (i >= 8) killTarget = BestiaryStore.KillsToMaster;
                    else if (i >= 6) killTarget = BestiaryStore.KillsToStudy;
                    else if (i >= 4) killTarget = BestiaryStore.KillsToTier2;
                    else if (i >= 2) killTarget = BestiaryStore.KillsToTier1;

                    for (int k = 0; k < killTarget; k++)
                        BestiaryStore.RecordKill(samples[i]);
                    if (i >= 6)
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
                ? "Telemetry Logging: ON - " + (PlaytestTelemetryLogger.CurrentLogFileName ?? string.Empty)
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

        /// <summary>
        /// One-shot: skip Privateer's Hold wake-up scroll (quest _BRISIEN say 1025)
        /// so Watcher can open Playtest Lab as soon as the HUD is ready.
        /// Set only by <see cref="StartJacariPlaytestSession"/>; normal New Game untouched.
        /// </summary>
        public static bool SuppressPrivateersHoldIntroOnce { get; set; }

        public static void StartJacariPlaytestSession()
        {
            if (GameManager.Instance == null || GameManager.Instance.StartGameBehaviour == null)
            {
                DaggerfallUI.AddHUDText("Cannot start playtest session.");
                return;
            }

            ModernQuestStateStore.EnterEphemeralPreviewSession();
            OpenLabAfterSpawn = true;
            SuppressPrivateersHoldIntroOnce = true;

            var start = GameManager.Instance.StartGameBehaviour;
            start.CharacterDocument = JacariVincentPreset.Build();
            start.StartMethod = StartGameBehaviour.StartMethods.NewCharacter;
        }

        public static void OpenLabWindow()
        {
            if (DaggerfallUI.UIManager == null)
                return;

            PlaytestTelemetryLogger.EnsureInstance();
            if (!PlaytestTelemetryLogger.IsRecording)
                PlaytestTelemetryLogger.StartRecording(enableOverlay: true);
            PlaytestTelemetryLogger.ShowOnScreenOverlay = true;
            BoostStarterResources();
            DaggerfallUI.UIManager.PushWindow(new PlaytestLabWindow(DaggerfallUI.UIManager));
        }

        public static void OpenLabFromPauseOrHud()
        {
            if (DaggerfallUI.UIManager == null)
                return;
            PlaytestTelemetryLogger.EnsureInstance();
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
                // Do not clear SuppressPrivateersHoldIntroOnce here - quest tick may run after
                // this frame; ShowMessagePopup consumes it when say 1025 fires.
                OpenLabWindow();
            }
        }
    }
}

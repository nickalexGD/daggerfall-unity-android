// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Questing;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Cursor-free gamepad focus navigation for DaggerfallUI popup / menu windows.
    /// Hooks TopWindow each frame — no per-window Update wiring required for basic A/B/D-Pad.
    /// Inventory keeps its dedicated InventoryGamepadNav; exterior automap uses ModernTownMapController.
    /// </summary>
    public class UniversalMenuGamepadNav : MonoBehaviour
    {
        public static UniversalMenuGamepadNav Instance { get; private set; }
        public static bool SuppressVirtualCursor { get; private set; }

        /// <summary>Focused control label for playtest telemetry (empty when none).</summary>
        public static string FocusedLabel
        {
            get
            {
                if (Instance == null || Instance.focused == null)
                    return string.Empty;
                Button btn = Instance.focused as Button;
                if (btn != null && btn.Label != null)
                    return btn.Label.Text ?? string.Empty;
                TextLabel tl = Instance.focused as TextLabel;
                if (tl != null)
                    return tl.Text ?? string.Empty;
                ListBox lb = Instance.focused as ListBox;
                if (lb != null)
                    return "ListBox:" + lb.SelectedIndex;
                return Instance.focused.Name ?? string.Empty;
            }
        }

        public static string FocusedTypeName
        {
            get
            {
                return Instance != null && Instance.focused != null
                    ? Instance.focused.GetType().Name
                    : string.Empty;
            }
        }

        public static int FocusedIndex
        {
            get
            {
                if (Instance == null || Instance.focused == null)
                    return -1;
                return Instance.focusables.IndexOf(Instance.focused);
            }
        }

        static readonly Color FocusGold = new Color(1f, 0.82f, 0.28f, 0.95f);
        static readonly Color FocusGoldDim = new Color(0.85f, 0.65f, 0.15f, 0.55f);
        static readonly Color LegendBg = new Color(0.07f, 0.07f, 0.09f, 1.0f);
        static readonly Color LegendGold = new Color(0.85f, 0.68f, 0.25f, 0.85f);
        static readonly Color LegendText = new Color(0.92f, 0.9f, 0.78f, 1f);

        const float TriggerEdge = 0.45f;
        const float MinControlArea = 24f; // skip decorative micro panels

        readonly List<BaseScreenComponent> focusables = new List<BaseScreenComponent>(64);
        readonly GamepadMenuNavigator navigator = new GamepadMenuNavigator();
        BaseScreenComponent focused;
        Panel focusRing;
        Panel legendBar;
        Panel legendAccent;
        TextLabel legendLabel;
        IUserInterfaceWindow boundWindow;
        readonly Dictionary<IUserInterfaceWindow, BaseScreenComponent> rememberedFocus = new Dictionary<IUserInterfaceWindow, BaseScreenComponent>();
        bool prevLeftTrigger;
        bool prevRightTrigger;
        bool prevRightStickActive;
        Color savedOutlineColor;
        bool savedOutlineEnabled;
        bool savedUseFocus;
        Panel outlinedPanel;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            ClearFocusVisuals();
            SuppressVirtualCursor = false;
        }

        void Update()
        {
            // Keep SuppressVirtualCursor sticky for the whole time we own a window so ListBox /
            // BaseScreenComponent (which may Update before this MonoBehaviour) do not also
            // consume the same D-Pad / A edges. Only clear when we actually release.

            if (DaggerfallUI.UIManager == null)
            {
                ReleaseWindow();
                TearDownOverlay();
                return;
            }

            IUserInterfaceWindow top = DaggerfallUI.UIManager.TopWindow;
            if (!ShouldHandle(top))
            {
                ReleaseWindow();
                return;
            }

            // Touch mode owns menus via direct taps — never fight focus highlight / A-confirm
            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                ReleaseWindow();
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
            {
                ReleaseWindow();
                return;
            }

            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            bool rightStickActive = rightStick.sqrMagnitude > 0.35f * 0.35f;
            if (rightStickActive && !prevRightStickActive)
            {
                // Player intentionally moved stick-cursor — yield
                ReleaseWindow();
                prevRightStickActive = rightStickActive;
                return;
            }
            prevRightStickActive = rightStickActive;

            UserInterfaceWindow window = top as UserInterfaceWindow;
            if (window == null)
            {
                ReleaseWindow();
                return;
            }

            if (boundWindow != top)
                BindWindow(window);

            SuppressVirtualCursor = true;
            GamepadMapInput.SuppressVirtualCursor();

            RebuildFocusables(window);
            EnsureOverlay(window);
            EnsureValidFocus();
            HandleNavigation(window);
            HandleActions(window);
            UpdateFocusVisuals(window);
            UpdateLegend();
        }

        static bool ShouldHandle(IUserInterfaceWindow top)
        {
            if (top == null)
                return false;
            if (top is DaggerfallHUD)
                return false;
            // Dedicated navigators
            if (top is DaggerfallInventoryWindow)
                return false;
            // Name-entry owns A/Start confirm, Y keyboard, B cancel (Wave 1)
            if (top is DaggerfallInputMessageBox)
                return false;
            if (top is DaggerfallExteriorAutomapWindow)
                return false;
            if (top is DaggerfallTravelMapWindow)
                return false;
            if (top is DaggerfallTalkWindow)
                return false;
            // Custom quest / dialogue windows own their own A/B / D-Pad handlers
            if (top is ModernChronicleWindow)
                return false;
            if (top is ModernBranchingChoiceWindow)
                return false;
            if (top is ModernDiscoveryOfferWindow)
                return false;
            if (top is DragonParleyChoiceWindow)
                return false;
            if (top is ModernContractBoardWindow)
                return false;
            // Modern Android menu overlays own their own A/B / D-Pad handlers
            ModernSpellbookOverlay spellbook = top as ModernSpellbookOverlay;
            if (spellbook != null && !spellbook.IsUsingClassicFallback)
                return false;
            if (top is ModernSpellmakerOverlay)
                return false;
            if (top is ModernRestWaitOverlay)
                return false;
            ModernCharacterStatusWindow characterStatus = top as ModernCharacterStatusWindow;
            if (characterStatus != null && !characterStatus.IsUsingClassicFallback)
                return false;
            if (top is ModernSaveLoadOverlay)
                return false;
            // Craft / Read overlays own their own A/B / D-Pad handlers
            if (top is ModernItemMakerOverlay)
                return false;
            if (top is ModernPotionMakerOverlay)
                return false;
            if (top is ModernBookReaderOverlay)
                return false;
            if (top is ModernBankingOverlay)
                return false;
            // Bestiary overlays own their own A/B / D-Pad / LB-RB handlers
            if (top is ModernBestiaryWindow)
                return false;
            if (top is BestiaryScholarOverlay)
                return false;
            // Visual Showcase / Playtest Lab / Adventurer's Guide own their own navigators
            if (top is VisualShowcaseWindow)
                return false;
            if (top is PlaytestLabWindow)
                return false;
            if (top is AdventurersGuideWindow)
                return false;
            // Title / wizard screens still benefit from focus nav
            if (top is DaggerfallBaseWindow || top is DaggerfallPopupWindow)
                return true;
            return top is UserInterfaceWindow;
        }

        void BindWindow(UserInterfaceWindow window)
        {
            ReleaseWindow();
            boundWindow = window;
            focused = null;
            BaseScreenComponent remembered;
            if (window != null && rememberedFocus.TryGetValue(window, out remembered))
                focused = remembered;
            navigator.Reset();
            prevLeftTrigger = prevRightTrigger = false;
        }

        void ReleaseWindow()
        {
            if (boundWindow != null && focused != null)
                rememberedFocus[boundWindow] = focused;

            ClearFocusVisuals();
            TearDownOverlay();
            boundWindow = null;
            focused = null;
            focusables.Clear();
            SuppressVirtualCursor = false;
        }

        /// <summary>Restore the last focused pause/menu control after returning from a child window.</summary>
        public void RestoreRememberedFocus(IUserInterfaceWindow window)
        {
            if (window == null)
                return;

            BaseScreenComponent remembered;
            if (!rememberedFocus.TryGetValue(window, out remembered) || remembered == null)
                return;

            focused = remembered;
            UserInterfaceWindow uiWindow = window as UserInterfaceWindow;
            if (uiWindow != null)
            {
                RebuildFocusables(uiWindow);
                EnsureValidFocus();
                if (focused != null)
                    uiWindow.SetFocus(focused);
            }
        }

        void RebuildFocusables(UserInterfaceWindow window)
        {
            focusables.Clear();
            CollectInteractive(window.ParentPanel, focusables);

            // Prefer NativePanel children when present (cleaner spatial set)
            DaggerfallBaseWindow baseWin = window as DaggerfallBaseWindow;
            if (baseWin != null && baseWin.NativePanel != null)
            {
                var nativeOnly = new List<BaseScreenComponent>(32);
                CollectInteractive(baseWin.NativePanel, nativeOnly);
                if (nativeOnly.Count > 0)
                {
                    focusables.Clear();
                    focusables.AddRange(nativeOnly);
                }
            }
        }

        static void CollectInteractive(BaseScreenComponent root, List<BaseScreenComponent> dst)
        {
            if (root == null || !root.Enabled)
                return;

            Panel panel = root as Panel;
            if (panel != null)
            {
                for (int i = 0; i < panel.Components.Count; i++)
                    CollectInteractive(panel.Components[i], dst);
            }

            if (!IsInteractive(root))
                return;
            if (root.Size.x * root.Size.y < MinControlArea && !(root is Checkbox))
                return;
            // Skip pure layout shells that are huge and have no click semantics
            if (root is Panel && !(root is Button) && !(root is Checkbox))
                return;

            dst.Add(root);
        }

        static bool IsInteractive(BaseScreenComponent c)
        {
            if (c == null || !c.Enabled)
                return false;
            if (c is Button)
                return true;
            if (c is Checkbox)
                return true;
            if (c is ListBox)
                return true;
            if (c is HorizontalSlider)
                return true;
            return false;
        }

        void EnsureValidFocus()
        {
            if (focused != null && focusables.Contains(focused) && focused.Enabled)
                return;

            focused = null;
            for (int i = 0; i < focusables.Count; i++)
            {
                if (focusables[i] != null && focusables[i].Enabled)
                {
                    focused = focusables[i];
                    break;
                }
            }
        }

        void HandleNavigation(UserInterfaceWindow window)
        {
            int dx, dy;
            if (!navigator.TryGetNavigationStep(out dx, out dy))
                return;

            DaggerfallQuestJournalWindow journal = window as DaggerfallQuestJournalWindow;
            if (journal != null)
            {
                if (dy != 0)
                    journal.ModernMoveFocus(dy);
                return;
            }

            // ListBox owns vertical when focused
            ListBox list = focused as ListBox;
            if (list != null && dy != 0 && dx == 0)
            {
                if (dy < 0) list.SelectPrevious();
                else list.SelectNext();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            BaseScreenComponent next;
            if (window is DaggerfallPauseOptionsWindow)
                next = FindPauseNext(focusables, focused, dx, dy);
            else if (window is DaggerfallStartWindow)
            {
                // Main menu is a vertical stack — Left/Right must not jump Up/Down.
                // Only allow horizontal moves when a true same-row neighbor exists.
                if (dx != 0 && dy == 0)
                    next = FindStartHorizontal(focusables, focused, dx);
                else if (dy != 0)
                    next = FindPauseNext(focusables, focused, 0, dy);
                else
                    next = null;
            }
            else
                next = GamepadMenuNavigator.FindNext(focusables, focused, dx, dy, wrap: false);
            if (next == null)
                return;

            focused = next;
            window.SetFocus(focused);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        /// <summary>
        /// Start-menu Left/Right: only move when a neighbor shares the same row.
        /// Prevents D-pad Left/Right from selecting the next vertical button.
        /// </summary>
        static BaseScreenComponent FindStartHorizontal(List<BaseScreenComponent> list, BaseScreenComponent current, int dx)
        {
            if (list == null || current == null || dx == 0)
                return null;

            Vector2 origin = GamepadMenuNavigator.GetCenter(current);
            float rowSlop = Mathf.Max(10f, current.Size.y * 0.85f);
            BaseScreenComponent best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < list.Count; i++)
            {
                BaseScreenComponent c = list[i];
                if (c == null || c == current || !c.Enabled)
                    continue;
                Vector2 center = GamepadMenuNavigator.GetCenter(c);
                float ddx = center.x - origin.x;
                float ddy = center.y - origin.y;
                if (Mathf.Abs(ddy) > rowSlop)
                    continue;
                if (dx > 0 && ddx <= 2f)
                    continue;
                if (dx < 0 && ddx >= -2f)
                    continue;
                float score = Mathf.Abs(ddx) + Mathf.Abs(ddy) * 0.35f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        /// <summary>
        /// Pause-menu D-pad: stay on the current row for Left/Right so Right never
        /// jumps to the bottom tools. Up/Down prefers the same column.
        /// </summary>
        static BaseScreenComponent FindPauseNext(List<BaseScreenComponent> list, BaseScreenComponent current, int dx, int dy)
        {
            if (list == null || current == null || (dx == 0 && dy == 0))
                return null;

            Vector2 origin = GamepadMenuNavigator.GetCenter(current);
            BaseScreenComponent best = null;
            float bestScore = float.MaxValue;
            float rowSlop = Mathf.Max(10f, current.Size.y * 0.85f);
            float colSlop = Mathf.Max(28f, current.Size.x * 0.7f);

            for (int i = 0; i < list.Count; i++)
            {
                BaseScreenComponent candidate = list[i];
                if (candidate == null || candidate == current || !candidate.Enabled)
                    continue;

                Vector2 c = GamepadMenuNavigator.GetCenter(candidate);
                Vector2 delta = c - origin;

                if (dx != 0)
                {
                    if (delta.x * dx <= 1f)
                        continue;
                    if (Mathf.Abs(delta.y) > rowSlop)
                        continue;
                    float score = Mathf.Abs(delta.x) + Mathf.Abs(delta.y) * 2.5f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
                else
                {
                    if (delta.y * dy <= 1f)
                        continue;
                    float lateral = Mathf.Abs(delta.x);
                    float score = Mathf.Abs(delta.y) + lateral * 1.4f;
                    if (lateral <= colSlop)
                        score -= 36f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
            }

            return best;
        }

        void HandleActions(UserInterfaceWindow window)
        {
            // LB / RB — tabs / pages / journal category
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                if (TryCycleTabs(window, -1))
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                if (TryCycleTabs(window, 1))
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            // LT / RT — sliders or list/page scroll
            bool lt = AndroidXboxGamepadAdapter.LeftTrigger >= TriggerEdge;
            bool rt = AndroidXboxGamepadAdapter.RightTrigger >= TriggerEdge;
            DaggerfallQuestJournalWindow journalPage = window as DaggerfallQuestJournalWindow;
            if (journalPage != null)
            {
                if (lt && !prevLeftTrigger)
                    journalPage.ModernPage(-1);
                if (rt && !prevRightTrigger)
                    journalPage.ModernPage(1);
            }
            else
            {
                if (lt && !prevLeftTrigger)
                    AdjustFocusedValue(window, -1);
                if (rt && !prevRightTrigger)
                    AdjustFocusedValue(window, 1);
            }
            prevLeftTrigger = lt;
            prevRightTrigger = rt;

            // Journal pin toggle on X
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                DaggerfallQuestJournalWindow journal = window as DaggerfallQuestJournalWindow;
                if (journal != null)
                {
                    journal.ModernTogglePinSelectedQuest();
                    return;
                }
            }

            // A — activate
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                // Buttonless click-to-close parchment (intro scroll, notes): leave A for
                // DaggerfallMessageBox.Update so "[A] Continue" actually dismisses.
                DaggerfallMessageBox msgBox = window as DaggerfallMessageBox;
                if (msgBox != null && msgBox.ClickAnywhereToClose && !(focused is Button))
                    return;

                DaggerfallQuestJournalWindow journalActivate = window as DaggerfallQuestJournalWindow;
                if (journalActivate != null)
                    journalActivate.ModernActivateFocused();
                else
                    ActivateFocused();
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                return;
            }

            // B — back / close. Skip AllowCancel popups (DaggerfallPopupWindow already closes on GetBackButtonUp).
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                // Update overlay owns B while visible — never pop the title/start window behind it
                // (that white-screens the UI stack after "You're up to date!").
                if (GitHubReleaseUpdater.Instance != null && GitHubReleaseUpdater.Instance.IsOverlayVisible)
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                    if (InputManager.Instance != null)
                        InputManager.Instance.ConsumeBackButton();
                    return;
                }

                DaggerfallPopupWindow popup = window as DaggerfallPopupWindow;
                if (popup != null && popup.AllowCancel)
                    return;
                // Never CloseWindow() the root title screen — nothing sits under it
                if (window is DaggerfallStartWindow)
                {
                    AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
                    return;
                }
                TryClose(window);
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
            }
        }

        static bool TryCycleTabs(UserInterfaceWindow window, int delta)
        {
            AdvancedSettingsWindow advanced = window as AdvancedSettingsWindow;
            if (advanced != null)
            {
                advanced.ModernCyclePage(delta);
                return true;
            }

            DaggerfallQuestJournalWindow journal = window as DaggerfallQuestJournalWindow;
            if (journal != null)
            {
                journal.ModernCycleCategory(delta);
                return true;
            }

            // Click first matching tab-like button by name heuristics
            DaggerfallBaseWindow baseWin = window as DaggerfallBaseWindow;
            Panel root = baseWin != null ? baseWin.NativePanel : window.ParentPanel;
            Button tab = FindNamedButton(root, delta < 0
                ? new[] { "prev", "left", "up", "dialog_button", "uparrow" }
                : new[] { "next", "right", "down", "dialog_button", "downarrow" });
            if (tab != null)
            {
                tab.TriggerMouseClick();
                return true;
            }

            return false;
        }

        static Button FindNamedButton(Panel root, string[] nameHints)
        {
            if (root == null)
                return null;
            Button found = null;
            WalkButtons(root, b =>
            {
                if (found != null || b == null || string.IsNullOrEmpty(b.Name))
                    return;
                string n = b.Name.ToLowerInvariant();
                for (int i = 0; i < nameHints.Length; i++)
                {
                    if (n.Contains(nameHints[i]))
                    {
                        found = b;
                        return;
                    }
                }
            });
            return found;
        }

        static void WalkButtons(Panel panel, System.Action<Button> action)
        {
            if (panel == null)
                return;
            for (int i = 0; i < panel.Components.Count; i++)
            {
                BaseScreenComponent c = panel.Components[i];
                if (c is Button)
                    action((Button)c);
                if (c is Panel)
                    WalkButtons((Panel)c, action);
            }
        }

        void AdjustFocusedValue(UserInterfaceWindow window, int dir)
        {
            HorizontalSlider slider = focused as HorizontalSlider;
            if (slider != null)
            {
                // HorizontalSlider.Value fires OnScroll — Advanced Settings hooks apply thermal/orientation live
                slider.Value = slider.Value + dir;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            ListBox list = focused as ListBox;
            if (list != null)
            {
                if (dir < 0) list.ScrollUp();
                else list.ScrollDown();
                return;
            }

            // Pause volume / detail bars: wide short buttons
            Button barButton = focused as Button;
            if (barButton != null && barButton.Size.x > 80f && barButton.Size.y < 10f)
            {
                float t = Mathf.Clamp01(0.5f + dir * 0.1f);
                // Nudge via synthetic click along the bar
                barButton.TriggerMouseClickAt(new Vector2(barButton.Size.x * Mathf.Clamp01(
                    EstimateBarRatio(barButton) + dir * 0.08f), barButton.Size.y * 0.5f));
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        static float EstimateBarRatio(Button barButton)
        {
            // Child panel width / parent width when present
            for (int i = 0; i < barButton.Components.Count; i++)
            {
                Panel child = barButton.Components[i] as Panel;
                if (child != null && child.Size.x > 0f && barButton.Size.x > 0f)
                    return Mathf.Clamp01(child.Size.x / barButton.Size.x);
            }
            return 0.5f;
        }

        void ActivateFocused()
        {
            if (focused == null)
                return;

            ListBox list = focused as ListBox;
            if (list != null)
            {
                list.UseSelectedItem();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            Checkbox check = focused as Checkbox;
            if (check != null)
            {
                check.TriggerMouseClick();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            HorizontalSlider slider = focused as HorizontalSlider;
            if (slider != null)
            {
                // No discrete activate — nudge up
                slider.Value = slider.Value + 1;
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            Button button = focused as Button;
            if (button != null)
            {
                if (button.Size.x > 80f && button.Size.y < 10f)
                {
                    // Volume/detail bar — click at current fill
                    float ratio = EstimateBarRatio(button);
                    button.TriggerMouseClickAt(new Vector2(button.Size.x * Mathf.Max(0.05f, ratio), button.Size.y * 0.5f));
                }
                else
                {
                    button.TriggerMouseClick();
                }
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        static void TryClose(UserInterfaceWindow window)
        {
            DaggerfallPopupWindow popup = window as DaggerfallPopupWindow;
            if (popup != null)
            {
                if (popup.AllowCancel)
                {
                    popup.CancelWindow();
                    return;
                }
                // Many DFU popups set AllowCancel=false and close via exit button / same hotkey
                popup.CloseWindow();
                return;
            }

            window.CloseWindow();
        }

        void EnsureOverlay(UserInterfaceWindow window)
        {
            // Always parent the legend to ParentPanel (full screen). NativePanel is the
            // classic 320x200 art; a bottom ribbon there covers DIALOG / NOTES / EXIT.
            // ParentPanel uses raw screen pixels (LocalScale ~ 1), so sizes/TextScale that
            // look correct on NativePanel must be multiplied by NativePanel.LocalScale.
            if (legendBar != null && legendBar.Parent == window.ParentPanel
                && focusRing != null && focusRing.Parent == window.ParentPanel)
            {
                ApplyLegendLayout(window);
                return;
            }

            TearDownOverlay();

            focusRing = new Panel
            {
                BackgroundColor = Color.clear,
                Position = Vector2.zero,
                Size = new Vector2(10, 10)
            };
            focusRing.Outline.Enabled = true;
            focusRing.Outline.Color = FocusGold;
            focusRing.Outline.Thickness = 1;
            // ParentPanel is full screen — position in screen-local scaled space each frame
            window.ParentPanel.Components.Add(focusRing);

            legendBar = new Panel
            {
                BackgroundColor = LegendBg,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero
            };
            legendAccent = new Panel
            {
                BackgroundColor = LegendGold,
                HorizontalAlignment = HorizontalAlignment.None,
                VerticalAlignment = VerticalAlignment.None,
                Position = Vector2.zero
            };
            legendBar.Components.Add(legendAccent);
            legendLabel = new TextLabel
            {
                TextColor = LegendText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Position = Vector2.zero,
                Text = "[A] Select    [B] Back    [LB/RB] Tabs    [LT/RT] Scroll"
            };
            legendBar.Components.Add(legendLabel);
            window.ParentPanel.Components.Add(legendBar);
            ApplyLegendLayout(window);
        }

        /// <summary>
        /// Fill the entire bottom letterbox edge-to-edge with a solid opaque legend bar
        /// when letterboxBelow >= 18. Hide on journal / message box / automap as before.
        /// TextScale is driven by NativePanel scale so bitmap glyphs stay readable in screen pixels.
        /// </summary>
        void ApplyLegendLayout(UserInterfaceWindow window)
        {
            if (legendBar == null || legendLabel == null || window == null || window.ParentPanel == null)
                return;

            if (ShouldHideLegend(window))
            {
                legendBar.Enabled = false;
                return;
            }

            float letterboxBelow = GetLetterboxBelowNative(window);
            const float minBottomLetterbox = 18f;
            if (letterboxBelow < minBottomLetterbox)
            {
                // No letterbox — never cover DIALOG / NOTES / EXIT on journal; hide elsewhere too.
                legendBar.Enabled = false;
                return;
            }

            DaggerfallBaseWindow baseWin = window as DaggerfallBaseWindow;
            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = (baseWin != null && baseWin.NativePanel != null)
                ? baseWin.NativePanel.Rectangle
                : parentR;

            float parentW = window.ParentPanel.Size.x;
            if (parentW < 8f)
                parentW = parentR.width;

            float barY = nativeR.yMax - parentR.yMin;
            float barH = letterboxBelow;

            legendBar.Enabled = true;
            legendBar.BackgroundColor = LegendBg;
            legendBar.HorizontalAlignment = HorizontalAlignment.None;
            legendBar.VerticalAlignment = VerticalAlignment.None;
            legendBar.Position = new Vector2(0f, barY);
            legendBar.Size = new Vector2(parentW, barH);

            float accentH = Mathf.Clamp(barH * 0.08f, 1.5f, 2f);
            if (legendAccent != null)
            {
                legendAccent.Position = new Vector2(0f, 0f);
                legendAccent.Size = new Vector2(parentW, accentH);
                legendAccent.BackgroundColor = LegendGold;
            }

            Vector2 nativeScale = GetNativeScreenScale(window);
            float sx = Mathf.Max(1f, nativeScale.x);
            float maxScaleForHeight = Mathf.Max(1.0f, ((barH - accentH) * 0.42f) / 7f);
            float textScale = Mathf.Clamp(0.62f * sx, 1.0f, Mathf.Min(4.2f, maxScaleForHeight));

            string text = legendLabel.Text ?? string.Empty;
            legendLabel.TextColor = LegendText;
            legendLabel.TextScale = textScale;
            legendLabel.Text = text;

            float maxW = Mathf.Max(8f, parentW - 24f);
            float textW = legendLabel.TextWidth > 0
                ? legendLabel.TextWidth
                : text.Length * 5.5f * textScale;
            if (textW > maxW && textW > 0.01f)
            {
                textScale *= maxW / textW;
                legendLabel.TextScale = textScale;
                legendLabel.Text = text;
            }

            // Center in the bar; nudge by half the accent so text sits clear of the gold line.
            legendLabel.HorizontalAlignment = HorizontalAlignment.Center;
            legendLabel.VerticalAlignment = VerticalAlignment.Middle;
            legendLabel.Position = new Vector2(0f, accentH * 0.5f);
            // Do not force Size — leave TextLabel auto size from RefreshLayout.
        }

        static bool ShouldHideLegend(UserInterfaceWindow window)
        {
            if (window == null)
                return true;

            // MessageBox owns "[A] Continue" on ParentPanel — never stack a second bar.
            if (window is DaggerfallMessageBox)
                return true;

            // Dungeon automap already draws GamepadMapInput.AutomapControllerHint.
            if (window is DaggerfallAutomapWindow)
                return true;

            return false;
        }

        static Vector2 GetNativeScreenScale(UserInterfaceWindow window)
        {
            DaggerfallBaseWindow baseWin = window as DaggerfallBaseWindow;
            if (baseWin != null && baseWin.NativePanel != null)
            {
                // Force rectangle/layout so LocalScale is not stuck at (1,1) on frame 0.
                _ = baseWin.NativePanel.Rectangle;
                Vector2 scale = baseWin.NativePanel.LocalScale;
                if (scale.x >= 1.05f && scale.y >= 1.05f)
                    return scale;
            }

            // Fallback from ParentPanel size vs classic 320x200 (same math as ScaleToFit).
            if (window.ParentPanel != null)
            {
                _ = window.ParentPanel.Rectangle;
                float pw = window.ParentPanel.Size.x;
                float ph = window.ParentPanel.Size.y;
                if (pw > 1f && ph > 1f)
                {
                    float scale = pw > ph ? ph / 200f : pw / 320f;
                    if (320f * scale > pw)
                        scale = pw / 320f;
                    if (scale >= 1.05f)
                        return new Vector2(scale, scale);
                }
            }

            return Vector2.one;
        }

        static float GetLetterboxBelowNative(UserInterfaceWindow window)
        {
            DaggerfallBaseWindow baseWin = window as DaggerfallBaseWindow;
            if (baseWin == null || baseWin.NativePanel == null || window.ParentPanel == null)
                return 0f;

            Rect parentR = window.ParentPanel.Rectangle;
            Rect nativeR = baseWin.NativePanel.Rectangle;
            return Mathf.Max(0f, parentR.yMax - nativeR.yMax);
        }

        void TearDownOverlay()
        {
            if (focusRing != null && focusRing.Parent != null)
            {
                Panel p = focusRing.Parent as Panel;
                if (p != null)
                    p.Components.Remove(focusRing);
            }
            if (legendBar != null && legendBar.Parent != null)
            {
                Panel p = legendBar.Parent as Panel;
                if (p != null)
                    p.Components.Remove(legendBar);
            }
            focusRing = null;
            legendBar = null;
            legendAccent = null;
            legendLabel = null;
        }

        void UpdateFocusVisuals(UserInterfaceWindow window)
        {
            ClearFocusVisuals(keepOverlay: true);

            if (boundWindow is DaggerfallQuestJournalWindow)
            {
                if (focusRing != null)
                    focusRing.Enabled = false;
                return;
            }

            if (focused == null || focusRing == null)
            {
                if (focusRing != null)
                    focusRing.Enabled = false;
                return;
            }

            // Outline on Panel-derived controls
            Panel panel = focused as Panel;
            if (panel != null)
            {
                outlinedPanel = panel;
                savedOutlineEnabled = panel.Outline.Enabled;
                savedOutlineColor = panel.Outline.Color;
                savedUseFocus = panel.UseFocus;
                panel.UseFocus = true;
                panel.HasFocusOutlineColor = FocusGold;
                panel.Outline.Enabled = true;
                panel.Outline.Color = FocusGold;
                window.SetFocus(panel);
            }

            // Floating ring in parent space matching screen rect
            Rect r = focused.Rectangle;
            Rect parentR = window.ParentPanel.Rectangle;
            Vector2 scale = window.ParentPanel.LocalScale;
            if (scale.x < 0.01f) scale = Vector2.one;

            focusRing.Enabled = true;
            focusRing.Position = new Vector2(
                (r.x - parentR.x) / scale.x - 1f,
                (r.y - parentR.y) / scale.y - 1f);
            focusRing.Size = new Vector2(r.width / scale.x + 2f, r.height / scale.y + 2f);
            focusRing.Outline.Color = FocusGold;
            focusRing.BackgroundColor = FocusGoldDim * new Color(1, 1, 1, 0.08f);
        }

        void ClearFocusVisuals(bool keepOverlay = false)
        {
            if (outlinedPanel != null)
            {
                outlinedPanel.Outline.Enabled = savedOutlineEnabled;
                outlinedPanel.Outline.Color = savedOutlineColor;
                outlinedPanel.UseFocus = savedUseFocus;
                outlinedPanel = null;
            }
            if (!keepOverlay && focusRing != null)
                focusRing.Enabled = false;
        }

        void UpdateLegend()
        {
            if (legendLabel == null || legendBar == null)
                return;

            string extra = string.Empty;
            if (boundWindow is DaggerfallQuestJournalWindow)
            {
                legendLabel.Text = "[D-Pad] Quest    [A] Open    [X] Pin    [LB/RB] Category    [LT/RT] Page    [B] Back";
            }
            else
            {
                if (focused is HorizontalSlider || (focused is Button && focused.Size.x > 80f && focused.Size.y < 10f))
                    extra = "    [LT/RT] Adjust";
                legendLabel.Text = "[A] Select    [B] Back    [LB/RB] Tabs    [LT/RT] Scroll" + extra;
            }

            // Layout after text so width-fit uses the live legend string.
            UserInterfaceWindow window = boundWindow as UserInterfaceWindow;
            if (window != null)
                ApplyLegendLayout(window);
        }
    }
}

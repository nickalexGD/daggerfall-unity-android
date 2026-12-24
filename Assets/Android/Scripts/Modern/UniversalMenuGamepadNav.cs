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

        static readonly Color FocusGold = new Color(1f, 0.82f, 0.28f, 0.95f);
        static readonly Color FocusGoldDim = new Color(0.85f, 0.65f, 0.15f, 0.55f);
        static readonly Color LegendBg = new Color(0.02f, 0.03f, 0.06f, 0.82f);
        static readonly Color LegendText = new Color(0.92f, 0.9f, 0.78f, 0.95f);

        const float StickDeadzone = 0.55f;
        const float StickRepeatDelay = 0.28f;
        const float StickRepeatRate = 0.11f;
        const float TriggerEdge = 0.45f;
        const float MinControlArea = 24f; // skip decorative micro panels

        readonly List<BaseScreenComponent> focusables = new List<BaseScreenComponent>(64);
        BaseScreenComponent focused;
        Panel focusRing;
        Panel legendBar;
        TextLabel legendLabel;
        IUserInterfaceWindow boundWindow;
        float nextNavTime;
        int heldDx;
        int heldDy;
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
            SuppressVirtualCursor = false;

            if (DaggerfallUI.UIManager == null)
            {
                TearDownOverlay();
                return;
            }

            IUserInterfaceWindow top = DaggerfallUI.UIManager.TopWindow;
            if (!ShouldHandle(top))
            {
                if (boundWindow != null)
                    ReleaseWindow();
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
            {
                if (AndroidXboxGamepadAdapter.HasRecentTouchActivity)
                    ReleaseWindow();
                return;
            }

            // Right-stick cursor / touch reclaim — never fight the virtual mouse
            if (AndroidXboxGamepadAdapter.HasRecentTouchActivity)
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
                return;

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
            if (top is DaggerfallExteriorAutomapWindow)
                return false;
            if (top is DaggerfallTalkWindow)
                return false;
            if (top is ModernLocalLeadsWindow)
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
            nextNavTime = 0f;
            heldDx = heldDy = 0;
            prevLeftTrigger = prevRightTrigger = false;
        }

        void ReleaseWindow()
        {
            ClearFocusVisuals();
            TearDownOverlay();
            boundWindow = null;
            focused = null;
            focusables.Clear();
            SuppressVirtualCursor = false;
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
            int dx = 0;
            int dy = 0;

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft)) dx = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight)) dx = 1;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;

            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            int sdx = 0;
            int sdy = 0;
            if (stick.x <= -StickDeadzone) sdx = -1;
            else if (stick.x >= StickDeadzone) sdx = 1;
            // Stick up (positive Y) → focus moves up (smaller screen Y → dy negative)
            if (stick.y >= StickDeadzone) sdy = -1;
            else if (stick.y <= -StickDeadzone) sdy = 1;

            float now = Time.unscaledTime;
            if (sdx != 0 || sdy != 0)
            {
                if (sdx != heldDx || sdy != heldDy)
                {
                    heldDx = sdx;
                    heldDy = sdy;
                    nextNavTime = now + StickRepeatDelay;
                    if (dx == 0) dx = sdx;
                    if (dy == 0) dy = sdy;
                }
                else if (now >= nextNavTime)
                {
                    nextNavTime = now + StickRepeatRate;
                    if (dx == 0) dx = sdx;
                    if (dy == 0) dy = sdy;
                }
            }
            else
            {
                heldDx = heldDy = 0;
            }

            if (dx == 0 && dy == 0)
                return;

            // ListBox owns vertical when focused
            ListBox list = focused as ListBox;
            if (list != null && dy != 0 && dx == 0)
            {
                if (dy < 0) list.SelectPrevious();
                else list.SelectNext();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
                return;
            }

            if (MoveFocusSpatial(dx, dy))
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        bool MoveFocusSpatial(int dx, int dy)
        {
            if (focused == null || focusables.Count == 0)
                return false;

            Vector2 origin = GetCenter(focused);
            BaseScreenComponent best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < focusables.Count; i++)
            {
                BaseScreenComponent candidate = focusables[i];
                if (candidate == null || candidate == focused || !candidate.Enabled)
                    continue;

                Vector2 c = GetCenter(candidate);
                Vector2 delta = c - origin;

                if (dx != 0)
                {
                    if (dx > 0 && delta.x <= 2f) continue;
                    if (dx < 0 && delta.x >= -2f) continue;
                    float primary = Mathf.Abs(delta.x);
                    float lateral = Mathf.Abs(delta.y);
                    if (lateral > primary * 1.75f + 20f) continue;
                    float score = primary + lateral * 0.35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
                else if (dy != 0)
                {
                    if (dy > 0 && delta.y <= 2f) continue;
                    if (dy < 0 && delta.y >= -2f) continue;
                    float primary = Mathf.Abs(delta.y);
                    float lateral = Mathf.Abs(delta.x);
                    if (lateral > primary * 1.75f + 30f) continue;
                    float score = primary + lateral * 0.35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
            }

            if (best == null)
                return false;

            focused = best;
            UserInterfaceWindow win = boundWindow as UserInterfaceWindow;
            if (win != null)
                win.SetFocus(focused);
            return true;
        }

        static Vector2 GetCenter(BaseScreenComponent c)
        {
            Rect r = c.Rectangle;
            return new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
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
            if (lt && !prevLeftTrigger)
                AdjustFocusedValue(window, -1);
            if (rt && !prevRightTrigger)
                AdjustFocusedValue(window, 1);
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
                ActivateFocused();
                return;
            }

            // B — back / close. Skip AllowCancel popups (DaggerfallPopupWindow already closes on GetBackButtonUp).
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                DaggerfallPopupWindow popup = window as DaggerfallPopupWindow;
                if (popup != null && popup.AllowCancel)
                    return;
                TryClose(window);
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
            if (legendBar != null && legendBar.Parent == window.ParentPanel)
                return;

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

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float legendH = unfolded ? 14f : 12f;
            legendBar = new Panel
            {
                BackgroundColor = LegendBg,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Size = new Vector2(unfolded ? 300f : 310f, legendH),
                Position = new Vector2(0, 0)
            };
            legendLabel = new TextLabel
            {
                Position = new Vector2(4, 2),
                Size = new Vector2(legendBar.Size.x - 8f, legendH - 2f),
                TextScale = unfolded ? 0.7f : 0.62f,
                TextColor = LegendText,
                ShadowColor = Color.clear,
                HorizontalAlignment = HorizontalAlignment.Center,
                Text = "A Select  |  B Back  |  LB/RB Tabs  |  LT/RT Scroll"
            };
            legendBar.Components.Add(legendLabel);

            DaggerfallBaseWindow baseWin = window as DaggerfallBaseWindow;
            if (baseWin != null)
                baseWin.NativePanel.Components.Add(legendBar);
            else
                window.ParentPanel.Components.Add(legendBar);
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
            legendLabel = null;
        }

        void UpdateFocusVisuals(UserInterfaceWindow window)
        {
            ClearFocusVisuals(keepOverlay: true);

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
            if (legendLabel == null)
                return;

            string extra = string.Empty;
            if (boundWindow is DaggerfallQuestJournalWindow)
                extra = "  |  X Pin Quest";
            else if (focused is HorizontalSlider || (focused is Button && focused.Size.x > 80f && focused.Size.y < 10f))
                extra = "  |  LT/RT Adjust";

            legendLabel.Text = "A Select  |  B Back  |  LB/RB Tabs  |  LT/RT Scroll" + extra;
        }
    }
}

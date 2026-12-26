// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Dedicated gamepad navigator for DaggerfallTalkWindow.
    /// Owns talk when TopWindow is the talk UI — UniversalMenuGamepadNav yields to this.
    /// </summary>
    public class GamepadTalkNavigator : MonoBehaviour
    {
        public static GamepadTalkNavigator Instance { get; private set; }
        public static bool SuppressVirtualCursor { get; private set; }

        const float StickDeadzone = 0.55f;
        const float StickRepeatDelay = 0.28f;
        const float StickRepeatRate = 0.11f;
        const string FooterHints = "D-Pad Navigate  |  A Ask  |  LB/RB Category  |  Y Tone  |  X Local Leads  |  B Leave";
        const string TouchFooterHints = "Tap topic  |  Ask  |  Category  |  Tone  |  Local Leads  |  Leave";

        float nextNavTime;
        int heldDy;
        int categoryMode;
        bool bound;
        DaggerfallTalkWindow boundTalk;
        Button localLeadsBtn;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            SuppressVirtualCursor = false;
            TeardownLocalLeadsButton();
        }

        void Update()
        {
            // Keep SuppressVirtualCursor sticky while bound so ListBox does not also step D-Pad.

            if (DaggerfallUI.UIManager == null)
            {
                bound = false;
                SuppressVirtualCursor = false;
                TeardownLocalLeadsButton();
                return;
            }

            DaggerfallTalkWindow talk = DaggerfallUI.UIManager.TopWindow as DaggerfallTalkWindow;
            if (talk == null)
            {
                bound = false;
                SuppressVirtualCursor = false;
                TeardownLocalLeadsButton();
                return;
            }

            EnsureLocalLeadsButton(talk);

            if (AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity)
            {
                bound = false;
                SuppressVirtualCursor = false;
                talk.GamepadSetHints(TouchFooterHints);
                return;
            }

            if (!AndroidXboxGamepadAdapter.IsGamepadConnected && !AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
            {
                bound = false;
                SuppressVirtualCursor = false;
                talk.GamepadSetHints(string.Empty);
                return;
            }

            // Yield if player is driving the virtual stick-cursor
            Vector2 rightStick = AndroidXboxGamepadAdapter.RightStick;
            if (rightStick.sqrMagnitude > 0.35f * 0.35f)
            {
                bound = false;
                SuppressVirtualCursor = false;
                talk.GamepadSetHints(string.Empty);
                return;
            }

            if (!bound)
            {
                categoryMode = talk.GamepadCategoryModeIndex;
                bound = true;
            }

            SuppressVirtualCursor = true;
            GamepadMapInput.SuppressVirtualCursor();

            talk.GamepadApplyGoldHighlight();
            talk.GamepadSetHints(FooterHints);

            HandleTopicNavigate(talk);
            HandleActions(talk);
        }

        void HandleTopicNavigate(DaggerfallTalkWindow talk)
        {
            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;

            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            int sdy = 0;
            // Stick up (positive Y) → previous topic
            if (stick.y >= StickDeadzone) sdy = -1;
            else if (stick.y <= -StickDeadzone) sdy = 1;

            float now = Time.unscaledTime;
            if (sdy != 0)
            {
                if (sdy != heldDy)
                {
                    heldDy = sdy;
                    nextNavTime = now + StickRepeatDelay;
                    if (dy == 0) dy = sdy;
                }
                else if (now >= nextNavTime)
                {
                    nextNavTime = now + StickRepeatRate;
                    if (dy == 0) dy = sdy;
                }
            }
            else
            {
                heldDy = 0;
            }

            if (dy != 0)
            {
                talk.GamepadMoveTopic(dy);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
        }

        void HandleActions(DaggerfallTalkWindow talk)
        {
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                categoryMode = (categoryMode + 4) % 5;
                talk.GamepadSetCategoryMode(categoryMode);
                return;
            }
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB))
            {
                categoryMode = (categoryMode + 1) % 5;
                talk.GamepadSetCategoryMode(categoryMode);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
            {
                talk.GamepadAskSelectedTopic();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
            {
                talk.GamepadCycleTone();
                DaggerfallUI.AddHUDText("Tone: " + talk.GamepadToneLabel);
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
            {
                OpenLocalLeads();
                return;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
            {
                talk.GamepadLeaveOrBack();
                if (InputManager.Instance != null)
                    InputManager.Instance.ConsumeBackButton();
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxB);
            }
        }

        void LateUpdate()
        {
            if (DaggerfallUI.UIManager == null)
                return;
            DaggerfallTalkWindow talk = DaggerfallUI.UIManager.TopWindow as DaggerfallTalkWindow;
            if (talk == null)
                return;

            EnsureLocalLeadsButton(talk);
            bool touch = AndroidXboxGamepadAdapter.IsTouchMode || AndroidXboxGamepadAdapter.HasRecentTouchActivity;
            if (touch)
                talk.GamepadSetHints(TouchFooterHints);
            else if (AndroidXboxGamepadAdapter.IsGamepadConnected || AndroidXboxGamepadAdapter.HasRecentGamepadActivity)
                talk.GamepadSetHints(FooterHints);
        }

        void EnsureLocalLeadsButton(DaggerfallTalkWindow talk)
        {
            if (talk == null)
                return;
            if (boundTalk == talk && localLeadsBtn != null && localLeadsBtn.Parent != null)
            {
                localLeadsBtn.Enabled = true;
                return;
            }

            TeardownLocalLeadsButton();
            Panel host = FindTalkMainPanel(talk);
            if (host == null)
                return;

            // Sits in the left column just above Okay, clear of topics, logbook, and conversation.
            localLeadsBtn = DaggerfallUI.AddButton(new Rect(4, 175, 107, 10), host);
            localLeadsBtn.BackgroundColor = new Color(0.12f, 0.14f, 0.18f, 0.92f);
            localLeadsBtn.Outline.Enabled = true;
            localLeadsBtn.Outline.Color = new Color(0.79f, 0.64f, 0.36f, 0.9f);
            localLeadsBtn.Label.Text = "Local Leads";
            localLeadsBtn.Label.TextColor = new Color(0.98f, 0.9f, 0.55f, 1f);
            localLeadsBtn.Label.ShadowColor = Color.clear;
            localLeadsBtn.Label.TextScale = 0.55f;
            localLeadsBtn.OnMouseClick += (s, p) => OpenLocalLeads();
            boundTalk = talk;
        }

        static Panel FindTalkMainPanel(DaggerfallTalkWindow talk)
        {
            if (talk == null || talk.NativePanel == null)
                return null;
            Panel native = talk.NativePanel;
            for (int i = 0; i < native.Components.Count; i++)
            {
                Panel p = native.Components[i] as Panel;
                if (p != null && Mathf.Approximately(p.Size.x, 320f) && Mathf.Approximately(p.Size.y, 200f))
                    return p;
            }
            return null;
        }

        void TeardownLocalLeadsButton()
        {
            if (localLeadsBtn != null && localLeadsBtn.Parent != null)
            {
                Panel parent = localLeadsBtn.Parent as Panel;
                if (parent != null)
                    parent.Components.Remove(localLeadsBtn);
            }
            localLeadsBtn = null;
            boundTalk = null;
        }

        void OpenLocalLeads()
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);

            string leadArcId;
            string leadTitle;
            string leadBody;
            if (TryGetPendingArcLead(out leadArcId, out leadTitle, out leadBody))
            {
                var leadWin = new ModernLocalLeadsWindow(
                    DaggerfallUI.UIManager,
                    leadTitle,
                    leadBody,
                    false,
                    leadArcId);
                DaggerfallUI.UIManager.PushWindow(leadWin);
                return;
            }

            CityHappening happening = default(CityHappening);
            bool isQuiet = true;
            bool hasTown = CityHappeningsDirector.Instance != null
                && CityHappeningsDirector.Instance.TryGetCurrentHappening(out happening, out isQuiet);

            if (hasTown && !isQuiet && !string.IsNullOrEmpty(happening.Title))
            {
                string cardBody = !string.IsNullOrEmpty(happening.Bulletin)
                    ? happening.Bulletin
                    : "Word on the street says something is stirring in this town.";
                var win = new ModernLocalLeadsWindow(
                    DaggerfallUI.UIManager,
                    happening.Title,
                    cardBody,
                    true);
                DaggerfallUI.UIManager.PushWindow(win);
                return;
            }

            var quiet = new ModernLocalLeadsWindow(
                DaggerfallUI.UIManager,
                "Local Leads & Happenings",
                BuildQuietTownTip(),
                false);
            DaggerfallUI.UIManager.PushWindow(quiet);
        }

        static bool TryGetPendingArcLead(out string arcId, out string title, out string body)
        {
            arcId = null;
            title = null;
            body = null;
            if (ModernQuestStateStore.Instance == null || DynamicQuestDirector.Instance == null)
                return false;

            for (int i = 0; i < ModernQuestCatalog.Arcs.Length; i++)
            {
                ModernQuestArc arc = ModernQuestCatalog.Arcs[i];
                if (arc == null || string.IsNullOrEmpty(arc.Id))
                    continue;
                if (DynamicQuestDirector.Instance.IsArcStartedOrDone(arc.Id))
                    continue;
                if (!ModernQuestStateStore.Instance.HasTriggeredHook("lead_" + arc.Id))
                    continue;
                if (ModernQuestStateStore.Instance.HasTriggeredHook("declined_" + arc.Id))
                    continue;

                arcId = arc.Id;
                title = string.IsNullOrEmpty(arc.Title) ? "Local Lead" : arc.Title;
                body = string.IsNullOrEmpty(arc.HookToast)
                    ? "A rumor still waits for your word. Take it up, or leave it for now."
                    : arc.HookToast;
                return true;
            }
            return false;
        }

        static string BuildQuietTownTip()
        {
            string loc = "this town";
            try
            {
                if (GameManager.Instance != null && GameManager.Instance.PlayerGPS != null
                    && GameManager.Instance.PlayerGPS.HasCurrentLocation
                    && !string.IsNullOrEmpty(GameManager.Instance.PlayerGPS.CurrentLocation.Name))
                {
                    loc = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                }
            }
            catch
            {
                // Location may be unset outdoors — keep generic tip.
            }

            // Prefer an active modern quest / contract tip when available
            try
            {
                if (ModernQuestStateStore.Instance != null && ModernQuestStateStore.Instance.Data != null)
                {
                    var data = ModernQuestStateStore.Instance.Data;
                    if (data.Arcs != null)
                    {
                        for (int i = 0; i < data.Arcs.Count; i++)
                        {
                            ModernQuestArcState arcState = data.Arcs[i];
                            if (arcState == null || arcState.Completed || string.IsNullOrEmpty(arcState.ArcId))
                                continue;
                            ModernQuestArc def;
                            if (ModernQuestCatalog.TryGetArc(arcState.ArcId, out def) && !string.IsNullOrEmpty(def.Title))
                                return "Quiet in " + loc + ". A lead remains open: " + def.Title + ".";
                            return "Quiet in " + loc + ". A chronicle lead is still open.";
                        }
                    }
                    if (data.Contracts != null)
                    {
                        for (int i = 0; i < data.Contracts.Count; i++)
                        {
                            ModernContractState c = data.Contracts[i];
                            if (c == null || !c.Active || c.Completed)
                                continue;
                            if (!string.IsNullOrEmpty(c.Title))
                                return "Quiet in " + loc + ". Contract still open: " + c.Title + ".";
                        }
                    }
                }
            }
            catch
            {
                // Catalog / store may be mid-bootstrap — fall through.
            }

            return "Things are quiet in " + loc + ". Ask about rumours, or check the tavern board for contracts.";
        }
    }

}

namespace DaggerfallWorkshop.Game.UserInterfaceWindows
{
    /// <summary>
    /// Lightweight Local Leads / Happenings card pushed over talk.
    /// Sibling class in the same GamepadTalkNavigator.cs file.
    /// </summary>
    public class ModernLocalLeadsWindow : DaggerfallPopupWindow
    {
        readonly string titleText;
        readonly string bodyText;
        readonly bool happeningMode;
        readonly string pendingArcId;

        Panel panel;
        Button[] choiceButtons;
        int focusIndex;
        float nextStick;

        static readonly string[] HappeningLabels = { "Ask more", "Leave" };
        static readonly string[] QuietLabels = { "Noted", "Leave" };
        static readonly string[] LeadLabels = { "Take up this matter", "Leave it for now" };

        public ModernLocalLeadsWindow(IUserInterfaceManager uiManager, string title, string body, bool happeningMode)
            : this(uiManager, title, body, happeningMode, null)
        {
        }

        public ModernLocalLeadsWindow(IUserInterfaceManager uiManager, string title, string body, bool happeningMode, string pendingArcId)
            : base(uiManager)
        {
            titleText = title ?? "Local Leads";
            bodyText = body ?? string.Empty;
            this.happeningMode = happeningMode;
            this.pendingArcId = pendingArcId;
            AllowCancel = true;
        }

        protected override void Setup()
        {
            ParentPanel.BackgroundColor = ScreenDimColor;

            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float width = unfolded ? 310f : 300f;
            float height = unfolded ? 160f : 150f;

            panel = new Panel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Middle,
                Size = new Vector2(width, height),
                BackgroundColor = new Color(0.04f, 0.05f, 0.09f, 0.96f)
            };
            panel.Outline.Enabled = true;
            panel.Outline.Color = new Color(0.9f, 0.75f, 0.3f, 0.85f);
            NativePanel.Components.Add(panel);

            TextLabel title = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 4), titleText, panel);
            title.TextColor = new Color(0.98f, 0.9f, 0.55f);
            title.ShadowColor = Color.clear;

            TextLabel body = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, 20), bodyText, panel);
            body.TextColor = new Color(0.88f, 0.9f, 0.92f);
            body.ShadowColor = Color.clear;
            body.TextScale = 0.7f;
            body.WrapText = true;
            body.WrapWords = true;
            body.MaxWidth = (int)(width - 16);

            bool leadMode = !string.IsNullOrEmpty(pendingArcId);
            string[] labels = leadMode ? LeadLabels : (happeningMode ? HappeningLabels : QuietLabels);
            choiceButtons = new Button[labels.Length];
            float y = leadMode || happeningMode ? 104f : 96f;
            for (int i = 0; i < labels.Length; i++)
            {
                Button b = DaggerfallUI.AddButton(new Vector2(10, y), new Vector2(width - 20, 16), panel);
                b.Label.Text = labels[i];
                b.Label.TextScale = 0.7f;
                b.Label.TextColor = new Color(0.95f, 0.93f, 0.85f);
                b.Label.ShadowColor = Color.clear;
                b.BackgroundColor = new Color(0.1f, 0.12f, 0.18f, 0.92f);
                b.Outline.Enabled = true;
                b.Outline.Color = new Color(0.45f, 0.5f, 0.55f, 0.7f);
                int captured = i;
                b.OnMouseClick += (s, p) => Confirm(captured);
                choiceButtons[i] = b;
                y += 20f;
            }

            TextLabel hint = DaggerfallUI.AddTextLabel(DaggerfallUI.DefaultFont, new Vector2(8, height - 12),
                "A Confirm   B Back   D-Pad Navigate", panel);
            hint.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hint.ShadowColor = Color.clear;
            hint.TextScale = 0.65f;

            focusIndex = 0;
            RefreshFocus();
        }

        public override void Update()
        {
            base.Update();
            if (choiceButtons == null || choiceButtons.Length == 0)
                return;

            int dy = 0;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)) dy = -1;
            else if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)) dy = 1;
            else
            {
                Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
                if (Time.unscaledTime >= nextStick)
                {
                    if (stick.y >= 0.55f) { dy = -1; nextStick = Time.unscaledTime + 0.22f; }
                    else if (stick.y <= -0.55f) { dy = 1; nextStick = Time.unscaledTime + 0.22f; }
                }
            }

            if (dy != 0)
            {
                focusIndex = (focusIndex + dy + choiceButtons.Length) % choiceButtons.Length;
                RefreshFocus();
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                || Input.GetKeyDown(KeyCode.Return))
            {
                AndroidXboxGamepadAdapter.ConsumeButtonDown(AndroidXboxGamepadAdapter.IdxA);
                Confirm(focusIndex);
            }
        }

        void RefreshFocus()
        {
            for (int i = 0; i < choiceButtons.Length; i++)
            {
                bool on = i == focusIndex;
                choiceButtons[i].Outline.Color = on
                    ? new Color(1f, 0.82f, 0.28f, 0.95f)
                    : new Color(0.45f, 0.5f, 0.55f, 0.7f);
                choiceButtons[i].BackgroundColor = on
                    ? new Color(0.16f, 0.14f, 0.08f, 0.95f)
                    : new Color(0.1f, 0.12f, 0.18f, 0.92f);
            }
        }

        void Confirm(int index)
        {
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            if (!string.IsNullOrEmpty(pendingArcId))
            {
                if (index == 0)
                {
                    if (DynamicQuestDirector.Instance != null)
                        DynamicQuestDirector.Instance.BeginArc(pendingArcId, false);
                }
                else if (ModernQuestStateStore.Instance != null)
                {
                    ModernQuestStateStore.Instance.MarkHook("declined_" + pendingArcId);
                    ModernQuestStateStore.Instance.Save();
                }
                CloseWindow();
                return;
            }

            if (happeningMode)
            {
                var director = DaggerfallWorkshop.Game.CityHappeningsDirector.Instance;
                if (index == 0)
                {
                    string rumor = director != null ? director.GetRumorLine() : null;
                    if (!string.IsNullOrEmpty(rumor))
                    {
                        DaggerfallUI.AddHUDText(rumor);
                        director.MarkTalkRumorShownForVisit();
                    }
                    else
                    {
                        DaggerfallUI.AddHUDText("You press for more detail - explore town for leads.");
                    }

                    CityHappening h;
                    bool quiet;
                    if (director != null && director.TryGetCurrentHappening(out h, out quiet) && !quiet
                        && !string.IsNullOrEmpty(h.Id) && ModernQuestStateStore.Instance != null)
                    {
                        ModernQuestStateStore.Instance.MarkHook("lead_happening_" + h.Id);
                        if (!string.IsNullOrEmpty(h.LinkedArcId))
                            ModernQuestStateStore.Instance.MarkHook("lead_" + h.LinkedArcId);
                        if (ModernQuestToast.Instance != null)
                            ModernQuestToast.Show("Noted - wander town and ask locals about this.");
                        else
                            DaggerfallUI.AddHUDText("Noted - explore town for more on this lead.");
                    }
                }
            }
            else if (index == 0)
            {
                DaggerfallUI.AddHUDText("Local tip noted.");
            }
            CloseWindow();
        }
    }
}

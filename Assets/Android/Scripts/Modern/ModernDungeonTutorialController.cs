// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Serialization;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Guided Privateer's Hold tutorial — sleek non-blocking gold HUD card for Xbox gamepad controls.
    /// Plays once per fresh character; Skip / Hold B dismisses. Vanilla _TUTOR__ is suppressed on Android.
    /// </summary>
    public class ModernDungeonTutorialController : MonoBehaviour
    {
        public static ModernDungeonTutorialController Instance { get; private set; }

        const string PrefsPrefix = "dfu_android_modern_dungeon_tutorial_";
        const string HookDone = "modern_dungeon_tutorial_done";
        const string HookSkipped = "modern_dungeon_tutorial_skipped";
        const float MoveMetersToAdvance = 3.5f;
        const float Step3FallbackSeconds = 14f;
        const float HoldBSkipSeconds = 0.85f;

        enum Step
        {
            MoveLook = 0,
            MeleeLock = 1,
            MagicWheel = 2,
            InteractLoot = 3,
            MapWorld = 4,
            Done = 5,
        }

        bool active;
        Step step = Step.MoveLook;
        Vector3 startPos;
        bool hasStartPos;
        float stepEnteredAt;
        float holdBStart = -1f;
        string boundCharacter = string.Empty;

        GUIStyle titleStyle;
        GUIStyle bodyStyle;
        GUIStyle hintStyle;
        Texture2D pixel;

        static readonly string[] Titles =
        {
            "Move & Look",
            "Melee & Soft Lock-On",
            "Magic & Quick-Wheel",
            "Interact & Quick Loot",
            "Map, Gear & Living World",
        };

        static readonly string[] Bodies =
        {
            "Left Stick to move (360°) · Right Stick to look around. Walk down the hall ahead.",
            "Tap RT for quick slash · Hold RT for heavy swing. Soft lock-on helps keep foes centered. Try a swing!",
            "Hold LT to cast your equipped spell · Hold Select/Back for the Quick-Slot Radial Wheel.",
            "Press A near doors, levers, chests, or fallen foes to interact and Quick Loot.",
            "Open the cursor-free Dungeon Map & Inventory anytime. Once outside, talk to townsfolk (X for Local Leads), explore buildings, and check Quest Journal for quests & town happenings.",
        };

        void Awake()
        {
            Instance = this;
            pixel = Texture2D.whiteTexture;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnEnable()
        {
            PlayerEnterExit.OnTransitionDungeonInterior += PlayerEnterExit_OnTransitionDungeonInterior;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
        }

        void OnDisable()
        {
            PlayerEnterExit.OnTransitionDungeonInterior -= PlayerEnterExit_OnTransitionDungeonInterior;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            // Loaded saves never re-nag — bind character and stop if already finished.
            active = false;
            hasStartPos = false;
            boundCharacter = string.Empty;
            TryBindCharacter();
            if (IsFinishedForCurrentCharacter())
                active = false;
        }

        void PlayerEnterExit_OnTransitionDungeonInterior(PlayerEnterExit.TransitionEventArgs args)
        {
            TryStartIfNeeded();
        }

        void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            TryBindCharacter();

            if (!active)
            {
                // New Jacari / new-game characters often start already inside Privateer's Hold
                // before the dungeon-transition event fires again.
                if (GameManager.Instance.IsPlayerInsideDungeon && !IsFinishedForCurrentCharacter())
                    TryStartIfNeeded();
                return;
            }

            if (GameManager.IsGamePaused)
                return;
            if (!IsHudTop())
                return;

            // Global skip: hold B, or tap Back
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxB))
            {
                if (holdBStart < 0f)
                    holdBStart = Time.unscaledTime;
                else if ((Time.unscaledTime - holdBStart) >= HoldBSkipSeconds)
                {
                    Complete(skipped: true);
                    return;
                }
            }
            else
            {
                holdBStart = -1f;
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxBack))
            {
                Complete(skipped: true);
                return;
            }

            AdvanceIfStepComplete();
        }

        void TryStartIfNeeded()
        {
            TryBindCharacter();
            if (IsFinishedForCurrentCharacter())
                return;
            if (!IsPrivateersHold())
                return;
            // Ephemeral Playtest Lab / Visual Showcase sessions: no guided tutorial card or toast
            // competing with the lab/showcase window after spawn.
            if (ModernQuestStateStore.IsEphemeralPreviewSession
                || PlaytestLabLauncher.OpenLabAfterSpawn
                || PlaytestLabLauncher.SuppressPrivateersHoldIntroOnce)
                return;

            active = true;
            step = Step.MoveLook;
            stepEnteredAt = Time.unscaledTime;
            hasStartPos = false;
            holdBStart = -1f;
            CaptureStartPos();
            ModernQuestToast.Show("Privateer's Hold — guided controls. Hold B or tap Skip to dismiss.", 4.2f);
        }

        void CaptureStartPos()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            startPos = GameManager.Instance.PlayerObject.transform.position;
            hasStartPos = true;
        }

        void AdvanceIfStepComplete()
        {
            switch (step)
            {
                case Step.MoveLook:
                    if (!hasStartPos)
                        CaptureStartPos();
                    if (hasStartPos && GameManager.Instance.PlayerObject != null)
                    {
                        float dist = Vector3.Distance(startPos, GameManager.Instance.PlayerObject.transform.position);
                        if (dist >= MoveMetersToAdvance || AndroidXboxGamepadAdapter.LeftStick.sqrMagnitude > 0.35f
                            && dist >= MoveMetersToAdvance * 0.55f)
                            AdvanceStep();
                    }
                    break;

                case Step.MeleeLock:
                    if (ModernMeleeController.HasPendingSwing
                        || AndroidXboxGamepadAdapter.RightTriggerDown
                        || AndroidXboxGamepadAdapter.RightTriggerHeld)
                        AdvanceStep();
                    break;

                case Step.MagicWheel:
                    if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxRB)
                        || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxLB)
                        || RadialWheelController.IsOpen
                        || (Time.unscaledTime - stepEnteredAt) >= Step3FallbackSeconds)
                        AdvanceStep();
                    break;

                case Step.InteractLoot:
                    if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
                        AdvanceStep();
                    break;

                case Step.MapWorld:
                    if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                        || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB)
                        || (Time.unscaledTime - stepEnteredAt) >= 12f)
                        Complete(skipped: false);
                    break;
            }
        }

        void AdvanceStep()
        {
            step = (Step)((int)step + 1);
            stepEnteredAt = Time.unscaledTime;
            holdBStart = -1f;
            if (step == Step.Done)
                Complete(skipped: false);
        }

        void Complete(bool skipped)
        {
            active = false;
            step = Step.Done;
            MarkFinished(skipped);
            if (skipped)
                ModernQuestToast.Show("Tutorial skipped — Adventurer's Guide remains in Pause.", 3.8f);
            else
                ModernQuestToast.Show("Tutorial complete — explore, talk, and check Quest Journal.", 4.2f);
        }

        void TryBindCharacter()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            string name = GameManager.Instance.PlayerEntity.Name;
            if (string.IsNullOrEmpty(name))
                name = "Unknown";
            if (boundCharacter == name)
                return;
            boundCharacter = name;
        }

        bool IsFinishedForCurrentCharacter()
        {
            if (string.IsNullOrEmpty(boundCharacter))
                return false;
            if (PlayerPrefs.GetInt(PrefsKey(boundCharacter), 0) != 0)
                return true;
            if (ModernQuestStateStore.Instance != null
                && (ModernQuestStateStore.Instance.HasTriggeredHook(HookDone)
                    || ModernQuestStateStore.Instance.HasTriggeredHook(HookSkipped)))
                return true;
            return false;
        }

        void MarkFinished(bool skipped)
        {
            if (string.IsNullOrEmpty(boundCharacter))
                TryBindCharacter();
            if (!string.IsNullOrEmpty(boundCharacter))
            {
                PlayerPrefs.SetInt(PrefsKey(boundCharacter), skipped ? 2 : 1);
                PlayerPrefs.Save();
            }
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.MarkHook(skipped ? HookSkipped : HookDone);
        }

        static string PrefsKey(string character)
        {
            return PrefsPrefix + character.Replace(' ', '_');
        }

        bool IsPrivateersHold()
        {
            try
            {
                var pee = GameManager.Instance.PlayerEnterExit;
                if (pee != null && pee.IsPlayerInsideDungeon && pee.Dungeon != null
                    && !string.IsNullOrEmpty(pee.Dungeon.Summary.LocationName))
                {
                    string n = pee.Dungeon.Summary.LocationName;
                    if (n.IndexOf("Privateer", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
                if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    string loc = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (!string.IsNullOrEmpty(loc)
                        && loc.IndexOf("Privateer", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            catch { /* dungeon summary may be mid-transition */ }
            return false;
        }

        static bool IsHudTop()
        {
            if (DaggerfallUI.UIManager == null)
                return true;
            var top = DaggerfallUI.UIManager.TopWindow;
            return top == null || top is DaggerfallHUD;
        }

        void OnGUI()
        {
            if (!active || step >= Step.Done)
                return;
            if (GameManager.Instance == null)
                return;
            if (GameManager.IsGamePaused)
                return;
            if (!IsHudTop())
                return;

            int idx = (int)step;
            if (idx < 0 || idx >= Titles.Length)
                return;

            float dpiScale = Mathf.Clamp(Screen.dpi > 1f ? Screen.dpi / 160f : 1f, 0.85f, 2.4f);
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float widthFrac = unfolded ? 0.58f : 0.86f;
            float heightFrac = unfolded ? 0.14f : 0.18f;

            if (titleStyle == null)
            {
                titleStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(0.98f, 0.88f, 0.45f) }
                };
                bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = true,
                    alignment = TextAnchor.UpperLeft,
                    fontStyle = FontStyle.Normal,
                    normal = { textColor = new Color(0.95f, 0.93f, 0.86f) }
                };
                hintStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = true,
                    alignment = TextAnchor.LowerLeft,
                    fontStyle = FontStyle.Italic,
                    normal = { textColor = new Color(0.7f, 0.72f, 0.68f, 0.95f) }
                };
            }

            titleStyle.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.018f : 0.022f) * Mathf.Min(dpiScale, 1.55f));
            bodyStyle.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.015f : 0.018f) * Mathf.Min(dpiScale, 1.55f));
            hintStyle.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.012f : 0.014f) * Mathf.Min(dpiScale, 1.55f));

            float w = Screen.width * widthFrac;
            float h = Mathf.Max(Screen.height * heightFrac, bodyStyle.fontSize * 5.2f);
            // Bottom card on folded phones; slightly raised on unfolded for thumb reach
            float y = unfolded ? Screen.height * 0.78f : Screen.height * 0.74f;
            Rect r = new Rect((Screen.width - w) * 0.5f, y, w, h);

            float border = Mathf.Max(2f, 2f * dpiScale);
            Color prev = GUI.color;

            GUI.color = new Color(0.92f, 0.75f, 0.28f, 0.95f);
            GUI.DrawTexture(new Rect(r.x - border, r.y - border, r.width + border * 2f, r.height + border * 2f), pixel);

            GUI.color = new Color(0.04f, 0.05f, 0.09f, 0.92f);
            GUI.DrawTexture(r, pixel);

            GUI.color = prev;
            float pad = 10f * dpiScale;
            Rect titleR = new Rect(r.x + pad, r.y + pad * 0.6f, r.width - pad * 2f, titleStyle.fontSize * 1.4f);
            Rect bodyR = new Rect(r.x + pad, titleR.yMax + 2f, r.width - pad * 2f, r.height * 0.55f);
            Rect hintR = new Rect(r.x + pad, r.yMax - hintStyle.fontSize * 2.2f - pad * 0.4f, r.width - pad * 2f - 70f, hintStyle.fontSize * 2.2f);

            GUI.Label(titleR, string.Format("Tutorial {0}/5 — {1}", idx + 1, Titles[idx]), titleStyle);
            GUI.Label(bodyR, Bodies[idx], bodyStyle);
            GUI.Label(hintR, "Hold B or tap Skip to dismiss", hintStyle);

            // Skip button
            float bw = 64f * Mathf.Min(dpiScale, 1.8f);
            float bh = 22f * Mathf.Min(dpiScale, 1.8f);
            Rect skipR = new Rect(r.xMax - pad - bw, r.yMax - pad - bh, bw, bh);
            GUI.color = new Color(0.15f, 0.16f, 0.2f, 0.95f);
            GUI.DrawTexture(skipR, pixel);
            GUI.color = new Color(0.92f, 0.75f, 0.28f, 0.9f);
            GUI.DrawTexture(new Rect(skipR.x, skipR.y, skipR.width, 1f), pixel);
            GUI.DrawTexture(new Rect(skipR.x, skipR.yMax - 1f, skipR.width, 1f), pixel);
            GUI.DrawTexture(new Rect(skipR.x, skipR.y, 1f, skipR.height), pixel);
            GUI.DrawTexture(new Rect(skipR.xMax - 1f, skipR.y, 1f, skipR.height), pixel);
            GUI.color = prev;

            var skipStyle = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter, fontSize = hintStyle.fontSize };
            if (GUI.Button(skipR, "Skip", skipStyle))
                Complete(skipped: true);
        }
    }
}

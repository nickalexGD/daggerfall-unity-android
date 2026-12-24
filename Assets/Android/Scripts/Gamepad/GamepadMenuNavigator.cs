// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
//
// Shared spatial D-pad / left-stick focus navigation for menu windows.
// One press → one focus move; axis-cone + row/column alignment scoring.

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Deterministic gamepad focus movement helpers used by UniversalMenuGamepadNav,
    /// VisualShowcaseWindow, and other menu navigators.
    /// </summary>
    public sealed class GamepadMenuNavigator
    {
        public const float StickDeadzone = 0.55f;
        public const float RepeatDelay = 0.32f;
        public const float RepeatRate = 0.14f;

        // Cone: candidate must be mostly along the requested axis (cos ~ 0.35 ≈ 70°)
        const float ConeDotMin = 0.35f;
        // Prefer same row/column when lateral offset is within this fraction of control size
        const float AlignBonus = 48f;
        const float LateralWeight = 0.55f;

        int heldDx;
        int heldDy;
        float nextNavTime;
        bool dpadWasHeld;

        /// <summary>
        /// Reads D-pad + left stick and returns a single cardinal step (dx, dy) with
        /// shared debounce so one physical press never double-jumps.
        /// </summary>
        public bool TryGetNavigationStep(out int dx, out int dy)
        {
            dx = 0;
            dy = 0;

            int padDx = 0;
            int padDy = 0;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadLeft)) padDx = -1;
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadRight)) padDx = 1;
            if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp)) padDy = -1;
            else if (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown)) padDy = 1;

            // Prefer pure cardinal: if both axes held on D-pad, keep the stronger edge-down axis
            if (padDx != 0 && padDy != 0)
            {
                bool xDown = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft)
                    || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight);
                bool yDown = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)
                    || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown);
                if (xDown && !yDown) padDy = 0;
                else if (yDown && !xDown) padDx = 0;
                else padDx = 0; // diagonal → prefer vertical for menus
            }

            Vector2 stick = AndroidXboxGamepadAdapter.LeftStick;
            int stickDx = 0;
            int stickDy = 0;
            if (stick.x <= -StickDeadzone) stickDx = -1;
            else if (stick.x >= StickDeadzone) stickDx = 1;
            // Stick up (positive Y) → focus moves up (smaller screen Y → dy negative)
            if (stick.y >= StickDeadzone) stickDy = -1;
            else if (stick.y <= -StickDeadzone) stickDy = 1;

            // Collapse stick diagonals to dominant axis
            if (stickDx != 0 && stickDy != 0)
            {
                if (Mathf.Abs(stick.x) >= Mathf.Abs(stick.y)) stickDy = 0;
                else stickDx = 0;
            }

            // D-pad wins over stick when both active
            int rawDx = padDx != 0 ? padDx : stickDx;
            int rawDy = padDy != 0 ? padDy : stickDy;

            bool anyHeld = rawDx != 0 || rawDy != 0;
            bool dpadEdge = AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown);

            float now = Time.unscaledTime;
            if (!anyHeld)
            {
                heldDx = heldDy = 0;
                dpadWasHeld = false;
                return false;
            }

            if (rawDx != heldDx || rawDy != heldDy)
            {
                // New direction — fire once immediately
                heldDx = rawDx;
                heldDy = rawDy;
                nextNavTime = now + RepeatDelay;
                dpadWasHeld = padDx != 0 || padDy != 0;
                dx = rawDx;
                dy = rawDy;
                return true;
            }

            // Same direction held — only repeat after delay (covers held D-pad and stick)
            // Ignore extra GetButtonDown frames that can fire from dual Input System / legacy paths
            if (dpadEdge && dpadWasHeld)
                return false;

            if (now >= nextNavTime)
            {
                nextNavTime = now + RepeatRate;
                dx = rawDx;
                dy = rawDy;
                return true;
            }

            return false;
        }

        public void Reset()
        {
            heldDx = heldDy = 0;
            nextNavTime = 0f;
            dpadWasHeld = false;
        }

        /// <summary>
        /// Moves focus to the nearest aligned control in the given cardinal direction.
        /// Does not wrap unless <paramref name="wrap"/> is true.
        /// </summary>
        public static BaseScreenComponent FindNext(
            IList<BaseScreenComponent> focusables,
            BaseScreenComponent focused,
            int dx,
            int dy,
            bool wrap = false)
        {
            if (focusables == null || focusables.Count == 0 || focused == null)
                return null;
            if (dx == 0 && dy == 0)
                return null;

            Vector2 origin = GetCenter(focused);
            Vector2 dir = new Vector2(dx, dy);
            BaseScreenComponent best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < focusables.Count; i++)
            {
                BaseScreenComponent candidate = focusables[i];
                if (candidate == null || candidate == focused || !candidate.Enabled)
                    continue;

                Vector2 c = GetCenter(candidate);
                Vector2 delta = c - origin;
                float dist = delta.magnitude;
                if (dist < 0.5f)
                    continue;

                Vector2 nd = delta / dist;
                float dot = Vector2.Dot(nd, dir);
                if (dot < ConeDotMin)
                    continue;

                float primary = dx != 0 ? Mathf.Abs(delta.x) : Mathf.Abs(delta.y);
                float lateral = dx != 0 ? Mathf.Abs(delta.y) : Mathf.Abs(delta.x);

                // Row/column alignment bonus when centers nearly share an axis
                float alignSize = dx != 0
                    ? Mathf.Max(focused.Size.y, candidate.Size.y) * 0.75f
                    : Mathf.Max(focused.Size.x, candidate.Size.x) * 0.75f;
                float score = primary + lateral * LateralWeight;
                if (lateral <= alignSize + 4f)
                    score -= AlignBonus;

                // Slight preference for closer primary distance
                score += (1f - dot) * 12f;

                if (score < bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best != null || !wrap)
                return best;

            // Wrap: pick farthest candidate still inside the cone in the opposite sense
            // (i.e. continue past the edge to the other side of the same row/column)
            bestScore = float.MinValue;
            for (int i = 0; i < focusables.Count; i++)
            {
                BaseScreenComponent candidate = focusables[i];
                if (candidate == null || candidate == focused || !candidate.Enabled)
                    continue;

                Vector2 c = GetCenter(candidate);
                Vector2 delta = c - origin;
                float lateral = dx != 0 ? Mathf.Abs(delta.y) : Mathf.Abs(delta.x);
                float alignSize = dx != 0
                    ? Mathf.Max(focused.Size.y, candidate.Size.y) * 0.9f
                    : Mathf.Max(focused.Size.x, candidate.Size.x) * 0.9f;
                if (lateral > alignSize + 8f)
                    continue;

                // Opposite side of travel direction
                float along = dx != 0 ? delta.x * dx : delta.y * dy;
                if (along >= -2f)
                    continue;

                // Most opposite = smallest along (most negative)
                if (along < bestScore || best == null)
                {
                    bestScore = along;
                    best = candidate;
                }
            }

            return best;
        }

        /// <summary>
        /// Index-based helper for simple button lists (Visual Showcase, etc.).
        /// </summary>
        public static int FindNextIndex(
            IList<BaseScreenComponent> focusables,
            int currentIndex,
            int dx,
            int dy,
            bool wrap = false)
        {
            if (focusables == null || focusables.Count == 0)
                return currentIndex;

            if (currentIndex < 0 || currentIndex >= focusables.Count)
                currentIndex = 0;

            BaseScreenComponent next = FindNext(focusables, focusables[currentIndex], dx, dy, wrap);
            if (next == null)
                return currentIndex;

            for (int i = 0; i < focusables.Count; i++)
            {
                if (focusables[i] == next)
                    return i;
            }
            return currentIndex;
        }

        public static Vector2 GetCenter(BaseScreenComponent c)
        {
            Rect r = c.Rectangle;
            return new Vector2(r.x + r.width * 0.5f, r.y + r.height * 0.5f);
        }
    }
}

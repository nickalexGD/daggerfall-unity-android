// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterface;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Soft lock-on via short LB tap: gently steers camera toward nearest living enemy in forward cone.
    /// Hold LB (>= HoldToggleSeconds) toggles HUDQuestTracker visibility without untracking.
    /// Menu LB bindings (previous tab/filter) are untouched — this only runs when HUD is top window.
    /// </summary>
    public class SoftLockOnController : MonoBehaviour
    {
        public const float MaxRange = 18f;
        public const float ConeDot = 0.35f; // ~70° half-angle-ish
        public const float YawLerp = 6.5f;
        public const float PitchLerp = 4.5f;
        /// <summary>Hold LB this long to toggle quest tracker instead of soft lock-on.</summary>
        public const float HoldToggleSeconds = 0.35f;

        public static SoftLockOnController Instance { get; private set; }
        public static DaggerfallEntityBehaviour LockedTarget { get; private set; }
        public static bool IsLocked { get { return LockedTarget != null; } }

        bool lbHeld;
        float lbHeldFor;
        bool holdToggleFired;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// True when this controller owns gameplay LB (quest-tracker hold + optional soft-lock)
        /// and Run should not fire from that button.
        /// </summary>
        public static bool SuppressCenterView
        {
            get { return AndroidXboxGamepadAdapter.IsGamepadConnected; }
        }

        void Update()
        {
            bool softLockEnabled = DaggerfallUnity.Settings != null
                && DaggerfallUnity.Settings.EnableSoftLockOn;

            if (!softLockEnabled)
                LockedTarget = null;

            if (GameManager.IsGamePaused || GameManager.Instance == null)
            {
                LockedTarget = null;
                ResetLbHold();
                return;
            }

            // Release when any non-HUD window is open (menus keep their own LB bindings).
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is UserInterfaceWindows.DaggerfallHUD))
                {
                    LockedTarget = null;
                    ResetLbHold();
                    return;
                }
            }

            // Always own gameplay LB for tracker hold-toggle; soft-lock only on short tap when enabled.
            if (AndroidXboxGamepadAdapter.IsGamepadConnected)
                UpdateLbTapVsHold(softLockEnabled);

            if (!softLockEnabled || LockedTarget == null)
                return;

            if (!IsValidTarget(LockedTarget))
            {
                LockedTarget = null;
                return;
            }

            SteerCamera(LockedTarget);
        }

        void UpdateLbTapVsHold(bool softLockEnabled)
        {
            bool held = AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxLB);

            if (held)
            {
                if (!lbHeld)
                {
                    lbHeld = true;
                    lbHeldFor = 0f;
                    holdToggleFired = false;
                }
                else
                {
                    lbHeldFor += Time.unscaledDeltaTime;
                }

                // Fire once per hold when the threshold is crossed.
                if (!holdToggleFired && lbHeldFor >= HoldToggleSeconds)
                {
                    holdToggleFired = true;
                    ToggleQuestTrackerVisibility();
                }
                return;
            }

            // Released.
            if (lbHeld)
            {
                // Short tap (< hold threshold, and hold-toggle did not fire) → soft lock-on.
                if (softLockEnabled && !holdToggleFired && lbHeldFor < HoldToggleSeconds)
                {
                    if (LockedTarget != null)
                        LockedTarget = null;
                    else
                        LockedTarget = FindBestTarget();
                }
            }

            ResetLbHold();
        }

        void ResetLbHold()
        {
            lbHeld = false;
            lbHeldFor = 0f;
            holdToggleFired = false;
        }

        static void ToggleQuestTrackerVisibility()
        {
            if (DaggerfallUI.Instance == null || DaggerfallUI.Instance.DaggerfallHUD == null)
                return;
            HUDQuestTracker tracker = DaggerfallUI.Instance.DaggerfallHUD.QuestTracker;
            if (tracker == null)
                return;

            bool nowHidden = tracker.ToggleUserHidden();
            DaggerfallUI.AddHUDText(nowHidden ? "Quest Tracker Hidden" : "Quest Tracker Shown", 1.6f);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        static bool IsValidTarget(DaggerfallEntityBehaviour behaviour)
        {
            if (behaviour == null || behaviour.Entity == null || behaviour.Entity.CurrentHealth <= 0)
                return false;
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return false;
            Vector3 to = behaviour.transform.position - cam.transform.position;
            if (to.magnitude > MaxRange + 2f)
                return false;

            // Soft LOS — break when geometry fully occludes the target
            RaycastHit hit;
            Vector3 dest = behaviour.transform.position + Vector3.up * 0.9f;
            if (Physics.Linecast(cam.transform.position, dest, out hit))
            {
                if (hit.transform != behaviour.transform && !hit.transform.IsChildOf(behaviour.transform))
                    return false;
            }

            return true;
        }

        static DaggerfallEntityBehaviour FindBestTarget()
        {
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return null;

            DaggerfallEntityBehaviour best = null;
            float bestScore = float.MaxValue;

            // Prefer reticle target if valid
            if (CombatFeedback.ReticleTarget != null && IsCandidate(CombatFeedback.ReticleTarget, cam, out bestScore))
                return CombatFeedback.ReticleTarget;

            // Use ActiveGameObjectDatabase — FindObjectsOfType allocs caused town street hitch spikes
            // (Nick playtest log: fpsMin 0.8–12, worstFrameMs up to 1313 in Daggerfall).
            foreach (var b in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (b == null)
                    continue;
                if (b.EntityType != EntityTypes.EnemyMonster && b.EntityType != EntityTypes.EnemyClass)
                    continue;
                float score;
                if (!IsCandidate(b, cam, out score))
                    continue;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = b;
                }
            }
            return best;
        }

        static bool IsCandidate(DaggerfallEntityBehaviour b, Camera cam, out float score)
        {
            score = float.MaxValue;
            if (b == null || b.Entity == null || b.Entity.CurrentHealth <= 0)
                return false;
            Vector3 to = b.transform.position + Vector3.up * 0.9f - cam.transform.position;
            float dist = to.magnitude;
            if (dist > MaxRange || dist < 0.4f)
                return false;
            float dot = Vector3.Dot(cam.transform.forward, to.normalized);
            if (dot < ConeDot)
                return false;
            score = dist * (1.35f - dot);
            return true;
        }

        void SteerCamera(DaggerfallEntityBehaviour target)
        {
            var look = GameManager.Instance.PlayerMouseLook;
            Camera cam = GameManager.Instance.MainCamera;
            if (look == null || cam == null || look.cursorActive)
                return;

            Vector3 aim = target.transform.position + Vector3.up * 0.85f;
            Vector3 dir = (aim - cam.transform.position).normalized;
            float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float targetPitch = -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;

            float yaw = Mathf.LerpAngle(look.Yaw, targetYaw, 1f - Mathf.Exp(-YawLerp * Time.unscaledDeltaTime));
            float pitch = Mathf.Lerp(look.Pitch, Mathf.Clamp(targetPitch, -85f, 85f), 1f - Mathf.Exp(-PitchLerp * Time.unscaledDeltaTime));
            look.SetFacing(yaw, pitch);
        }
    }
}

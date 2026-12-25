// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Soft lock-on via LB: gently steers camera toward nearest living enemy in forward cone.
    /// (R3 is Sneak in the Fold 8 Xbox layout; LB was freed when Sprint moved to L3.)
    /// </summary>
    public class SoftLockOnController : MonoBehaviour
    {
        public const float MaxRange = 18f;
        public const float ConeDot = 0.35f; // ~70° half-angle-ish
        public const float YawLerp = 6.5f;
        public const float PitchLerp = 4.5f;

        public static SoftLockOnController Instance { get; private set; }
        public static DaggerfallEntityBehaviour LockedTarget { get; private set; }
        public static bool IsLocked { get { return LockedTarget != null; } }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>True when soft-lock owns LB and Run should not fire from that button.</summary>
        public static bool SuppressCenterView
        {
            get
            {
                return DaggerfallUnity.Settings != null
                    && DaggerfallUnity.Settings.EnableSoftLockOn
                    && AndroidXboxGamepadAdapter.IsGamepadConnected;
            }
        }

        void Update()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableSoftLockOn)
            {
                LockedTarget = null;
                return;
            }

            if (GameManager.IsGamePaused || GameManager.Instance == null)
            {
                LockedTarget = null;
                return;
            }

            // Release when any non-HUD window is open
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is UserInterfaceWindows.DaggerfallHUD))
                {
                    LockedTarget = null;
                    return;
                }
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxLB))
            {
                if (LockedTarget != null)
                    LockedTarget = null;
                else
                    LockedTarget = FindBestTarget();
            }

            if (LockedTarget == null)
                return;

            if (!IsValidTarget(LockedTarget))
            {
                LockedTarget = null;
                return;
            }

            SteerCamera(LockedTarget);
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

            var mobiles = GameObject.FindObjectsOfType<DaggerfallEntityBehaviour>();
            foreach (var b in mobiles)
            {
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

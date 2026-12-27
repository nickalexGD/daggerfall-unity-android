// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Hit-stop, micro screen-shake, and directional damage arcs for Pass 1 combat feel.
    /// </summary>
    public class CombatJuiceController : MonoBehaviour
    {
        public static CombatJuiceController Instance { get; private set; }

        const float HitStopScale = 0.08f;
        const float HitStopMsMin = 0.035f;
        const float HitStopMsMax = 0.055f;

        float hitStopUntilRealtime;
        float savedTimeScale = 1f;
        bool hitStopActive;

        float shakeUntil;
        float shakeMagnitude;
        Vector3 shakeOffset;

        struct DamageArc
        {
            public float angleDeg;
            public float born;
            public float strength;
        }

        readonly List<DamageArc> arcs = new List<DamageArc>(8);
        readonly List<DamageArcSnapshot> arcSnapshotScratch = new List<DamageArcSnapshot>(8);
        public const float ArcLifetime = 0.8f;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            RestoreHitStop();
        }

        public static void OnPlayerDealtMeleeHit(int damage, bool critical)
        {
            if (Instance == null || damage <= 0)
                return;
            Instance.PlayOutgoingHit(damage, critical);
            AndroidHapticsController.OnMeleeHit(critical);
        }

        public static void OnPlayerTookDamage(Vector3 worldHitSource, int damage)
        {
            if (Instance == null || damage <= 0)
                return;
            Instance.PlayIncomingDamage(worldHitSource, damage);
            AndroidHapticsController.OnPlayerDamaged();
        }

        void PlayOutgoingHit(int damage, bool critical)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return;

            if (s.EnableCombatHitStop)
            {
                float ms = critical ? HitStopMsMax : Mathf.Lerp(HitStopMsMin, HitStopMsMax, Mathf.Clamp01(damage / 40f));
                BeginHitStop(ms);
            }

            if (s.EnableCombatScreenShake)
            {
                float mag = critical ? 0.045f : Mathf.Lerp(0.012f, 0.032f, Mathf.Clamp01(damage / 35f));
                BeginShake(mag, 0.12f);
            }
        }

        void PlayIncomingDamage(Vector3 worldHitSource, int damage)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null || !s.EnableDamageDirectionIndicators)
                return;

            Camera cam = GameManager.Instance != null ? GameManager.Instance.MainCamera : Camera.main;
            if (cam == null)
                return;

            Vector3 flat = worldHitSource - cam.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.001f)
                return;

            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f)
                return;
            forward.Normalize();

            float signed = Vector3.SignedAngle(forward, flat.normalized, Vector3.up);
            arcs.Add(new DamageArc
            {
                angleDeg = signed,
                born = Time.unscaledTime,
                strength = Mathf.Clamp01(damage / 30f),
            });
        }

        void BeginHitStop(float seconds)
        {
            if (GameManager.IsGamePaused || RadialWheelController.IsOpen)
                return;
            if (!hitStopActive)
            {
                savedTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
                hitStopActive = true;
            }
            Time.timeScale = HitStopScale;
            hitStopUntilRealtime = Time.realtimeSinceStartup + seconds;
        }

        void RestoreHitStop()
        {
            if (!hitStopActive)
                return;
            hitStopActive = false;
            if (!GameManager.IsGamePaused && !RadialWheelController.IsOpen)
                Time.timeScale = savedTimeScale > 0.001f ? savedTimeScale : 1f;
        }

        void BeginShake(float magnitude, float duration)
        {
            shakeMagnitude = magnitude;
            shakeUntil = Time.unscaledTime + duration;
        }

        void LateUpdate()
        {
            if (hitStopActive && Time.realtimeSinceStartup >= hitStopUntilRealtime)
                RestoreHitStop();

            ApplyShake();
            CullArcs();
        }

        void ApplyShake()
        {
            Camera cam = GameManager.Instance != null ? GameManager.Instance.MainCamera : null;
            if (cam == null)
                return;

            // Undo previous frame offset
            if (shakeOffset.sqrMagnitude > 0f)
            {
                cam.transform.localPosition -= shakeOffset;
                shakeOffset = Vector3.zero;
            }

            if (Time.unscaledTime >= shakeUntil || GameManager.IsGamePaused)
                return;

            float t = Mathf.Clamp01((shakeUntil - Time.unscaledTime) / 0.12f);
            shakeOffset = Random.insideUnitSphere * (shakeMagnitude * t);
            shakeOffset.z = 0f;
            cam.transform.localPosition += shakeOffset;
        }

        void CullArcs()
        {
            float now = Time.unscaledTime;
            for (int i = arcs.Count - 1; i >= 0; i--)
            {
                if (now - arcs[i].born > ArcLifetime)
                    arcs.RemoveAt(i);
            }
        }

        public IReadOnlyList<DamageArcSnapshot> GetArcSnapshots()
        {
            // Reuse scratch list — HUD polls this every frame; avoid per-poll GC.
            arcSnapshotScratch.Clear();
            float now = Time.unscaledTime;
            for (int i = 0; i < arcs.Count; i++)
            {
                float age = now - arcs[i].born;
                float alpha = 1f - Mathf.Clamp01(age / ArcLifetime);
                arcSnapshotScratch.Add(new DamageArcSnapshot
                {
                    AngleDeg = arcs[i].angleDeg,
                    Alpha = alpha * Mathf.Lerp(0.55f, 1f, arcs[i].strength),
                });
            }
            return arcSnapshotScratch;
        }

        public struct DamageArcSnapshot
        {
            public float AngleDeg;
            public float Alpha;
        }
    }
}

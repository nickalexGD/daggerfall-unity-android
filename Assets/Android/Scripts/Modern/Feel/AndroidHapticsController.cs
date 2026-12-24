// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections;
using UnityEngine;
using DaggerfallWorkshop.Game.MagicAndEffects;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Toggleable tactile feedback: Android Vibrator / VibrationEffect plus optional
    /// Bluetooth gamepad rumble via Unity Input System (compile-safe when unavailable).
    /// </summary>
    public class AndroidHapticsController : MonoBehaviour
    {
        public static AndroidHapticsController Instance { get; private set; }

        // Pulse profiles (ms / amplitude 1–255 for VibrationEffect)
        const long LightTapMs = 17;
        const int LightTapAmp = 48;

        const long CritPulseMs = 14;
        const int CritPulseAmp = 96;
        const float CritGap = 0.04f;

        const long SpellHumMs = 24;
        const int SpellHumAmp = 36;

        const long DamageThudMs = 42;
        const int DamageThudAmp = 110;

        EntityEffectManager boundEffects;
        Coroutine motorStopRoutine;
        float lastPulseRealtime;

        void Awake()
        {
            Instance = this;
        }

        void OnEnable()
        {
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
        }

        void OnDisable()
        {
            EnemyDeath.OnEnemyDeath -= OnEnemyDeath;
            UnbindEffects();
            StopControllerMotors();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            // Rebind when PlayerEffectManager appears / is replaced
            EntityEffectManager current = GameManager.Instance != null
                ? GameManager.Instance.PlayerEffectManager
                : null;
            if (current == boundEffects)
                return;
            UnbindEffects();
            boundEffects = current;
            if (boundEffects != null)
                boundEffects.OnCastReadySpell += OnCastReadySpell;
        }

        void UnbindEffects()
        {
            if (boundEffects != null)
            {
                boundEffects.OnCastReadySpell -= OnCastReadySpell;
                boundEffects = null;
            }
        }

        public static void OnMeleeHit(bool critical)
        {
            if (Instance == null)
                return;
            if (critical)
                Instance.PlayCritOrKill();
            else
                Instance.PlayLightTap();
        }

        public static void OnPlayerDamaged()
        {
            if (Instance == null)
                return;
            Instance.PlayDamageThud();
        }

        void OnEnemyDeath(object sender, System.EventArgs e)
        {
            PlayCritOrKill();
        }

        void OnCastReadySpell(EntityEffectBundle spell)
        {
            PlaySpellHum();
        }

        void PlayLightTap()
        {
            Pulse(LightTapMs, LightTapAmp, 0.18f, 0.08f);
        }

        void PlayCritOrKill()
        {
            if (!CanPulse())
                return;
            StartCoroutine(DoublePulse());
        }

        IEnumerator DoublePulse()
        {
            Pulse(CritPulseMs, CritPulseAmp, 0.35f, 0.22f);
            yield return new WaitForSecondsRealtime(CritGap);
            Pulse(CritPulseMs, CritPulseAmp, 0.28f, 0.16f);
        }

        void PlaySpellHum()
        {
            Pulse(SpellHumMs, SpellHumAmp, 0.12f, 0.06f);
        }

        void PlayDamageThud()
        {
            Pulse(DamageThudMs, DamageThudAmp, 0.45f, 0.28f);
        }

        bool CanPulse()
        {
            if (!ModernFeelSettings.EnableHaptics)
                return false;
            if (GameManager.IsGamePaused || RadialWheelController.IsOpen)
                return false;
            // Tiny debounce so overlapping events don't stack into a buzz
            if (Time.realtimeSinceStartup - lastPulseRealtime < 0.02f)
                return false;
            return true;
        }

        void Pulse(long durationMs, int amplitude, float padLow, float padHigh)
        {
            if (!CanPulse())
                return;
            lastPulseRealtime = Time.realtimeSinceStartup;

            TryAndroidVibrate(durationMs, amplitude);
            TryControllerRumble(padLow, padHigh, durationMs / 1000f);
        }

        static void TryAndroidVibrate(long durationMs, int amplitude)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    if (activity == null)
                        return;
                    using (var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                    {
                        if (vibrator == null)
                            return;

                        bool hasVibrator = true;
                        try { hasVibrator = vibrator.Call<bool>("hasVibrator"); } catch { /* older API */ }
                        if (!hasVibrator)
                            return;

                        int sdk = 0;
                        try
                        {
                            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                                sdk = version.GetStatic<int>("SDK_INT");
                        }
                        catch { sdk = 0; }

                        if (sdk >= 26)
                        {
                            using (var vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                            using (var effect = vibrationEffectClass.CallStatic<AndroidJavaObject>(
                                "createOneShot", durationMs, Mathf.Clamp(amplitude, 1, 255)))
                            {
                                vibrator.Call("vibrate", effect);
                            }
                        }
                        else
                        {
                            vibrator.Call("vibrate", durationMs);
                        }
                    }
                }
            }
            catch (System.Exception)
            {
                // Never crash on exotic OEM vibrator APIs
            }
#endif
        }

        void TryControllerRumble(float low, float high, float seconds)
        {
#if ENABLE_INPUT_SYSTEM
            try
            {
                Gamepad pad = Gamepad.current;
                if (pad == null)
                    return;
                pad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
                if (motorStopRoutine != null)
                    StopCoroutine(motorStopRoutine);
                motorStopRoutine = StartCoroutine(StopMotorsAfter(Mathf.Clamp(seconds, 0.02f, 0.12f)));
            }
            catch (System.Exception)
            {
                // Input System rumble unsupported on some platforms/backends
            }
#endif
        }

#if ENABLE_INPUT_SYSTEM
        IEnumerator StopMotorsAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            StopControllerMotors();
            motorStopRoutine = null;
        }
#endif

        void StopControllerMotors()
        {
#if ENABLE_INPUT_SYSTEM
            try
            {
                Gamepad pad = Gamepad.current;
                if (pad != null)
                    pad.SetMotorSpeeds(0f, 0f);
            }
            catch { /* ignore */ }
#endif
        }
    }
}

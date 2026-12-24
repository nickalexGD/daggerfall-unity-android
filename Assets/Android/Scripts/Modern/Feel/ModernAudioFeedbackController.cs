// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Procedural modern UI ticks/chimes plus subtle town/dungeon ambient beds.
    /// Zero external audio assets. Respects SoundVolume and pauses when muted/backgrounded.
    /// </summary>
    public class ModernAudioFeedbackController : MonoBehaviour
    {
        public static ModernAudioFeedbackController Instance { get; private set; }

        AudioSource uiSource;
        AudioSource ambientSource;
        AudioSource dripSource;

        AudioClip clipFocusTick;
        AudioClip clipConfirm;
        AudioClip clipBack;
        AudioClip clipDetent;
        AudioClip clipTownBreeze;
        AudioClip clipCaveAir;
        AudioClip clipWaterDrip;

        int lastRadialIndex = -1;
        bool lastRadialOpen;
        float nextDripAt;
        float ambientEvalAt;
        bool ambientTown;
        bool ambientDungeon;
        bool wasFocused = true;

        const float UiVolumeScale = 0.22f;
        const float AmbientVolumeScale = 0.045f;
        const float DripVolumeScale = 0.07f;

        void Awake()
        {
            Instance = this;

            uiSource = gameObject.AddComponent<AudioSource>();
            uiSource.playOnAwake = false;
            uiSource.loop = false;
            uiSource.spatialBlend = 0f;
            uiSource.priority = 64;

            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.playOnAwake = false;
            ambientSource.loop = true;
            ambientSource.spatialBlend = 0f;
            ambientSource.priority = 128;

            dripSource = gameObject.AddComponent<AudioSource>();
            dripSource.playOnAwake = false;
            dripSource.loop = false;
            dripSource.spatialBlend = 0f;
            dripSource.priority = 100;

            BuildClips();
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            DestroyClip(ref clipFocusTick);
            DestroyClip(ref clipConfirm);
            DestroyClip(ref clipBack);
            DestroyClip(ref clipDetent);
            DestroyClip(ref clipTownBreeze);
            DestroyClip(ref clipCaveAir);
            DestroyClip(ref clipWaterDrip);
        }

        void OnApplicationFocus(bool focused)
        {
            wasFocused = focused;
            if (!focused)
                SilenceAmbient();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
                SilenceAmbient();
        }

        void Update()
        {
            if (!ModernFeelSettings.EnableModernAudio)
            {
                SilenceAmbient();
                return;
            }

            float soundVol = DaggerfallUnity.Settings != null ? DaggerfallUnity.Settings.SoundVolume : 0f;
            if (soundVol <= 0.001f || !wasFocused || !Application.isFocused)
            {
                SilenceAmbient();
                return;
            }

            PollUiFeedback(soundVol);
            PollRadialDetent(soundVol);

            if (Time.unscaledTime >= ambientEvalAt)
            {
                ambientEvalAt = Time.unscaledTime + 0.8f;
                UpdateAmbientBed(soundVol);
            }

            if (ambientDungeon && dripSource != null && clipWaterDrip != null
                && Time.unscaledTime >= nextDripAt
                && !GameManager.IsGamePaused)
            {
                dripSource.PlayOneShot(clipWaterDrip, soundVol * DripVolumeScale);
                nextDripAt = Time.unscaledTime + Random.Range(7f, 18f);
            }
        }

        void PollUiFeedback(float soundVol)
        {
            if (GameManager.Instance == null)
                return;

            bool inMenu = false;
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                inMenu = top != null && !(top is DaggerfallHUD) && !(top is DaggerfallAutomapWindow);
            }

            if (!inMenu || !AndroidXboxGamepadAdapter.IsGamepadMode)
                return;

            // Soft parchment tick on focus move (D-pad / stick edges)
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadLeft)
                || AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadRight))
            {
                PlayUi(clipFocusTick, soundVol * UiVolumeScale * 0.85f);
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
                PlayUi(clipConfirm, soundVol * UiVolumeScale);
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxB))
                PlayUi(clipBack, soundVol * UiVolumeScale * 0.9f);
        }

        void PollRadialDetent(float soundVol)
        {
            bool open = RadialWheelController.IsOpen;
            if (open)
            {
                int idx = RadialWheelController.SelectedIndex;
                if (lastRadialOpen && idx != lastRadialIndex && lastRadialIndex >= 0)
                    PlayUi(clipDetent, soundVol * UiVolumeScale * 0.7f);
                lastRadialIndex = idx;
            }
            else
            {
                lastRadialIndex = -1;
            }
            lastRadialOpen = open;
        }

        void UpdateAmbientBed(float soundVol)
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame() || GameManager.IsGamePaused)
            {
                SilenceAmbient();
                return;
            }

            bool inDungeon = GameManager.Instance.IsPlayerInsideDungeon || GameManager.Instance.IsPlayerInsideCastle;
            bool inTownOutside = false;
            var gps = GameManager.Instance.PlayerGPS;
            if (!inDungeon && !GameManager.Instance.IsPlayerInside && gps != null)
                inTownOutside = gps.IsPlayerInTown(mustBeInLocationRect: true, mustBeOutside: true);

            if (inDungeon)
            {
                if (!ambientDungeon || ambientSource.clip != clipCaveAir)
                {
                    ambientSource.clip = clipCaveAir;
                    ambientSource.volume = soundVol * AmbientVolumeScale * 1.15f;
                    if (!ambientSource.isPlaying)
                        ambientSource.Play();
                }
                else
                {
                    ambientSource.volume = soundVol * AmbientVolumeScale * 1.15f;
                }
                ambientDungeon = true;
                ambientTown = false;
                if (nextDripAt < Time.unscaledTime)
                    nextDripAt = Time.unscaledTime + Random.Range(4f, 10f);
            }
            else if (inTownOutside)
            {
                if (!ambientTown || ambientSource.clip != clipTownBreeze)
                {
                    ambientSource.clip = clipTownBreeze;
                    ambientSource.volume = soundVol * AmbientVolumeScale;
                    if (!ambientSource.isPlaying)
                        ambientSource.Play();
                }
                else
                {
                    ambientSource.volume = soundVol * AmbientVolumeScale;
                }
                ambientTown = true;
                ambientDungeon = false;
            }
            else
            {
                SilenceAmbient();
            }
        }

        void SilenceAmbient()
        {
            ambientTown = false;
            ambientDungeon = false;
            if (ambientSource != null && ambientSource.isPlaying)
                ambientSource.Stop();
        }

        void PlayUi(AudioClip clip, float volume)
        {
            if (clip == null || uiSource == null)
                return;
            uiSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        void BuildClips()
        {
            clipFocusTick = SynthTick(0.028f, 920f, 0.35f, soft: true);
            clipConfirm = SynthChime(0.09f, 660f, 990f);
            clipBack = SynthSwoosh(0.085f, 240f, 110f);
            clipDetent = SynthTick(0.018f, 1400f, 0.28f, soft: true);
            clipTownBreeze = SynthNoiseBed(2.4f, lowPass: 0.18f, resonance: 0.04f, airy: true);
            clipCaveAir = SynthNoiseBed(2.8f, lowPass: 0.08f, resonance: 0.09f, airy: false);
            clipWaterDrip = SynthDrip(0.22f);
        }

        static void DestroyClip(ref AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
                clip = null;
            }
        }

        // --- Procedural synthesis (mono, 22.05 kHz) ---

        static AudioClip SynthTick(float seconds, float freq, float amp, bool soft)
        {
            int rate = 22050;
            int samples = Mathf.Max(32, Mathf.RoundToInt(seconds * rate));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = soft
                    ? Mathf.Exp(-t * 55f) * (1f - t / seconds)
                    : Mathf.Exp(-t * 70f);
                float wood = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.7f
                    + Mathf.Sin(2f * Mathf.PI * (freq * 0.5f) * t) * 0.3f;
                data[i] = wood * env * amp;
            }
            return ClipFrom("FeelTick", data, rate);
        }

        static AudioClip SynthChime(float seconds, float f1, float f2)
        {
            int rate = 22050;
            int samples = Mathf.Max(32, Mathf.RoundToInt(seconds * rate));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 18f) * (1f - 0.35f * t / seconds);
                float s = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f
                    + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.35f
                    + Mathf.Sin(2f * Mathf.PI * (f1 * 2f) * t) * 0.1f;
                data[i] = s * env * 0.4f;
            }
            return ClipFrom("FeelConfirm", data, rate);
        }

        static AudioClip SynthSwoosh(float seconds, float startHz, float endHz)
        {
            int rate = 22050;
            int samples = Mathf.Max(32, Mathf.RoundToInt(seconds * rate));
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float u = i / (float)(samples - 1);
                float freq = Mathf.Lerp(startHz, endHz, u);
                phase += 2f * Mathf.PI * freq / rate;
                float env = Mathf.Sin(Mathf.PI * u) * Mathf.Exp(-u * 1.2f);
                float noise = (Hash01(i * 17) * 2f - 1f) * 0.15f;
                data[i] = (Mathf.Sin(phase) * 0.7f + noise) * env * 0.32f;
            }
            return ClipFrom("FeelBack", data, rate);
        }

        static AudioClip SynthNoiseBed(float seconds, float lowPass, float resonance, bool airy)
        {
            int rate = 22050;
            int samples = Mathf.Max(64, Mathf.RoundToInt(seconds * rate));
            var data = new float[samples];
            float lp = 0f;
            float bp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float n = Hash01(i * 1103515245 + 12345) * 2f - 1f;
                // One-pole low-pass + light band resonance
                lp += lowPass * (n - lp);
                bp += resonance * (lp - bp);
                float tone = airy
                    ? lp * 0.75f + bp * 0.25f
                    : lp * 0.55f + bp * 0.45f + Mathf.Sin(i * 0.0011f) * 0.04f;
                // Seamless-ish loop edge fade
                float edge = 1f;
                int fade = rate / 10;
                if (i < fade) edge = i / (float)fade;
                else if (i > samples - fade) edge = (samples - i) / (float)fade;
                data[i] = tone * edge * 0.55f;
            }
            return ClipFrom(airy ? "FeelTownBreeze" : "FeelCaveAir", data, rate);
        }

        static AudioClip SynthDrip(float seconds)
        {
            int rate = 22050;
            int samples = Mathf.Max(32, Mathf.RoundToInt(seconds * rate));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 14f);
                float freq = Mathf.Lerp(1800f, 900f, Mathf.Clamp01(t * 8f));
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.35f;
            }
            return ClipFrom("FeelDrip", data, rate);
        }

        static AudioClip ClipFrom(string name, float[] data, int rate)
        {
            var clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Hash01(int x)
        {
            unchecked
            {
                uint n = (uint)x;
                n ^= n >> 16;
                n *= 0x7feb352du;
                n ^= n >> 15;
                n *= 0x846ca68bu;
                n ^= n >> 16;
                return (n & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }
}

// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using DaggerfallConnect;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Cohesive visual / acoustic themes mapped from <see cref="DFRegion.DungeonTypes"/>.
    /// Values are tuned for OLED readability (never pitch-black) and 1996 DF atmosphere.
    /// </summary>
    public enum DungeonThemeFamily
    {
        Crypt = 0,
        Stronghold = 1,
        Cave = 2,
        Arcane = 3,
        Nest = 4,
        Scorched = 5,
        Default = 6,
    }

    public struct DungeonThemeProfile
    {
        public DungeonThemeFamily Family;
        public Color FogColor;
        public float FogDensity;          // Exponential fog density
        public Color AmbientTint;         // Multiplied into dungeon ambient
        public float AmbientScale;        // Extra scale on top of Visual Preset ambient
        public Color TorchWarmth;         // Player torch / brazier tint nudge
        public AudioReverbPreset Reverb;
        public float ReverbDryLevel;      // 0..1 scale applied to filter dryLevel (-10000..0)
        public float ReverbRoom;          // 0..1 scale for room size feel
        public SoundClips[] AmbientClips;
        public string DisplayName;
    }

    public static class DungeonThemeProfiles
    {
        // OLED-safe fog colors — always retain a readable mid-value so walls stay legible
        static readonly Color CryptFog = new Color(0.12f, 0.14f, 0.18f);
        static readonly Color StrongholdFog = new Color(0.14f, 0.13f, 0.12f);
        static readonly Color CaveFog = new Color(0.10f, 0.13f, 0.12f);
        static readonly Color ArcaneFog = new Color(0.12f, 0.10f, 0.16f);
        static readonly Color NestFog = new Color(0.13f, 0.12f, 0.10f);
        static readonly Color ScorchedFog = new Color(0.16f, 0.10f, 0.08f);
        static readonly Color DefaultFog = new Color(0.11f, 0.11f, 0.12f);

        static readonly SoundClips[] CryptAmbient =
        {
            SoundClips.AmbientDripShort,
            SoundClips.AmbientDripLong,
            SoundClips.AmbientWindMoan,
            SoundClips.AmbientWindMoanDeep,
            SoundClips.AmbientGrind,
            SoundClips.SpookyLow,
            SoundClips.AmbientDoorClose,
        };

        static readonly SoundClips[] StrongholdAmbient =
        {
            SoundClips.AmbientWindMoan,
            SoundClips.AmbientGrind,
            SoundClips.AmbientDoorOpen,
            SoundClips.AmbientDoorClose,
            SoundClips.AmbientStrumming,
            SoundClips.AmbientWindBlow1,
            SoundClips.LongSlam,
        };

        static readonly SoundClips[] CaveAmbient =
        {
            SoundClips.AmbientDripShort,
            SoundClips.AmbientDripLong,
            SoundClips.AmbientDripShortHigh,
            SoundClips.AmbientDripLongHigh,
            SoundClips.AmbientWindMoanDeep,
            SoundClips.AmbientWindBlow1a,
            SoundClips.AmbientWaterBubbles,
        };

        static readonly SoundClips[] ArcaneAmbient =
        {
            SoundClips.AmbientWindMoan,
            SoundClips.AmbientStrumming,
            SoundClips.SpookyMid,
            SoundClips.SpookyHigh,
            SoundClips.AmbientGrind,
            SoundClips.AmbientDoorOpen,
            SoundClips.Bells,
        };

        static readonly SoundClips[] NestAmbient =
        {
            SoundClips.AmbientWindBlow1,
            SoundClips.AmbientWindBlow1b,
            SoundClips.AmbientDistantHowl,
            SoundClips.AmbientMonsterRoar,
            SoundClips.AmbientCreepyBirdCall,
            SoundClips.AmbientDripShort,
            SoundClips.AmbientWindMoan,
        };

        static readonly SoundClips[] ScorchedAmbient =
        {
            SoundClips.AmbientWindMoanDeep,
            SoundClips.AmbientWindBlow1,
            SoundClips.AmbientGrind,
            SoundClips.AmbientMonsterRoar,
            SoundClips.SpookyLow,
            SoundClips.AmbientDoorClose,
            SoundClips.Ignite,
        };

        public static DungeonThemeFamily FamilyFor(DFRegion.DungeonTypes type)
        {
            switch (type)
            {
                case DFRegion.DungeonTypes.Crypt:
                case DFRegion.DungeonTypes.Cemetery:
                case DFRegion.DungeonTypes.VampireHaunt:
                    return DungeonThemeFamily.Crypt;

                case DFRegion.DungeonTypes.RuinedCastle:
                case DFRegion.DungeonTypes.HumanStronghold:
                case DFRegion.DungeonTypes.OrcStronghold:
                case DFRegion.DungeonTypes.GiantStronghold:
                case DFRegion.DungeonTypes.BarbarianStronghold:
                    return DungeonThemeFamily.Stronghold;

                case DFRegion.DungeonTypes.NaturalCave:
                case DFRegion.DungeonTypes.Mine:
                case DFRegion.DungeonTypes.SpiderNest:
                case DFRegion.DungeonTypes.ScorpionNest:
                    return DungeonThemeFamily.Cave;

                case DFRegion.DungeonTypes.DesecratedTemple:
                case DFRegion.DungeonTypes.Coven:
                case DFRegion.DungeonTypes.Laboratory:
                    return DungeonThemeFamily.Arcane;

                case DFRegion.DungeonTypes.Prison:
                case DFRegion.DungeonTypes.HarpyNest:
                case DFRegion.DungeonTypes.DragonsDen:
                    return DungeonThemeFamily.Nest;

                case DFRegion.DungeonTypes.VolcanicCaves:
                    return DungeonThemeFamily.Scorched;

                default:
                    return DungeonThemeFamily.Default;
            }
        }

        public static DungeonThemeProfile Get(DFRegion.DungeonTypes type)
        {
            DungeonThemeFamily family = FamilyFor(type);
            switch (family)
            {
                case DungeonThemeFamily.Crypt:
                    return new DungeonThemeProfile
                    {
                        Family = family,
                        FogColor = CryptFog,
                        FogDensity = 0.0065f,
                        AmbientTint = new Color(0.55f, 0.62f, 0.78f),
                        AmbientScale = 0.95f,
                        TorchWarmth = new Color(1f, 0.72f, 0.45f),
                        Reverb = AudioReverbPreset.Cave,
                        ReverbDryLevel = 0.85f,
                        ReverbRoom = 0.55f,
                        AmbientClips = CryptAmbient,
                        DisplayName = "Crypt",
                    };

                case DungeonThemeFamily.Stronghold:
                    return new DungeonThemeProfile
                    {
                        Family = family,
                        FogColor = StrongholdFog,
                        FogDensity = 0.0045f,
                        AmbientTint = new Color(0.72f, 0.68f, 0.58f),
                        AmbientScale = 1.05f,
                        TorchWarmth = new Color(1f, 0.78f, 0.48f),
                        Reverb = AudioReverbPreset.Hallway,
                        ReverbDryLevel = 0.9f,
                        ReverbRoom = 0.45f,
                        AmbientClips = StrongholdAmbient,
                        DisplayName = "Stronghold",
                    };

                case DungeonThemeFamily.Cave:
                    return new DungeonThemeProfile
                    {
                        Family = family,
                        FogColor = CaveFog,
                        FogDensity = 0.0075f,
                        AmbientTint = new Color(0.50f, 0.62f, 0.55f),
                        AmbientScale = 0.9f,
                        TorchWarmth = new Color(1f, 0.7f, 0.4f),
                        Reverb = AudioReverbPreset.Cave,
                        ReverbDryLevel = 0.8f,
                        ReverbRoom = 0.75f,
                        AmbientClips = CaveAmbient,
                        DisplayName = "Cavern",
                    };

                case DungeonThemeFamily.Arcane:
                    return new DungeonThemeProfile
                    {
                        Family = family,
                        FogColor = ArcaneFog,
                        FogDensity = 0.0055f,
                        AmbientTint = new Color(0.62f, 0.52f, 0.85f),
                        AmbientScale = 1.0f,
                        TorchWarmth = new Color(0.85f, 0.7f, 1f),
                        Reverb = AudioReverbPreset.StoneCorridor,
                        ReverbDryLevel = 0.88f,
                        ReverbRoom = 0.6f,
                        AmbientClips = ArcaneAmbient,
                        DisplayName = "Arcane Hall",
                    };

                case DungeonThemeFamily.Nest:
                    return new DungeonThemeProfile
                    {
                        Family = family,
                        FogColor = NestFog,
                        FogDensity = 0.006f,
                        AmbientTint = new Color(0.68f, 0.58f, 0.48f),
                        AmbientScale = 0.92f,
                        TorchWarmth = new Color(1f, 0.65f, 0.35f),
                        Reverb = AudioReverbPreset.Hallway,
                        ReverbDryLevel = 0.86f,
                        ReverbRoom = 0.5f,
                        AmbientClips = NestAmbient,
                        DisplayName = "Nest",
                    };

                case DungeonThemeFamily.Scorched:
                    return new DungeonThemeProfile
                    {
                        Family = family,
                        FogColor = ScorchedFog,
                        FogDensity = 0.008f,
                        AmbientTint = new Color(0.85f, 0.45f, 0.32f),
                        AmbientScale = 1.0f,
                        TorchWarmth = new Color(1f, 0.55f, 0.25f),
                        Reverb = AudioReverbPreset.Cave,
                        ReverbDryLevel = 0.82f,
                        ReverbRoom = 0.7f,
                        AmbientClips = ScorchedAmbient,
                        DisplayName = "Scorched Ruin",
                    };

                default:
                    return new DungeonThemeProfile
                    {
                        Family = DungeonThemeFamily.Default,
                        FogColor = DefaultFog,
                        FogDensity = 0.005f,
                        AmbientTint = new Color(0.65f, 0.65f, 0.65f),
                        AmbientScale = 1f,
                        TorchWarmth = new Color(1f, 0.72f, 0.42f),
                        Reverb = AudioReverbPreset.Hallway,
                        ReverbDryLevel = 0.9f,
                        ReverbRoom = 0.5f,
                        AmbientClips = CryptAmbient,
                        DisplayName = "Dungeon",
                    };
            }
        }

        /// <summary>
        /// Scales theme fog/ambient for Visual Presets: Moody = full, Crisp = cleaner/brighter, Classic = minimal.
        /// </summary>
        public static void ApplyPresetScale(ref DungeonThemeProfile profile)
        {
            var s = DaggerfallUnity.Settings;
            if (s == null)
                return;

            // Classic DOS — nearly vanilla black fog, minimal tint
            if (s.RetroRenderingMode > 0)
            {
                profile.FogDensity *= 0.35f;
                profile.FogColor = Color.Lerp(profile.FogColor, Color.black, 0.7f);
                profile.AmbientTint = Color.Lerp(profile.AmbientTint, Color.white, 0.7f);
                profile.AmbientScale = 1f;
                return;
            }

            // Moody — richer atmosphere (vignette + strong bloom signature)
            if (s.VignetteEnable && s.BloomEnable && s.BloomIntensity >= 1.2f)
            {
                profile.FogDensity *= 1.25f;
                profile.AmbientScale *= 0.92f;
                return;
            }

            // Crisp — cleaner / brighter
            profile.FogDensity *= 0.55f;
            profile.FogColor = Color.Lerp(profile.FogColor, new Color(0.22f, 0.22f, 0.24f), 0.35f);
            profile.AmbientScale *= 1.2f;
            profile.AmbientTint = Color.Lerp(profile.AmbientTint, Color.white, 0.25f);
        }
    }
}

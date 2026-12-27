// Project:         Daggerfall Unity (Android)
// Unlit world-locked sky cylinder/dome. Fog off, ZWrite off so the main
// Depth-clear camera keeps far-plane depth for excludeSkybox deferred fog.
//
// Seamless 360°: azimuth wrap uses soft east/west crossfades (no hard ±π
// discontinuity), explicit LOD avoids atan2 mip seams, and high elevation
// blends toward an azimuth-averaged zenith cap so looking straight up never
// shows radial pinching — for day, night, dawn/dusk, and every weather sky.
Shader "Daggerfall/SkyCylinder"
{
    Properties
    {
        _WestTex ("West Hemisphere", 2D) = "black" {}
        _EastTex ("East Hemisphere", 2D) = "black" {}
        _Tint ("Tint", Color) = (0.5, 0.5, 0.5, 1)
        _ColorScale ("Color Scale", Float) = 1
        _ZenithColor ("Zenith Color", Color) = (0.2, 0.3, 0.5, 1)
        _HorizonColor ("Horizon Color", Color) = (0.3, 0.3, 0.35, 1)
        _BandPitchDeg ("Texture Band Pitch (deg)", Float) = 55
        _UvInset ("UV Inset", Float) = 0.001
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "ForceNoShadowCasting" = "True"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Lighting Off
            Cull Off
            ZWrite Off
            ZTest Always
            Fog { Mode Off }
            Blend Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _WestTex;
            sampler2D _EastTex;
            float4 _WestTex_TexelSize;
            float4 _EastTex_TexelSize;
            fixed4 _Tint;
            float _ColorScale;
            fixed4 _ZenithColor;
            fixed4 _HorizonColor;
            float _BandPitchDeg;
            float _UvInset;

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 world = mul(unity_ObjectToWorld, v.vertex);
                o.worldPos = world.xyz;
                o.pos = mul(UNITY_MATRIX_VP, world);
                return o;
            }

            // Screen-stable LOD from pitch only (yaw is discontinuous at ±π).
            float SkyLod(float pitch, float4 texelSize)
            {
                float dp = max(fwidth(pitch), 1e-5);
                float texH = max(1.0 / max(texelSize.y, 1e-5), 1.0);
                float band = radians(max(_BandPitchDeg, 1.0));
                float lod = log2(max(dp * texH / max(band, 1e-3), 1.0));
                return clamp(lod, 0.0, 4.0);
            }

            fixed4 SampleHemisphereLod(sampler2D tex, float4 texelSize, float u, float v, float lod)
            {
                return tex2Dlod(tex, float4(u, v, 0, lod));
            }

            // 8-tap azimuth average of a constant-V ring (kills polar pinch).
            fixed4 SampleAzimuthAverage(sampler2D tex, float4 texelSize, float v, float lod, float inset)
            {
                fixed4 avg = 0;
                // Equal spacing across the hemisphere U range (inset..1-inset).
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.0625), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.1875), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.3125), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.4375), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.5625), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.6875), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.8125), v, lod);
                avg += SampleHemisphereLod(tex, texelSize, lerp(inset, 1.0 - inset, 0.9375), v, lod);
                return avg * 0.125;
            }

            // Multi-row azimuth average: blur vertically a few texels so a hard
            // cloud-band edge never forms a bright polar ring under de-pinch.
            fixed4 SampleSmoothRing(sampler2D tex, float4 texelSize, float v, float lod, float inset)
            {
                float dv = max(texelSize.y, 1e-4) * 2.0;
                float v0 = saturate(v);
                float v1 = saturate(v - dv);
                float v2 = saturate(v - dv * 2.0);
                fixed4 avg = SampleAzimuthAverage(tex, texelSize, v0, lod, inset);
                avg += SampleAzimuthAverage(tex, texelSize, v1, lod + 0.25, inset);
                avg += SampleAzimuthAverage(tex, texelSize, v2, lod + 0.5, inset);
                return avg * (1.0 / 3.0);
            }

            fixed4 SampleHemisphere(sampler2D tex, float4 texelSize, float u, float pitch, float band, float inset)
            {
                float lod = SkyLod(pitch, texelSize);
                float vNorm = saturate(pitch / max(band, 1e-4));
                float v = lerp(inset, 1.0 - inset, vNorm);
                float vTop = 1.0 - inset;
                float vBot = inset;

                fixed4 col;

                if (pitch >= 0.0)
                {
                    // Inside the classic panorama band: sample normally.
                    col = SampleHemisphereLod(tex, texelSize, u, v, lod);

                    // Above the band: hold the top row (azimuth still varies —
                    // de-pinch below replaces this before spokes show).
                    if (pitch > band)
                    {
                        col = SampleHemisphereLod(tex, texelSize, u, vTop, lod);
                    }

                    // Zenith de-pinch for EVERY sky texture (day/night/weather):
                    // Overcast mottled cloud bands amplify polar UV pinch into a dark
                    // grey swirl. Kill azimuth earlier (~18°), fully smooth by ~50°,
                    // and hold a solid dual-hemisphere zenith cap from ~55° to 90° so
                    // looking straight up never shows UV-converging cloud spokes.
                    float elev01 = saturate(pitch / UNITY_HALF_PI);
                    float pinch = smoothstep(0.20, 0.55, elev01); // ~18° → ~50°
                    if (pinch > 1e-4)
                    {
                        float vRing = (pitch > band) ? vTop : v;
                        fixed4 ringAvg = SampleSmoothRing(tex, texelSize, vRing, lod + 0.5, inset);
                        fixed4 topAvg = SampleSmoothRing(tex, texelSize, vTop, lod + 0.75, inset);

                        // Morph ring → top average → solid zenith well before the pole.
                        float toTop = smoothstep(0.28, 0.50, elev01);
                        float toSolid = smoothstep(0.40, 0.62, elev01); // full cap by ~56°
                        fixed4 depinched = lerp(ringAvg, topAvg, toTop);
                        depinched = lerp(depinched, _ZenithColor, toSolid);
                        col = lerp(col, depinched, pinch);
                    }
                }
                else
                {
                    // Soft ground/horizon skirt below the texture bottom.
                    fixed4 bot = SampleHemisphereLod(tex, texelSize, u, vBot, lod);
                    float t = saturate((-pitch) / 0.40); // ~23°
                    t = t * t * (3.0 - 2.0 * t);
                    // Also kill azimuth variation looking straight down.
                    float nadir = smoothstep(0.35, 0.95, saturate((-pitch) / UNITY_HALF_PI));
                    fixed4 botAvg = SampleSmoothRing(tex, texelSize, vBot, lod + 0.5, inset);
                    bot = lerp(bot, botAvg, nadir);
                    col = lerp(bot, _HorizonColor, max(t, nadir * 0.85));
                }

                return col;
            }

            // Map yaw [0..π] → U for a single hemisphere (west uses +yaw, east uses -yaw).
            float HemisphereU(float yawAbs, float inset)
            {
                return lerp(inset, 1.0 - inset, saturate(yawAbs / UNITY_PI));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Direction from camera through the sky shell (mesh is camera-centered).
                float3 dir = normalize(i.worldPos - _WorldSpaceCameraPos);

                // Unity yaw: 0 = +Z. Classic DFU seam (east|west) sits on +Z / -Z.
                float yaw = atan2(dir.x, dir.z); // -PI .. PI
                float pitch = asin(clamp(dir.y, -1.0, 1.0));
                float inset = max(_UvInset, 1e-4);
                float band = radians(max(_BandPitchDeg, 1.0));

                // Mirror classic DrawTexture layout at yaw 0:
                // screen-center seam, west on +yaw (toward +X), east on -yaw (toward -X).
                float yawAbs = abs(yaw);
                float uWest = HemisphereU(yawAbs, inset);
                // East hemisphere U runs the opposite way so edges meet at yaw 0 and ±π.
                float uEast = HemisphereU(UNITY_PI - yawAbs, inset);

                fixed4 westCol = SampleHemisphere(_WestTex, _WestTex_TexelSize, uWest, pitch, band, inset);
                fixed4 eastCol = SampleHemisphere(_EastTex, _EastTex_TexelSize, uEast, pitch, band, inset);

                // Soft crossfade across both classic seams (yaw≈0 and yaw≈±π) so
                // the atan2 wrap never produces a hard column or mip flicker.
                // Near zenith the two sides already converge via de-pinch.
                float seam0 = 1.0 - smoothstep(0.0, 0.12, yawAbs);                 // front (+Z)
                float seamPi = smoothstep(UNITY_PI - 0.12, UNITY_PI, yawAbs);       // back (−Z)
                float seam = max(seam0, seamPi);
                // Widen the blend slightly at high elevation where U compresses.
                float elev01 = saturate(abs(pitch) / UNITY_HALF_PI);
                seam = saturate(seam + elev01 * 0.35);

                // Above ~45° both hemispheres are already solid/_averaged — just
                // average them so the east/west zenith colors meet seamlessly
                // (prevents dual-hemi mottled swirl on overcast zenith caps).
                float polarMerge = smoothstep(0.40, 0.58, elev01);
                seam = saturate(seam + polarMerge);

                fixed4 hemi = (yaw >= 0.0) ? westCol : eastCol;
                fixed4 texCol = lerp(hemi, 0.5 * (westCol + eastCol), seam);

                // Match legacy Graphics.DrawTexture tint (0.5 grey = identity).
                fixed3 rgb = texCol.rgb * (_Tint.rgb * 2.0) * _ColorScale;
                return fixed4(rgb, 1);
            }
            ENDCG
        }
    }

    FallBack Off
}

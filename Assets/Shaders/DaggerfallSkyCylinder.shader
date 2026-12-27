// Project:         Daggerfall Unity (Android)
// Unlit world-locked sky cylinder/dome. Fog off, ZWrite off so the main
// Depth-clear camera keeps far-plane depth for excludeSkybox deferred fog.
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
            #pragma target 2.0
            #include "UnityCG.cginc"

            sampler2D _WestTex;
            sampler2D _EastTex;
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

            fixed4 SampleHemisphere(sampler2D tex, float u, float pitch, float band, float inset)
            {
                float vNorm = saturate(pitch / band);
                float v = lerp(inset, 1.0 - inset, vNorm);
                fixed4 col = tex2D(tex, float2(u, v));

                if (pitch > band)
                {
                    // Smooth zenith blend so looking straight up never shows a hard rim.
                    float t = saturate((pitch - band) / max(1e-3, (UNITY_HALF_PI - band)));
                    t = t * t * (3.0 - 2.0 * t);
                    fixed4 top = tex2D(tex, float2(u, 1.0 - inset));
                    col = lerp(top, _ZenithColor, t);
                }
                else if (pitch < 0.0)
                {
                    // Soft ground/horizon skirt below the texture bottom.
                    float t = saturate((-pitch) / 0.40); // ~23°
                    t = t * t * (3.0 - 2.0 * t);
                    fixed4 bot = tex2D(tex, float2(u, inset));
                    col = lerp(bot, _HorizonColor, t);
                }

                return col;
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
                float u;
                fixed4 texCol;
                if (yaw >= 0.0)
                {
                    u = lerp(inset, 1.0 - inset, saturate(yaw / UNITY_PI));
                    texCol = SampleHemisphere(_WestTex, u, pitch, band, inset);
                }
                else
                {
                    u = lerp(inset, 1.0 - inset, saturate(1.0 + yaw / UNITY_PI));
                    texCol = SampleHemisphere(_EastTex, u, pitch, band, inset);
                }

                // Match legacy Graphics.DrawTexture tint (0.5 grey = identity).
                fixed3 rgb = texCol.rgb * (_Tint.rgb * 2.0) * _ColorScale;
                return fixed4(rgb, 1);
            }
            ENDCG
        }
    }

    FallBack Off
}

// Project:         Daggerfall Unity
// Copyright:       Copyright (C) 2009-2016 Gavin Clayton
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)
// Web Site:        http://www.dfworkshop.net
// Contact:         Gavin Clayton (interkarma@dfworkshop.net)
// Project Page:    https://github.com/Interkarma/daggerfall-unity

Shader "Daggerfall/BillboardBatch" {
	// Efficient transparent-cutout styled billboard batch.
	// NOTES:
	//  - Use this shader for best billboard performance.
	//  - Does not work with VertexLit path.
	Properties {
		_Color("Color", Color) = (1,1,1,1)
		_Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
		_MainTex("Albedo Map", 2D) = "white" {}
		_BumpMap("Normal Map", 2D) = "bump" {}
		_EmissionMap("Emission Map", 2D) = "white" {}
		_EmissionColor("Emission Color", Color) = (0,0,0)
		_UpVector ("Up Vector (XYZ)", Vector) = (0,1,0,0)
	}
	SubShader {
		Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
		LOD 200
		
		CGPROGRAM
		#pragma target 3.0
		#pragma surface surf Lambert alphatest:_Cutoff vertex:vert addshadow

		half4 _Color;
		sampler2D _MainTex;
		sampler2D _BumpMap;
		sampler2D _EmissionMap;
		half4 _EmissionColor;
		float3 _UpVector;

		struct Input {
			float2 uv_MainTex;
			float2 uv_BumpMap;
			float2 uv_EmissionMap;
		};

		void vert (inout appdata_full v)
		{
			// Cylindrical facing toward camera position in object space.
			// Batch meshes may be translated, so convert the camera into object space
			// before subtracting the (object-space) billboard centre vertex.
			float3 camObjPos = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1.0)).xyz;
			float3 toCam = camObjPos - v.vertex.xyz;
			// Flatten along up so yaw-only (cylindrical) facing — no pitch tilt
			toCam -= _UpVector * dot(toCam, _UpVector);
			float toCamLenSq = dot(toCam, toCam);
			// Fallback keeps original camera-forward when coincident with the sprite
			float3 viewDirection = (toCamLenSq > 0.0001)
				? toCam * rsqrt(toCamLenSq)
				: UNITY_MATRIX_V._m02_m12_m22;
			// Same cross order as the original UNITY_MATRIX_V path to preserve winding
			float3 rightVector = normalize(cross(viewDirection, _UpVector));

			// Normal from cylindrical view dir (keeps lighting stable when panning in place)
			// Preserves the original half-up + forward lighting character
			v.normal = normalize(viewDirection + _UpVector);

			// Offset vertices based on corners scaled by size
			v.vertex.xyz += rightVector * (v.tangent.z - 0.5) * v.tangent.x;
			v.vertex.xyz += _UpVector * (v.tangent.w - 0.5) * v.tangent.y;
		}

		void surf (Input IN, inout SurfaceOutput o)
		{
			half4 albedo = tex2D(_MainTex, IN.uv_MainTex) * _Color;
			half3 emission = tex2D(_EmissionMap, IN.uv_EmissionMap).rgb * _EmissionColor;
			o.Albedo = albedo.rgb - emission; // Emission cancels out other lights
			o.Alpha = albedo.a;
			o.Normal = UnpackNormal(tex2D(_BumpMap, IN.uv_BumpMap));
			o.Emission = emission;
		}
		ENDCG
	} 
	FallBack "Transparent/VertexLit"
}
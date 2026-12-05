Shader "Custom/HK416MetalPBR"
{
    Properties
    {
        _Color ("Base Color", Color) = (0.14, 0.145, 0.155, 1.0)
        _MainTex ("Albedo / Grain Tex", 2D) = "white" {}
        _BumpMap ("Detail Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 0.35
        _Metallic ("Metallic", Range(0.0, 1.0)) = 0.85
        _Smoothness ("Smoothness", Range(0.05, 0.98)) = 0.55
        _WearAmount ("Edge Wear", Range(0.0, 1.0)) = 0.12
        _HighlightColor ("Highlight Color", Color) = (1.0, 0.68, 0.15, 1.0)
        _HighlightStrength ("Highlight Strength", Range(0.0, 2.0)) = 0.0
        _EmissionColor ("Emission Color", Color) = (0.0, 0.0, 0.0, 1.0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                float3 worldTangent : TEXCOORD3;
                float3 worldBitangent : TEXCOORD4;
            };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            sampler2D _BumpMap;
            float4 _BumpMap_ST;

            fixed4 _Color;
            float _BumpScale;
            float _Metallic;
            float _Smoothness;
            float _WearAmount;
            fixed4 _HighlightColor;
            float _HighlightStrength;
            fixed4 _EmissionColor;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 wn = UnityObjectToWorldNormal(v.normal);
                float3 wt = UnityObjectToWorldDir(v.tangent.xyz);
                float signT = v.tangent.w * unity_WorldTransformParams.w;
                float3 wb = cross(wn, wt) * signT;
                o.worldNormal = wn;
                o.worldTangent = wt;
                o.worldBitangent = wb;
                return o;
            }

            float DistributionGGX(float NdotH, float roughness)
            {
                float a = roughness * roughness;
                float a2 = a * a;
                float denom = (NdotH * NdotH) * (a2 - 1.0) + 1.0;
                return a2 / max(3.14159265 * denom * denom, 0.0001);
            }

            float GeometrySchlick(float NdotX, float k)
            {
                return NdotX / max(NdotX * (1.0 - k) + k, 0.0001);
            }

            float3 FresnelSchlick(float cosTheta, float3 F0)
            {
                return F0 + (1.0 - F0) * pow(saturate(1.0 - cosTheta), 5.0);
            }

            float3 EvalStudioLight(float3 N, float3 V, float3 L, float3 lightCol, float3 albedo, float3 F0, float metallic, float roughness)
            {
                float NdotL = saturate(dot(N, L));
                if (NdotL <= 0.0) return float3(0.0, 0.0, 0.0);

                float3 H = normalize(L + V);
                float NdotV = max(dot(N, V), 0.001);
                float NdotH = saturate(dot(N, H));
                float HdotV = saturate(dot(H, V));

                float D = DistributionGGX(NdotH, roughness);
                float k = (roughness + 1.0);
                k = (k * k) * 0.125;
                float G = GeometrySchlick(NdotV, k) * GeometrySchlick(NdotL, k);
                float3 F = FresnelSchlick(HdotV, F0);

                float3 spec = (D * G * F) / max(4.0 * NdotV * NdotL, 0.001);
                float3 kD = (1.0 - F) * (1.0 - metallic);
                float3 diff = kD * albedo / 3.14159265;
                return (diff + spec) * lightCol * NdotL;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 texCol = tex2D(_MainTex, i.uv).rgb;
                float3 baseAlbedo = _Color.rgb * texCol;

                float3 tNormal = UnpackNormal(tex2D(_BumpMap, i.uv * _BumpMap_ST.xy + _BumpMap_ST.zw));
                tNormal.xy *= _BumpScale;
                tNormal = normalize(tNormal);

                float3 wn = normalize(i.worldNormal);
                float3 wt = length(i.worldTangent) > 0.001 ? normalize(i.worldTangent) : float3(1, 0, 0);
                float3 wb = length(i.worldBitangent) > 0.001 ? normalize(i.worldBitangent) : normalize(cross(wn, wt));
                float3 N = normalize(wt * tNormal.x + wb * tNormal.y + wn * tNormal.z);

                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float NdotV = saturate(dot(N, V));

                // Subtle machined edge wear along grazing angles and micro-variation
                float edgeCurvature = pow(1.0 - NdotV, 3.2);
                float wearMask = saturate(edgeCurvature * _WearAmount * 1.8);
                float3 albedo = lerp(baseAlbedo, float3(0.56, 0.58, 0.61), wearMask * 0.45);
                float metallic = saturate(_Metallic + wearMask * 0.12);
                float smoothness = saturate(_Smoothness + wearMask * 0.15);
                float roughness = clamp(1.0 - smoothness, 0.06, 0.96);

                float3 F0 = lerp(float3(0.04, 0.04, 0.04), albedo, metallic);

                // 3-point gunsmith studio lighting (Key warm overhead, Cool side fill, Rear rim)
                float3 Lkey = normalize(float3(0.45, 0.85, -0.35));
                float3 Lfill = normalize(float3(-0.70, 0.35, -0.55));
                float3 Lrim = normalize(float3(0.10, 0.45, 0.88));

                float3 Lo = float3(0.0, 0.0, 0.0);
                Lo += EvalStudioLight(N, V, Lkey, float3(2.85, 2.75, 2.60), albedo, F0, metallic, roughness);
                Lo += EvalStudioLight(N, V, Lfill, float3(0.85, 1.05, 1.35), albedo, F0, metallic, roughness);
                Lo += EvalStudioLight(N, V, Lrim, float3(1.45, 1.55, 1.75), albedo, F0, metallic, roughness);

                // Studio hemisphere + procedural reflection lobe
                float3 R = reflect(-V, N);
                float skyT = saturate(R.y * 0.5 + 0.5);
                float3 envColor = lerp(float3(0.06, 0.07, 0.09), float3(0.42, 0.46, 0.54), skyT);
                float envSpecPeak = pow(saturate(R.y), lerp(24.0, 2.0, roughness));
                envColor += float3(0.65, 0.68, 0.72) * envSpecPeak * (1.0 - roughness * 0.7);
                float3 Fenv = FresnelSchlick(NdotV, F0);
                float3 ambientDiff = albedo * (1.0 - metallic) * lerp(float3(0.08, 0.09, 0.11), float3(0.22, 0.25, 0.30), N.y * 0.5 + 0.5);
                float3 ambientSpec = envColor * Fenv * lerp(0.95, 0.25, roughness);

                float3 color = Lo + ambientDiff + ambientSpec + _EmissionColor.rgb;

                // Selection / Disassembly highlight Fresnel rim
                if (_HighlightStrength > 0.001)
                {
                    float rimGlow = pow(1.0 - NdotV, 2.1) * 0.85 + 0.18;
                    color += _HighlightColor.rgb * (rimGlow * _HighlightStrength);
                }

                // Soft ACES-like mobile tone curve
                color = color / (color + float3(0.85, 0.85, 0.85)) * 1.15;
                return fixed4(saturate(color), 1.0);
            }
            ENDCG
        }
    }
}
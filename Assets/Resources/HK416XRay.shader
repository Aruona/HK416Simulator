Shader "Custom/HK416XRay"
{
    Properties
    {
        _Color ("Tint Color", Color) = (0.18, 0.55, 0.85, 0.22)
        _RimColor ("Fresnel Rim Color", Color) = (0.35, 0.85, 1.0, 1.0)
        _Alpha ("Opacity", Range(0.0, 1.0)) = 0.22
        _FresnelPower ("Fresnel Power", Range(0.5, 6.0)) = 2.4
        _Emission ("Emission Boost", Range(0.0, 3.0)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        LOD 150
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back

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
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            fixed4 _Color;
            fixed4 _RimColor;
            float _Alpha;
            float _FresnelPower;
            float _Emission;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.worldNormal);
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float ndotv = saturate(dot(N, V));
                float fresnel = pow(1.0 - ndotv, _FresnelPower);

                float3 col = lerp(_Color.rgb, _RimColor.rgb, fresnel) + _RimColor.rgb * (fresnel * _Emission);
                float alpha = saturate(_Alpha + fresnel * (0.45 + _Alpha * 0.55));
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
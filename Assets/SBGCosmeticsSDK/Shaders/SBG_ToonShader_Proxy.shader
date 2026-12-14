// Editor stand-in for Super Battle Golf's "Custom/ToonShader" (a UTS-style toon shader).
// It has the same name and the main property names, so materials made with it carry their textures and colours over;
// the SBGCosmetics plugin swaps in the game's real shader (and copies the game's toon settings) at runtime.
// It only approximates the look in the editor: two-tone cel shading + rim, tint mask, emission.
Shader "Custom/ToonShader"
{
    Properties
    {
        _MainTex ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1,1,1,1)
        _Color ("Color (legacy)", Color) = (1,1,1,1)
        _1st_ShadeColor ("1st Shade Color", Color) = (0.78,0.74,0.82,1)
        _2nd_ShadeColor ("2nd Shade Color", Color) = (0.6,0.56,0.66,1)
        _BaseColor_Step ("Shade Step", Range(0,1)) = 0.5
        _BaseShade_Feather ("Shade Feather", Range(0.0001,1)) = 0.05
        _NormalMap ("Normal Map", 2D) = "bump" {}
        _TintMask ("Skin Tint Mask (white = tinted)", 2D) = "black" {}
        _EmissiveTex ("Emissive", 2D) = "black" {}
        _Emissive_Color ("Emissive Color", Color) = (0,0,0,1)
        [HideInInspector] _SBGEmissionStrength ("Emission Strength (set by the cosmetic's material row)", Float) = 1
        _RimLight_Power ("Rim Power", Range(0,1)) = 0.1
        [Toggle] _AlphaCutoffEnable ("Alpha Clip", Float) = 0
        _Clipping_Level ("Clip Level", Range(0,1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        // used by the URP/Lit shadow & depth passes below
        [HideInInspector] _BaseMap ("", 2D) = "white" {}
        [HideInInspector] _Cutoff ("", Float) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Blend One Zero

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local _ALPHATEST_ON
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalMap); SAMPLER(sampler_NormalMap);
            TEXTURE2D(_TintMask); SAMPLER(sampler_TintMask);
            TEXTURE2D(_EmissiveTex); SAMPLER(sampler_EmissiveTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _BaseColor;
                float4 _Color;
                float4 _1st_ShadeColor;
                float4 _2nd_ShadeColor;
                float _BaseColor_Step;
                float _BaseShade_Feather;
                float4 _Emissive_Color;
                float _SBGEmissionStrength;
                float _RimLight_Power;
                float _AlphaCutoffEnable;
                float _Clipping_Level;
                float4 _BaseMap_ST;
                float _Cutoff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i, half facing : VFACE) : SV_Target
            {
                half4 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _BaseColor * _Color;
                #if defined(_ALPHATEST_ON)
                    clip(albedo.a - _Clipping_Level);
                #else
                    if (_AlphaCutoffEnable > 0.5) clip(albedo.a - _Clipping_Level);
                #endif

                float3 nTS = UnpackNormal(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, i.uv));
                float3 bitangent = i.tangentWS.w * cross(i.normalWS, i.tangentWS.xyz);
                float3 nWS = normalize(mul(nTS, float3x3(i.tangentWS.xyz, bitangent, i.normalWS)));
                nWS *= facing > 0 ? 1 : -1;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float ndl = dot(nWS, mainLight.direction) * 0.5 + 0.5;
                ndl *= lerp(1, mainLight.shadowAttenuation, 0.7);
                float lit = smoothstep(_BaseColor_Step - _BaseShade_Feather, _BaseColor_Step + _BaseShade_Feather, ndl);
                float lit2 = smoothstep(_BaseColor_Step * 0.5 - _BaseShade_Feather, _BaseColor_Step * 0.5 + _BaseShade_Feather, ndl);
                float3 shade = lerp(albedo.rgb * _2nd_ShadeColor.rgb, albedo.rgb * _1st_ShadeColor.rgb, lit2);
                // light colour capped at white and a small ambient term: editor preview lights are bright and
                // adding full ambient on top washed everything out (looked see-through on dark textures)
                float3 col = lerp(shade, albedo.rgb, lit) * min(mainLight.color, 1.0);
                col += albedo.rgb * SampleSH(nWS) * 0.12;

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float rim = pow(saturate(1 - dot(nWS, viewDir)), 4) * _RimLight_Power;
                col += rim;

                // editor hint for the skin tint mask: tinted areas get a faint pink so you can see them
                float tint = SAMPLE_TEXTURE2D(_TintMask, sampler_TintMask, i.uv).r;
                col = lerp(col, col * float3(1.0, 0.85, 0.8), tint * 0.5);

                // like the plugin in game: a map without a colour glows as painted (the default black map adds nothing)
                float3 emissiveTint = max(max(_Emissive_Color.r, _Emissive_Color.g), _Emissive_Color.b) < 0.01 ? float3(1, 1, 1) : _Emissive_Color.rgb;
                col += SAMPLE_TEXTURE2D(_EmissiveTex, sampler_EmissiveTex, i.uv).rgb * emissiveTint * _SBGEmissionStrength;
                return half4(col, 1); // opaque: previews composite alpha, so never output less than 1
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}

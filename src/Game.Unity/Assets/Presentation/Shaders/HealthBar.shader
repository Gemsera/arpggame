// Monster health bars (Game.Presentation.HealthBarSystem). Unlit, for URP 17.6.0, GPU instanced.
//
// Each instance is one 1 x 1 quad drawn with Graphics.RenderMeshInstanced. The vertex shader keeps the instance's
// position (its matrix holds only a translation) and spreads the corners along the camera's right and up axes, so the
// bar always faces the camera, sized by _BarSize in world units. The per-instance values _Fill (life, 0 to 1), _Plates
// and _MaxPlates come from MaterialPropertyBlock float arrays. The fragment shader draws the life bar on top and, when
// the monster has plates, a row of plate pips underneath.
//
// Drawn after the transparent queue with ZTest Always, so bars are never hidden behind walls or other monsters.
Shader "ARPG/HealthBar"
{
    Properties
    {
        _BarSize ("Bar Size (x, y in world units)", Vector) = (1.2, 0.18, 0, 0)
        _FillColor ("Life Color", Color) = (0.78, 0.12, 0.10, 1)
        _BackColor ("Back Color", Color) = (0.05, 0.05, 0.05, 0.75)
        _PlateColor ("Plate Color", Color) = (0.85, 0.85, 0.90, 1)
        _PlateEmptyColor ("Broken Plate Color", Color) = (0.20, 0.20, 0.22, 0.75)
        _PlateHeight ("Plate Row Height", Range(0.1, 0.9)) = 0.35
        _RowGap ("Row Gap", Range(0, 0.3)) = 0.08
        _PlateGap ("Plate Gap", Range(0, 0.6)) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+100"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
        }

        Pass
        {
            Name "HealthBar"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            // The matrices are translations only, so the 1023-instance limit applies (511 without this).
            #pragma instancing_options assumeuniformscaling

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BarSize;
                half4 _FillColor;
                half4 _BackColor;
                half4 _PlateColor;
                half4 _PlateEmptyColor;
                float _PlateHeight;
                float _RowGap;
                float _PlateGap;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(HealthBarProps)
                UNITY_DEFINE_INSTANCED_PROP(float, _Fill)
                UNITY_DEFINE_INSTANCED_PROP(float, _Plates)
                UNITY_DEFINE_INSTANCED_PROP(float, _MaxPlates)
            UNITY_INSTANCING_BUFFER_END(HealthBarProps)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float3 bar : TEXCOORD1; // x = life fill, y = intact plates, z = max plates
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // Billboard: the view matrix's first two rows are the camera's right and up axes in world space.
                float3 centreWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float3 rightWS = UNITY_MATRIX_V[0].xyz;
                float3 upWS = UNITY_MATRIX_V[1].xyz;
                float3 positionWS = centreWS
                                  + rightWS * (input.positionOS.x * _BarSize.x)
                                  + upWS * (input.positionOS.y * _BarSize.y);

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.bar = float3(UNITY_ACCESS_INSTANCED_PROP(HealthBarProps, _Fill),
                                    UNITY_ACCESS_INSTANCED_PROP(HealthBarProps, _Plates),
                                    UNITY_ACCESS_INSTANCED_PROP(HealthBarProps, _MaxPlates));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float fill = input.bar.x;
                float plates = input.bar.y;
                float maxPlates = input.bar.z;
                float2 uv = input.uv;

                if (maxPlates > 0.5)
                {
                    float plateTop = _PlateHeight - _RowGap;
                    if (uv.y < plateTop)
                    {
                        // Plate row: maxPlates pips side by side, with a gap around each.
                        float x = uv.x * maxPlates;
                        float index = min(floor(x), maxPlates - 1.0);
                        float local = x - index;
                        float halfGap = _PlateGap * 0.5;
                        if (local < halfGap || local > 1.0 - halfGap)
                            return half4(0.0, 0.0, 0.0, 0.0);
                        return index < plates - 0.5 ? _PlateColor : _PlateEmptyColor;
                    }
                    if (uv.y < _PlateHeight)
                        return half4(0.0, 0.0, 0.0, 0.0); // gap between the rows
                }

                return uv.x < fill ? _FillColor : _BackColor;
            }
            ENDHLSL
        }
    }

    Fallback Off
}

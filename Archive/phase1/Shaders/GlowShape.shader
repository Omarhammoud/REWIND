// Draws every shape in the game: rounded boxes with a crisp core and a soft halo, evaluated
// from a signed distance in the pixel shader. Premultiplied blending lets solid and purely
// additive shapes share one mesh, one material and one draw call. No post-processing needed.
Shader "Rewind/GlowShape"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            float _RewindAmount;  // 0..1, set globally
            float _RewindClock;

            struct Attributes
            {
                float3 position : POSITION;
                half4  color    : COLOR;
                float4 shape    : TEXCOORD0; // local xy, half size xy
                float4 style    : TEXCOORD1; // corner radius, halo size, halo strength, mode
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4  color    : COLOR;
                float4 shape    : TEXCOORD0;
                float4 style    : TEXCOORD1;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                // Tape wobble. It depends on height only, so the orb and a barrier at the same
                // height move together and the picture never lies about a collision.
                float wobble = sin(v.position.y * 1.7 + _RewindClock * 23.0) * 0.045
                             + sin(v.position.y * 0.6 - _RewindClock * 11.0) * 0.06;
                v.position.x += wobble * _RewindAmount;
                o.position = TransformWorldToHClip(v.position);
                // Colours are authored in sRGB; vertex data is not converted automatically.
                o.color = half4(SRGBToLinear(v.color.rgb), v.color.a);
                o.shape = v.shape;
                o.style = v.style;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 q = abs(i.shape.xy) - i.shape.zw + i.style.x;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - i.style.x;
                float mode = i.style.w;                 // 0 additive, 1 solid, 2 outline
                if (mode > 1.5) d = abs(d) - 0.035;

                float aa = max(fwidth(d), 1e-4);
                half core = saturate(0.5 - d / aa);
                half fall = saturate(1.0 - d / max(i.style.y, 1e-4));
                half halo = fall * fall * fall * i.style.z * (1.0 - core);

                // Faint scanlines while time runs backwards.
                half scan = 1.0 - 0.16 * _RewindAmount * (0.5 + 0.5 * sin(i.position.y * 1.6));
                half3 rgb = i.color.rgb * i.color.a * (core + halo) * scan;
                half solid = mode > 0.5 && mode < 1.5 ? core * i.color.a : 0.0;
                return half4(rgb, solid);
            }
            ENDHLSL
        }
    }
}

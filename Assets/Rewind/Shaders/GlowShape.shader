// Draws every shape in the game from a signed distance: a bevelled neon core and a soft halo.
// Premultiplied blending lets solid and purely additive shapes share one mesh, one material and
// one draw call. Lighting, vignette and colour fringing are done here, so no post-processing pass
// is needed on mobile.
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
            float4 _OrbLight;     // xy position, z radius, w strength
            half4 _OrbLightColor; // linear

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
                half3  light    : TEXCOORD2; // xy relative to the orb light, z: receives light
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
                o.light = half3((v.position.xy - _OrbLight.xy) / _OrbLight.z, v.style.w > 3.5 ? 1.0 : 0.0);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float mode = i.style.w; // 0 additive, 1 solid, 2 outline, 3 backdrop, 4 solid lit by the orb
                float noise = frac(52.9829189 * frac(dot(i.position.xy, float2(0.06711056, 0.00583715))));

                if (mode > 2.5 && mode < 3.5)
                {
                    half2 v = i.shape.xy; // -1..1 across the screen
                    half shade = 1.0 - 0.55 * dot(v * v, half2(0.5, 0.5));
                    // Dither: dark gradients band badly on 8-bit screens.
                    return half4(i.color.rgb * shade + (noise - 0.5) / 255.0, 1.0);
                }

                float2 q = abs(i.shape.xy) - i.shape.zw + i.style.x;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - i.style.x;
                bool solid = mode > 0.5 && (mode < 1.5 || mode > 3.5);
                if (mode > 1.5 && mode < 2.5) d = abs(d) - 0.035;

                float aa = max(fwidth(d), 1e-4);
                half core = saturate(0.5 - d / aa);
                // Red and blue slide apart while rewinding: a pixel shift along the distance slope.
                float shift = ddx(d) * _RewindAmount * _ScreenParams.x * 0.0035;
                half3 split = saturate(0.5 - (d + float3(shift, 0.0, -shift)) / aa);

                half fall = saturate(1.0 - d / max(i.style.y, 1e-4));
                half halo = fall * fall * fall * i.style.z * (1.0 - core);

                half bevel = solid ? lerp(1.12, 0.62, saturate(-d * 3.2)) : 1.0;
                half3 rgb = i.color.rgb * (split * bevel + halo);

                half reach = saturate(1.0 - dot(i.light.xy, i.light.xy));
                rgb += _OrbLightColor.rgb * (reach * reach * _OrbLight.w * i.light.z * core);

                // Faint scanlines while time runs backwards.
                half scan = 1.0 - 0.16 * _RewindAmount * (0.5 + 0.5 * sin(i.position.y * 1.6));
                return half4(rgb * i.color.a * scan, solid ? core * i.color.a : 0.0);
            }
            ENDHLSL
        }
    }
}

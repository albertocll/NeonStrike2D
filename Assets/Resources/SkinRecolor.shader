// Colores de una skin (issue #115) sobre los dibujos de siempre: gira el tono de los neones y, si la
// skin lo pide, tiñe el casco. Sirve igual para la nave en partida y para las imágenes de los menús.
Shader "NeonStrike2D/SkinRecolor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _HueShift ("Giro de tono de los neones (0-1)", Float) = 0
        _BodyTint ("Tinte del casco (rgb)", Vector) = (1,1,1,0)
        _BodyAmount ("Cantidad de tinte", Range(0,1)) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment SkinFrag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnitySprites.cginc"

            float _HueShift;
            float4 _BodyTint;
            float _BodyAmount;

            float3 HsvToRgb(float3 c)
            {
                float3 p = saturate(abs(frac(c.xxx + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                return c.z * lerp(1.0, p, c.y);
            }

            float3 RgbToHsv(float3 c)
            {
                float4 p = lerp(float4(c.bg, -1.0, 2.0 / 3.0), float4(c.gb, 0.0, -1.0 / 3.0), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-5)), d / (q.x + 1e-5), q.x);
            }

            fixed4 SkinFrag (v2f IN) : SV_Target
            {
                float4 tex = SampleSpriteTexture(IN.texcoord);
                float3 color = tex.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                color = LinearToGammaSpace(color);
                #endif

                float3 hsv = RgbToHsv(color);
                float chroma = hsv.y * hsv.z;

                // Neones: lo muy saturado y los halos claros con color. El blanco de los núcleos no cambia.
                float neonMask = max(smoothstep(0.45, 0.65, hsv.y) * smoothstep(0.25, 0.45, hsv.z),
                                     smoothstep(0.12, 0.30, chroma) * smoothstep(0.60, 0.80, hsv.z));
                float3 neon = HsvToRgb(float3(frac(hsv.x + _HueShift), hsv.y, hsv.z));

                float3 tinted = saturate(dot(color, float3(0.299, 0.587, 0.114)) * _BodyTint.rgb);
                float bodyMask = _BodyAmount * (1.0 - smoothstep(0.75, 0.95, hsv.z));
                float3 body = lerp(color, tinted, bodyMask);

                color = lerp(body, neon, neonMask);
                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
                #endif

                float4 result = float4(color, tex.a) * IN.color;
                result.rgb *= result.a;
                return result;
            }
            ENDCG
        }
    }
}

Shader "ZM/UI/SDF"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255

        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "ZMUI_SDF_Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex    : POSITION;
                float4 color     : COLOR;
                float4 texcoord  : TEXCOORD0; // xy = Atlas UV, zw = Local Normalized UV (0..1)
                float4 texcoord1 : TEXCOORD1; // xy = RectSize(px), z = OutlineWidth(px), w = Softness
                float4 texcoord2 : TEXCOORD2; // xyzw = CornerRadii (TL, TR, BR, BL)
                float4 texcoord3 : TEXCOORD3; // x = Grayscale(0..1), y = ShapeMode, z = PackedRG, w = PackedBA
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex          : SV_POSITION;
                fixed4 color           : COLOR;
                float4 uv0             : TEXCOORD0;
                float4 worldPosition   : TEXCOORD1;
                float4 rectOutlineSoft : TEXCOORD2;
                float4 cornerRadii     : TEXCOORD3;
                float2 grayShape       : TEXCOORD4;
                fixed4 outlineColor    : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            inline float2 ZM_UnpackByte2(float packed)
            {
                float hi = floor(packed * (1.0 / 256.0));
                float lo = packed - hi * 256.0;
                return float2(hi, lo) * (1.0 / 255.0);
            }

            // Signed Distance Field for a 2D box with independent 4-corner radii.
            // r: x = TR, y = BR, z = TL, w = BL
            inline float ZM_SdRoundedBox(float2 p, float2 b, float4 r)
            {
                r.xy = (p.x > 0.0) ? r.xy : r.zw;
                r.x  = (p.y > 0.0) ? r.x  : r.y;
                float2 q = abs(p) - b + r.x;
                return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r.x;
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);

                float2 mainUv = TRANSFORM_TEX(v.texcoord.xy, _MainTex);
                OUT.uv0 = float4(mainUv, v.texcoord.z, v.texcoord.w);
                OUT.color = v.color * _Color;

                OUT.rectOutlineSoft = v.texcoord1;
                OUT.cornerRadii = v.texcoord2;
                OUT.grayShape = v.texcoord3.xy;

                float2 rg = ZM_UnpackByte2(v.texcoord3.z);
                float2 ba = ZM_UnpackByte2(v.texcoord3.w);
                OUT.outlineColor = fixed4(rg.x, rg.y, ba.x, ba.y);

                return OUT;
            }

            half4 frag(v2f IN) : SV_Target
            {
                half4 color = (tex2D(_MainTex, IN.uv0.xy) + _TextureSampleAdd) * IN.color;

                // Continuous Rec.601 grayscale blending (zero material cloning)
                half grayWeight = saturate((half)IN.grayShape.x);
                if (grayWeight > 0.001h)
                {
                    half lum = dot(color.rgb, half3(0.299h, 0.587h, 0.114h));
                    color.rgb = lerp(color.rgb, half3(lum, lum, lum), grayWeight);
                }

                // Single-pass SDF rounded rect / circle clipping and inner outline
                // Keep geometric coordinates & signed distance (p, halfSize, r, dist) in float for 4K precision;
                // run AA, alpha blending, and color compositing in half (FP16) for mobile TBDR GPU throughput.
                half shapeMode = (half)IN.grayShape.y;
                if (shapeMode > 0.5h)
                {
                    float2 rectSize = max(IN.rectOutlineSoft.xy, float2(1.0, 1.0));
                    float2 halfSize = rectSize * 0.5;
                    float2 p = (IN.uv0.zw - 0.5) * rectSize;

                    float dist;
                    if (shapeMode > 1.5h)
                    {
                        float circleRadius = min(halfSize.x, halfSize.y);
                        dist = length(p) - circleRadius;
                    }
                    else
                    {
                        float maxR = min(halfSize.x, halfSize.y);
                        // Map (TL, TR, BR, BL) -> (TR, BR, TL, BL)
                        float4 r = min(float4(IN.cornerRadii.y, IN.cornerRadii.z, IN.cornerRadii.x, IN.cornerRadii.w), maxR);
                        dist = ZM_SdRoundedBox(p, halfSize, r);
                    }

                    half aa = (half)(max(fwidth(dist), 0.001) * max(IN.rectOutlineSoft.w, 0.5));
                    half clampedDist = (half)clamp(dist, -64.0, 64.0);
                    half outerAlpha = 1.0h - smoothstep(-aa, aa, clampedDist);

                    half outlineWidth = (half)IN.rectOutlineSoft.z;
                    if (outlineWidth > 0.01h)
                    {
                        half innerDist = (half)clamp(dist + IN.rectOutlineSoft.z, -64.0, 64.0);
                        half innerAlpha = 1.0h - smoothstep(-aa, aa, innerDist);
                        half4 stroke = IN.outlineColor;
                        stroke.a *= IN.color.a;
                        if (grayWeight > 0.001h)
                        {
                            half sLum = dot(stroke.rgb, half3(0.299h, 0.587h, 0.114h));
                            stroke.rgb = lerp(stroke.rgb, half3(sLum, sLum, sLum), grayWeight);
                        }
                        color = lerp(stroke, color, innerAlpha);
                    }

                    color.a *= outerAlpha;
                }

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= (half)UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001h);
                #endif

                return color;
            }
            ENDCG
        }
    }
}

Shader "ZM/UI/GuideMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Mask Backdrop Color", Color) = (0, 0, 0, 0.72)

        _MaskRect ("Mask Local Rect (xMin, yMin, width, height)", Vector) = (-960, -540, 1920, 1080)
        _HoleCenter ("Hole Center (Local XY)", Vector) = (0, 0, 0, 0)
        _HoleHalfSize ("Hole Half Size (Local XY)", Vector) = (100, 40, 0, 0)
        _HoleRadius ("Hole Corner Radius", Float) = 12
        _Feather ("Edge Feather (px)", Float) = 8
        _ShapeMode ("Shape Mode (0=RoundedRect, 1=Circle)", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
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
            Name "ZMUI_GuideMask_SDF"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 localPos      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _ClipRect;
            float4 _MaskRect;
            float4 _HoleCenter;
            float4 _HoleHalfSize;
            float _HoleRadius;
            float _Feather;
            float _ShapeMode;

            inline float ZM_SdRoundedBoxUniform(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;
            }

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                OUT.worldPosition = v.vertex;
                OUT.localPos = _MaskRect.xy + v.texcoord.xy * _MaskRect.zw;
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.localPos - _HoleCenter.xy;
                float2 halfSize = max(_HoleHalfSize.xy, float2(0.001, 0.001));

                float dist;
                if (_ShapeMode > 0.5)
                {
                    float radius = max(halfSize.x, halfSize.y);
                    dist = length(p) - radius;
                }
                else
                {
                    float r = min(_HoleRadius, min(halfSize.x, halfSize.y));
                    dist = ZM_SdRoundedBoxUniform(p, halfSize, r);
                }

                float feather = max(_Feather, max(fwidth(dist), 1.0));
                // Inside cutout (dist < 0) => alpha = 0; outside (dist > 0) => alpha = 1
                float maskFactor = smoothstep(-feather * 0.5, feather * 0.5, dist);

                half4 col = IN.color;
                col.a *= maskFactor;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                return col;
            }
            ENDCG
        }
    }
}

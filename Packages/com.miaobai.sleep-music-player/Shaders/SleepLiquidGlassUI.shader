// 程序化 SDF 液体玻璃 UI 着色器：任意宽高比锐利圆角 + 1px 顶部高光边框 + 悬停微光 + 曲面屏兼容。
Shader "SleepSanctuary/GPU/LiquidGlassUI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _RectSize ("面板尺寸与圆角 (w, h, r, 0)", Vector) = (640, 120, 28, 0)
        _TintColor ("玻璃底色", Color) = (0.09, 0.10, 0.13, 0.72)
        _BorderColor ("玻璃描边色", Color) = (1.0, 0.96, 0.92, 0.26)
        _HighlightColor ("顶部高光色", Color) = (1.0, 0.98, 0.95, 0.42)
        _HoverGlow ("悬停发光权重", Range(0, 1)) = 0.0
        _ThemeTex ("封面主题色采样纹理", 2D) = "white" {}
        _PrevThemeTex ("上一首封面主题色纹理", 2D) = "white" {}
        _Crossfade ("切歌融色进度", Range(0, 1)) = 1.0
        _HasCover ("封面淡入权重", Range(0, 1)) = 0.0
        _UseCoverAccent ("主题色折射权重", Range(0, 1)) = 0.0
        _CurveAngle ("曲面屏总弧度 (rad)", Range(-1.58, 1.58)) = 0.0
        _StageWidth ("舞台画布宽度 (px)", Float) = 1920.0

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
            "Queue"="Transparent-1"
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
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _ThemeTex;
            sampler2D _PrevThemeTex;
            fixed4 _Color;
            float4 _RectSize;
            float4 _TintColor;
            float4 _BorderColor;
            float4 _HighlightColor;
            float _HoverGlow;
            float _Crossfade;
            float _HasCover;
            float _UseCoverAccent;
            float _CurveAngle;
            float _StageWidth;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 p = v.vertex.xyz;
                if (abs(_CurveAngle) > 0.001)
                {
                    float halfW = max(100.0, _StageWidth * 0.5);
                    float halfAng = abs(_CurveAngle) * 0.5;
                    float radius = halfW / max(0.001, halfAng);
                    float sgn = _CurveAngle >= 0.0 ? 1.0 : -1.0;
                    float theta = (p.x / halfW) * halfAng;
                    p.x = radius * sin(theta);
                    float scaleX = length(float3(unity_ObjectToWorld[0].x, unity_ObjectToWorld[1].x, unity_ObjectToWorld[2].x));
                    float scaleZ = length(float3(unity_ObjectToWorld[0].z, unity_ObjectToWorld[1].z, unity_ObjectToWorld[2].z));
                    float zScaleFix = scaleX / max(scaleZ, 1e-5);
                    p.z -= sgn * radius * (1.0 - cos(theta)) * zScaleFix;
                }

                o.pos = UnityObjectToClipPos(float4(p, 1.0));
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 size = max(_RectSize.xy, float2(16.0, 16.0));
                float radius = clamp(_RectSize.z, 2.0, min(size.x, size.y) * 0.5 - 1.0);
                float2 p = (i.uv - 0.5) * size;
                float2 halfSize = size * 0.5 - radius - 1.0;
                float2 q = abs(p) - halfSize;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;

                float bodyMask = smoothstep(0.8, -0.8, d);
                float borderMask = smoothstep(1.6, 0.2, abs(d));

                // 顶部高光 + 微弱封面色彩折射（支持切歌 Crossfade 与无封面黑胶淡出）
                float topGrad = saturate(i.uv.y);
                float3 glassCol = _TintColor.rgb * lerp(0.88, 1.15, topGrad);
                float accentWeight = saturate(_UseCoverAccent) * saturate(_HasCover);
                if (accentWeight > 0.005)
                {
                    float3 amb = tex2Dlod(_ThemeTex, float4(i.uv, 0.0, 0.0)).rgb;
                    float cf = smoothstep(0.0, 1.0, saturate(_Crossfade));
                    if (cf < 0.999)
                    {
                        float3 prevAmb = tex2Dlod(_PrevThemeTex, float4(i.uv, 0.0, 0.0)).rgb;
                        amb = lerp(prevAmb, amb, cf);
                    }
                    glassCol = lerp(glassCol, glassCol + amb * 0.16, accentWeight);
                }

                // 顶部镜面高光带与悬停微光
                float topRim = smoothstep(0.45, 0.98, i.uv.y) * borderMask;
                float innerSheen = exp(-abs(d) * 0.18) * 0.06 * topGrad;
                glassCol += innerSheen + _HighlightColor.rgb * (_HoverGlow * 0.16);

                float3 borderRgb = lerp(_BorderColor.rgb, _HighlightColor.rgb, topRim * 0.75 + _HoverGlow * 0.35);
                float borderAlpha = _BorderColor.a * (0.72 + 0.55 * topRim + 0.35 * _HoverGlow);

                float3 rgb = lerp(glassCol, borderRgb, borderMask * saturate(borderAlpha));
                float alpha = saturate(bodyMask * _TintColor.a + borderMask * borderAlpha * 0.55) * i.color.a;
                return fixed4(rgb * i.color.rgb, alpha);
            }
            ENDCG
        }
    }
}

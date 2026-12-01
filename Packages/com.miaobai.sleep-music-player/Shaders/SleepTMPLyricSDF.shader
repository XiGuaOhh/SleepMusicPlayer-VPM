// Apple Music TMP SDF 歌词着色器：支持真景深失焦模糊、逐字扫光与柔晕、上下渐隐遮罩、封面主题色自适应与曲面屏。
Shader "SleepSanctuary/GPU/TMPLyricSDF"
{
    Properties
    {
        [PerRendererData] _MainTex ("TMP SDF 字体图集", 2D) = "white" {}
        _FaceColor ("基础色调", Color) = (1, 1, 1, 1)
        _ActiveColor ("已唱高亮色", Color) = (0.98, 0.78, 0.50, 1)
        _IdleColor ("未唱柔白色", Color) = (0.88, 0.86, 0.83, 0.76)
        _GlowColor ("扫光柔晕色", Color) = (1.0, 0.88, 0.68, 1)
        _Sweep ("逐字上色进度 (0..1.2)", Range(0, 1.2)) = 1.0
        _StartX ("文本左边界 Canvas X (px)", Float) = -162.0
        _TextWidth ("当前句实际宽度 (px)", Range(40, 3200)) = 520.0
        _FlipFade ("切行上浮渐显 (0..1)", Range(0, 1)) = 1.0
        _IsActive ("是否当前高亮句", Range(0, 1)) = 1.0
        _FloatHeight ("逐字上浮高度 (px)", Range(0, 12)) = 4.5
        _BlurSoftness ("景深失焦模糊度", Range(0, 0.45)) = 0.0
        _WeightOffset ("字重微调", Range(-0.15, 0.15)) = 0.02
        _FadeTopY ("顶部渐隐边界 Y", Float) = 480.0
        _FadeBottomY ("底部渐隐边界 Y", Float) = -480.0
        _FadeRange ("渐隐过渡宽度", Float) = 140.0
        _ThemeTex ("封面主题色采样纹理", 2D) = "white" {}
        _PrevThemeTex ("上一首封面主题色纹理", 2D) = "white" {}
        _Crossfade ("切歌融色进度", Range(0, 1)) = 1.0
        _HasCover ("封面淡入权重", Range(0, 1)) = 0.0
        _UseCoverAccent ("主题色自适应权重", Range(0, 1)) = 0.0
        _CurveAngle ("曲面屏总弧度 (rad)", Range(-1.58, 1.58)) = 0.0
        _StageWidth ("舞台画布宽度 (px)", Float) = 1920.0
        _PerformanceMode ("性能降载模式 (Quest/省电)", Range(0, 1)) = 0

        // TMP 标准兼容参数
        _TextureWidth ("Texture Width", Float) = 2048
        _TextureHeight ("Texture Height", Float) = 2048
        _GradientScale ("Gradient Scale", Float) = 10.0
        _ScaleX ("Scale X", Float) = 1.0
        _ScaleY ("Scale Y", Float) = 1.0
        _Sharpness ("Sharpness", Range(-1, 1)) = 0.0
        _WeightNormal ("Weight Normal", Float) = 0.0
        _WeightBold ("Weight Bold", Float) = 0.5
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
            "Queue"="Transparent+2"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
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
                float4 vertex    : POSITION;
                float4 color     : COLOR;
                float2 uv        : TEXCOORD0;
                float2 texcoord1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos     : SV_POSITION;
                fixed4 color   : COLOR;
                float2 uv      : TEXCOORD0;
                float  localX  : TEXCOORD1;
                float  canvasY : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _ThemeTex;
            sampler2D _PrevThemeTex;
            fixed4 _FaceColor;
            fixed4 _ActiveColor;
            fixed4 _IdleColor;
            fixed4 _GlowColor;
            float _Sweep;
            float _StartX;
            float _TextWidth;
            float _FlipFade;
            float _IsActive;
            float _FloatHeight;
            float _BlurSoftness;
            float _WeightOffset;
            float _FadeTopY;
            float _FadeBottomY;
            float _FadeRange;
            float _Crossfade;
            float _HasCover;
            float _UseCoverAccent;
            float _CurveAngle;
            float _StageWidth;
            float _PerformanceMode;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float localX = saturate((v.vertex.x - _StartX) / max(_TextWidth, 40.0));
                float3 p = v.vertex.xyz;
                o.canvasY = p.y;

                // 切行轻快微上浮
                p.y -= (1.0 - _FlipFade) * 10.0 * _IsActive;

                // Apple Music 逐字微上浮：使用连续平滑包络取代 step() 硬截断，彻底消除句尾回弹卡顿
                float enterEnv = smoothstep(0.0, 0.08, _Sweep);
                float exitEnv = smoothstep(1.16, 0.92, _Sweep);
                float activeWindow = enterEnv * exitEnv * _IsActive;
                float lift = exp(-pow((localX - min(_Sweep, 1.08)) * 5.5, 2.0)) * _FloatHeight * activeWindow;
                p.y += lift;

                // 曲面屏 GPU 顶点弯曲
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
                o.color = v.color * _FaceColor;
                o.localX = localX;
                return o;
            }

            float3 SampleCoverColor4(sampler2D tex)
            {
                return (
                    tex2Dlod(tex, float4(0.25, 0.35, 0.0, 0.0)).rgb +
                    tex2Dlod(tex, float4(0.75, 0.35, 0.0, 0.0)).rgb +
                    tex2Dlod(tex, float4(0.35, 0.68, 0.0, 0.0)).rgb +
                    tex2Dlod(tex, float4(0.65, 0.68, 0.0, 0.0)).rgb
                ) * 0.25;
            }

            float3 SampleCoverAccent()
            {
                float3 c = SampleCoverColor4(_ThemeTex);
                float cf = smoothstep(0.0, 1.0, saturate(_Crossfade));
                if (cf < 0.999)
                {
                    float3 prevC = SampleCoverColor4(_PrevThemeTex);
                    c = lerp(prevC, c, cf);
                }
                float luma = dot(c, float3(0.299, 0.587, 0.114));
                float3 vivid = saturate(luma + (c - luma) * 1.45);
                // 提亮为高对比高亮色，确保在深/亮氛围背景上都通透清晰
                return saturate(lerp(vivid, float3(1.0, 1.0, 1.0), 0.42));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float sdf = tex2D(_MainTex, i.uv).a;
                float aa = max(fwidth(sdf) * 0.72, 0.012);
                float soft = clamp(_BlurSoftness, 0.0, 0.42) * (1.0 - _IsActive * 0.95);
                float edge = 0.5 - _WeightOffset;
                float spread = aa + soft;

                float glyphAlpha = smoothstep(edge - spread, edge + spread, sdf);
                glyphAlpha *= lerp(1.0, 1.15, saturate(soft * 2.4));

                // 动态主题色（随切歌平滑融色，无封面时平滑回落）
                float3 accent = _ActiveColor.rgb;
                float accentWeight = saturate(_UseCoverAccent) * saturate(_HasCover);
                if (accentWeight > 0.005)
                {
                    accent = lerp(accent, SampleCoverAccent(), accentWeight);
                }

                // 逐字扫光与柔晕（句尾 1.0 -> 1.16 平滑渐隐，不硬跳）
                float sweepMask = smoothstep(_Sweep + 0.032, _Sweep - 0.032, i.localX);
                float enterEnv = smoothstep(0.0, 0.08, _Sweep);
                float exitEnv = smoothstep(1.16, 0.92, _Sweep);
                float activeWindow = enterEnv * exitEnv;
                float wordGlow = exp(-pow((i.localX - min(_Sweep, 1.08)) * 9.0, 2.0)) * activeWindow;

                float3 activeRgb = lerp(_IdleColor.rgb, accent, sweepMask);
                activeRgb = saturate(activeRgb + _GlowColor.rgb * (wordGlow * 0.26));

                // 柔和的字符外围辉光（仅高亮句；Quest / 省电模式跳过）
                #if defined(SHADER_API_MOBILE) || defined(SHADER_API_GLES3)
                float halo = 0.0;
                #else
                float halo = (_PerformanceMode > 0.5)
                    ? 0.0
                    : (smoothstep(edge - 0.22, edge + 0.02, sdf) * 0.22 * _IsActive * (0.35 + wordGlow * 0.65));
                #endif
                float outAlpha = saturate(glyphAlpha + halo * (1.0 - glyphAlpha));

                // 舞台上下边界柔和渐隐
                float range = max(10.0, _FadeRange);
                float topFade = smoothstep(_FadeTopY, _FadeTopY - range, i.canvasY);
                float botFade = smoothstep(_FadeBottomY, _FadeBottomY + range, i.canvasY);
                float edgeMask = topFade * botFade;

                float3 finalRgb = lerp(i.color.rgb, activeRgb, _IsActive);
                float finalA = outAlpha * i.color.a * lerp(1.0, _FlipFade, _IsActive) * edgeMask;
                return fixed4(finalRgb, finalA);
            }
            ENDCG
        }
    }
}

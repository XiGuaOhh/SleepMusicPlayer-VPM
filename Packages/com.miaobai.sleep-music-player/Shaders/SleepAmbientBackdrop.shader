// Apple Music 液态光晕氛围背景着色器：多层旋转流体融色 + 切歌 Crossfade + IGN 防色带抖动。
Shader "SleepSanctuary/GPU/MusicAmbientBackdrop"
{
    Properties
    {
        _MainTex ("当前预模糊纹理", 2D) = "black" {}
        _PrevTex ("上一首预模糊纹理", 2D) = "black" {}
        _Crossfade ("切歌融色进度", Range(0, 1)) = 1.0
        _HasCover ("封面淡入权重", Range(0, 1)) = 0
        _BaseTint ("暗炭底色", Color) = (0.065, 0.068, 0.085, 1)
        _WarmGlow ("暖琥珀点缀色", Color) = (0.92, 0.64, 0.36, 1)
        _BlurRadius ("流体模糊半径", Range(0.05, 0.35)) = 0.24
        _MipLevel ("背景采样 Mip 层级", Range(0.0, 7.0)) = 0.5
        _DimFactor ("护眼压暗系数", Range(0.05, 1.0)) = 0.38
        _SatBoost ("色彩饱和增强", Range(0.5, 2.2)) = 1.35
        _BrightLift ("通透提亮", Range(0.0, 0.5)) = 0.08
        _GlowIntensity ("光斑强度", Range(0.0, 1.0)) = 0.22
        _GrainAmount ("防色带微粒", Range(0.0, 0.03)) = 0.002
        _CurveAngle ("曲面屏总弧度 (rad)", Range(-1.58, 1.58)) = 0.0
        _StageWidth ("舞台画布宽度 (px)", Float) = 1920.0
        _MeshRect ("细分网格映射 (cx,cy,w,h)", Vector) = (0, 0, 0, 0)
        _AudioLinkIntensity ("AudioLink 律动强度", Range(0, 1.5)) = 0.55
        _PerformanceMode ("性能降载模式 (Quest/省电)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent-2" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha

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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _PrevTex;
            float _Crossfade;
            float _HasCover;
            float4 _BaseTint;
            float4 _WarmGlow;
            float _BlurRadius;
            float _MipLevel;
            float _DimFactor;
            float _SatBoost;
            float _BrightLift;
            float _GlowIntensity;
            float _GrainAmount;
            float _CurveAngle;
            float _StageWidth;
            float4 _MeshRect;
            sampler2D _AudioTexture;
            float4 _AudioTexture_TexelSize;
            float _AudioLinkIntensity;
            float _PerformanceMode;

            // 零依赖读取 VRChat 全局 _AudioTexture 低音/中低频能量，未部署 AudioLink 时静默返回 0
            float SampleAudioLinkBass()
            {
                if (_AudioLinkIntensity <= 0.001 || _AudioTexture_TexelSize.z < 16.0) return 0.0;
                float bass = tex2Dlod(_AudioTexture, float4(0.06, 0.125, 0.0, 0.0)).r;
                float lowMid = tex2Dlod(_AudioTexture, float4(0.14, 0.375, 0.0, 0.0)).r;
                return saturate(bass * 0.72 + lowMid * 0.28) * _AudioLinkIntensity;
            }

            float2 RotateAroundCenter(float2 uv, float ang, float scale, float2 drift)
            {
                float s = sin(ang);
                float c = cos(ang);
                float2 p = (uv - 0.5) * scale;
                float2 r = float2(p.x * c - p.y * s, p.x * s + p.y * c);
                return saturate(r + 0.5 + drift);
            }

            float3 SampleFluidLayers(sampler2D tex, float2 uv, float t)
            {
                float2 uv1 = RotateAroundCenter(uv,  t * 0.14,       0.64, float2(sin(t * 0.19),  cos(t * 0.17)) * 0.12);
                float2 uv2 = RotateAroundCenter(uv, -t * 0.11 + 1.2, 0.58, float2(cos(t * 0.13), -sin(t * 0.21)) * 0.14);

                float3 c1 = tex2Dlod(tex, float4(uv1, 0.0, _MipLevel)).rgb;
                float3 c2 = tex2Dlod(tex, float4(uv2, 0.0, _MipLevel)).rgb;

                #if defined(SHADER_API_MOBILE) || defined(SHADER_API_GLES3)
                    return c1 * 0.54 + c2 * 0.46;
                #else
                    if (_PerformanceMode > 0.5)
                    {
                        return c1 * 0.54 + c2 * 0.46;
                    }
                    float2 uv3 = RotateAroundCenter(uv,  t * 0.08 + 2.5, 0.74, float2(-sin(t * 0.15), cos(t * 0.11)) * 0.10);
                    float2 warp = float2(
                        sin(uv.y * 3.14159 + t * 0.9) * 0.06,
                        cos(uv.x * 3.14159 - t * 0.7) * 0.06
                    );
                    float2 uv4 = saturate(uv * 0.62 + 0.19 + warp);
                    float3 c3 = tex2Dlod(tex, float4(uv3, 0.0, _MipLevel)).rgb;
                    float3 c4 = tex2Dlod(tex, float4(uv4, 0.0, _MipLevel)).rgb;
                    return c1 * 0.32 + c2 * 0.28 + c3 * 0.22 + c4 * 0.18;
                #endif
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.vertex.xyz;
                if (_MeshRect.z > 1.0)
                {
                    p.x = _MeshRect.x + v.vertex.x * _MeshRect.z;
                    p.y = _MeshRect.y + v.vertex.y * _MeshRect.w;
                }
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
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * 0.16;

                float3 currFluid = SampleFluidLayers(_MainTex, uv, t);
                float cf = smoothstep(0.0, 1.0, saturate(_Crossfade));
                float3 acc = currFluid;
                if (cf < 0.999)
                {
                    float3 prevFluid = SampleFluidLayers(_PrevTex, uv, t);
                    acc = lerp(prevFluid, currFluid, cf);
                }

                // 提纯色相并施加可调节的通透提亮
                float luma = dot(acc, float3(0.299, 0.587, 0.114));
                float softLuma = smoothstep(0.0, 1.0, luma) * 0.72 + _BrightLift;
                acc = saturate(softLuma + (acc - luma) * _SatBoost);

                // 动态漂浮的 Apple Music 液态高光团
                float2 blobPosA = float2(0.32 + 0.16 * sin(t * 1.1), 0.55 + 0.18 * cos(t * 0.85));
                float2 blobPosB = float2(0.72 + 0.14 * cos(t * 0.75), 0.38 + 0.16 * sin(t * 1.25));
                float audioBass = SampleAudioLinkBass();
                float auraA = exp(-dot(uv - blobPosA, uv - blobPosA) * 4.5);
                float auraB = exp(-dot(uv - blobPosB, uv - blobPosB) * 5.2);
                acc = saturate(acc * (1.0 + (auraA * 0.35 + auraB * 0.25) * (_GlowIntensity + audioBass * 0.38)));

                // 无封面时的暖光待机渐变
                float2 p = uv - float2(0.28, 0.52);
                float warmBlob = exp(-dot(p * float2(1.4, 2.2), p * float2(1.4, 2.2)) * 2.2);
                float3 idleCol = _BaseTint.rgb + _WarmGlow.rgb * warmBlob * (0.12 + (_GlowIntensity + audioBass * 0.35) * 0.22);

                float3 artCol = lerp(_BaseTint.rgb, acc * _DimFactor + _WarmGlow.rgb * (0.02 + _GlowIntensity * 0.05), 0.92);
                float3 col = lerp(idleCol, artCol, _HasCover);

                // 四周轻柔暗角与右侧歌词区适度压暗（保证鲜艳模式下文字依旧清晰可读）
                float vig = smoothstep(1.22, 0.25, length((uv - 0.5) * float2(1.08, 1.28)));
                float rightDark = lerp(1.0, lerp(0.84, 0.70, saturate(1.0 - _DimFactor)), smoothstep(0.30, 0.62, uv.x));
                col *= lerp(0.62, 1.0, vig) * rightDark;

                // IGN (Interleaved Gradient Noise) 亚像素抖动（省电/移动端跳过）
                #if !defined(SHADER_API_MOBILE) && !defined(SHADER_API_GLES3)
                if (_PerformanceMode < 0.5)
                {
                    float ign = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715))));
                    col = saturate(col + (ign - 0.5) * (_GrainAmount + 0.002));
                }
                #endif

                // GPU SDF 圆角外框与细腻玻璃内描边
                float2 q = abs(uv - 0.5) - float2(0.482, 0.468);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - 0.018;
                float alpha = smoothstep(0.004, -0.004, d);
                col += float3(0.96, 0.94, 0.92) * smoothstep(0.005, 0.0, abs(d)) * 0.16;

                return fixed4(col, alpha * 0.985);
            }
            ENDCG
        }
    }
}

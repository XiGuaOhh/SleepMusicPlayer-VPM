// 左侧专辑封面卡片着色器：Mips0 锐利封面 + 彩色漫反射背光 + 视角驱动玻璃反光 + 动态旋转黑胶。
Shader "SleepSanctuary/GPU/AlbumCoverCard"
{
    Properties
    {
        _MainTex ("解码封面纹理", 2D) = "black" {}
        _PrevMainTex ("上一首解码封面纹理", 2D) = "black" {}
        _AmbientTex ("氛围预模糊纹理", 2D) = "black" {}
        _PrevAmbientTex ("上一首氛围纹理", 2D) = "black" {}
        _Crossfade ("切歌融色进度", Range(0, 1)) = 1.0
        _HasCover ("封面淡入权重", Range(0, 1)) = 0
        _CornerRadius ("圆角半径", Range(0.02, 0.2)) = 0.085
        _RimColor ("细描边颜色", Color) = (0.95, 0.74, 0.48, 0.55)
        _UseCoverRim ("边框跟随封面主色", Range(0, 1)) = 0.0
        _BacklightIntensity ("彩色背光强度", Range(0, 1.5)) = 0.85
        _SpecularIntensity ("视角玻璃反光强度", Range(0, 0.6)) = 0.22
        _VinylSpin ("黑胶旋转弧度", Float) = 0.0
        _CurveAngle ("曲面屏总弧度 (rad)", Range(-1.58, 1.58)) = 0.0
        _StageWidth ("舞台画布宽度 (px)", Float) = 1920.0
        _MeshRect ("细分网格映射 (cx,cy,w,h)", Vector) = (0, 0, 0, 0)
        _AudioLinkIntensity ("AudioLink 背光律动强度", Range(0, 1.5)) = 0.55
        _PerformanceMode ("性能降载模式 (Quest/省电)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
                float3 worldPos : TEXCOORD1;
                float3 worldNormal : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _PrevMainTex;
            sampler2D _AmbientTex;
            sampler2D _PrevAmbientTex;
            float _Crossfade;
            float _HasCover;
            float _CornerRadius;
            float4 _RimColor;
            float _UseCoverRim;
            float _BacklightIntensity;
            float _SpecularIntensity;
            float _VinylSpin;
            float _CurveAngle;
            float _StageWidth;
            float4 _MeshRect;
            sampler2D _AudioTexture;
            float4 _AudioTexture_TexelSize;
            float _AudioLinkIntensity;
            float _PerformanceMode;

            float SampleAudioLinkBass()
            {
                if (_AudioLinkIntensity <= 0.001 || _AudioTexture_TexelSize.z < 16.0) return 0.0;
                float bass = tex2Dlod(_AudioTexture, float4(0.06, 0.125, 0.0, 0.0)).r;
                float lowMid = tex2Dlod(_AudioTexture, float4(0.14, 0.375, 0.0, 0.0)).r;
                return saturate(bass * 0.72 + lowMid * 0.28) * _AudioLinkIntensity;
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
                float3 localN = float3(0.0, 0.0, -1.0);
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
                    localN = normalize(float3(-sin(theta) * sgn * zScaleFix, 0.0, -cos(theta)));
                }
                o.pos = UnityObjectToClipPos(float4(p, 1.0));
                o.uv = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, float4(p, 1.0)).xyz;
                o.worldNormal = UnityObjectToWorldNormal(localN);
                return o;
            }

            float3 SampleBacklight(float2 uv)
            {
                float2 sampleUV = saturate(uv);
                float3 curr = tex2Dlod(_AmbientTex, float4(sampleUV, 0.0, 0.0)).rgb;
                float cf = smoothstep(0.0, 1.0, saturate(_Crossfade));
                if (cf < 0.999)
                {
                    float3 prev = tex2Dlod(_PrevAmbientTex, float4(sampleUV, 0.0, 0.0)).rgb;
                    curr = lerp(prev, curr, cf);
                }
                float luma = dot(curr, float3(0.299, 0.587, 0.114));
                return saturate(luma + (curr - luma) * 1.45);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                // 留出 6% 外圈用于绘制柔和的彩色漫反射背光与自然投影
                float2 cardUV = (uv - 0.06) / 0.88;
                float2 q = abs(cardUV - 0.5) - (0.5 - _CornerRadius);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _CornerRadius;
                float mask = smoothstep(0.006, -0.006, d);

                // 无封面时程序化绘制动态旋转黑胶唱片（带各向异性拉丝高光）
                float2 vc = cardUV - 0.5;
                float dist = length(vc);
                float sSpin = sin(_VinylSpin);
                float cSpin = cos(_VinylSpin);
                float2 rotVC = float2(vc.x * cSpin - vc.y * sSpin, vc.x * sSpin + vc.y * cSpin);
                float ang = atan2(rotVC.y, rotVC.x);

                float grooves = 0.5 + 0.5 * sin(dist * 135.0);
                float sheen = pow(saturate(abs(sin(ang * 2.0 + 0.6))), 3.0) * smoothstep(0.14, 0.38, dist);
                float disc = smoothstep(0.41, 0.39, dist);
                float label = smoothstep(0.145, 0.13, dist);
                float hole = smoothstep(0.028, 0.021, dist);
                float3 vinylDisc = float3(0.08, 0.085, 0.105) + grooves * 0.025 + sheen * 0.085;
                float3 idle = lerp(float3(0.055, 0.06, 0.075), vinylDisc, disc);
                idle = lerp(idle, float3(0.42, 0.28, 0.17) + 0.05 * sin(ang * 4.0), label);
                idle *= (1.0 - hole * 0.90);

                // 显式采样 Mip 0，确保封面文字与细节 100% 锐利，并支持切歌平滑 Crossfade
                float2 clampedCardUV = saturate(cardUV);
                float3 art = tex2Dlod(_MainTex, float4(clampedCardUV, 0.0, 0.0)).rgb;
                float cfArt = smoothstep(0.0, 1.0, saturate(_Crossfade));
                if (cfArt < 0.999)
                {
                    float3 prevArt = tex2Dlod(_PrevMainTex, float4(clampedCardUV, 0.0, 0.0)).rgb;
                    art = lerp(prevArt, art, cfArt);
                }
                float3 col = lerp(idle, art, _HasCover);

                // 视角驱动 Fresnel 与斜向玻璃反光（省电模式保留轻量 Fresnel）
                float3 viewDir = normalize(UnityWorldSpaceViewDir(i.worldPos));
                float ndv = saturate(abs(dot(normalize(i.worldNormal), viewDir)));
                float fresnel = pow(1.0 - ndv, 2.8);
                if (_PerformanceMode > 0.5)
                {
                    col += fresnel * 0.50 * _SpecularIntensity * mask;
                }
                else
                {
                    float sheenPos = (cardUV.x + cardUV.y) - (1.18 + viewDir.x * 0.22 - viewDir.y * 0.16);
                    float diagSheen = smoothstep(0.42, 0.0, abs(sheenPos));
                    col += (diagSheen * 0.35 + fresnel * 0.65) * _SpecularIntensity * mask;
                }

                // 细边框（支持跟随封面主色）
                float3 dynamicRim = normalize(max(SampleBacklight(float2(0.5, 0.5)), 0.05)) * 0.95 + 0.18;
                float3 rimCol = lerp(_RimColor.rgb, saturate(dynamicRim), _UseCoverRim * _HasCover);
                col = lerp(col, rimCol, smoothstep(0.010, 0.0, abs(d)) * _RimColor.a);

                // 柔和外圈彩色背光 + 自然底部投影（随 AudioLink 低音律动呼吸）
                float audioBass = SampleAudioLinkBass();
                float dynBacklight = _BacklightIntensity * (1.0 + audioBass * 0.48);
                float3 ambGlow = SampleBacklight(uv - float2(0.0, -0.015));
                float glowFalloff = exp(-max(d, 0.0) * 34.0) * (1.0 - mask);
                float shadowFalloff = smoothstep(0.068, 0.0, max(d, 0.0)) * 0.42 * (1.0 - mask);
                float3 outerCol = ambGlow * (dynBacklight * _HasCover) * 0.92 + float3(0.01, 0.01, 0.015) * 0.35;
                float outerAlpha = saturate(glowFalloff * (0.45 + 0.45 * _HasCover + audioBass * 0.14 * _HasCover) + shadowFalloff);

                col = lerp(outerCol, col, mask);
                return fixed4(col, saturate(mask + outerAlpha));
            }
            ENDCG
        }
    }
}

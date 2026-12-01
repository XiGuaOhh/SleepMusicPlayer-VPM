Shader "SleepSanctuary/DanmakuGPU"
{
    Properties
    {
        [PerRendererData] _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (0,0,0,0.86)
        _OutlineWidth ("Outline Pixel Width", Range(0.5, 3.0)) = 1.6
        _EdgeFadeWidth ("左右边缘渐隐宽度 (px)", Range(0, 120)) = 56.0
        _CurveAngle ("曲面屏总弧度 (rad)", Range(-1.58, 1.58)) = 0.0
        _StageWidth ("舞台画布宽度 (px)", Float) = 1920.0
        _StageHeight ("舞台画布高度 (px)", Float) = 1080.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+3"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 canvasXY : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            float _EdgeFadeWidth;
            float _CurveAngle;
            float _StageWidth;
            float _StageHeight;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.vertex.xyz;
                o.canvasXY = p.xy;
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
                o.vertex = UnityObjectToClipPos(float4(p, 1.0));
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 严格裁剪在屏幕画布矩形内，并在左右边缘柔和渐入渐出
                float halfW = max(100.0, _StageWidth * 0.5);
                float halfH = max(100.0, _StageHeight * 0.5);
                if (abs(i.canvasXY.x) > halfW || abs(i.canvasXY.y) > halfH) discard;

                float edgeFade = 1.0;
                if (_EdgeFadeWidth > 1.0)
                {
                    edgeFade = smoothstep(halfW, halfW - _EdgeFadeWidth, abs(i.canvasXY.x));
                }

                float centerA = tex2D(_MainTex, i.texcoord).a;

                // 8-tap 柔边描边 + 轻微右下柔和投影（1 DrawCall 批处理）
                float2 off = _MainTex_TexelSize.xy * _OutlineWidth;
                float2 diag = off * 0.72;
                float cardMax = max(
                    max(tex2D(_MainTex, i.texcoord + float2( off.x, 0)).a,
                        tex2D(_MainTex, i.texcoord + float2(-off.x, 0)).a),
                    max(tex2D(_MainTex, i.texcoord + float2(0,  off.y)).a,
                        tex2D(_MainTex, i.texcoord + float2(0, -off.y)).a)
                );
                float diagMax = max(
                    max(tex2D(_MainTex, i.texcoord + float2( diag.x,  diag.y)).a,
                        tex2D(_MainTex, i.texcoord + float2(-diag.x,  diag.y)).a),
                    max(tex2D(_MainTex, i.texcoord + float2( diag.x, -diag.y)).a,
                        tex2D(_MainTex, i.texcoord + float2(-diag.x, -diag.y)).a)
                );
                float shadowA = tex2D(_MainTex, i.texcoord + float2(-off.x * 1.1, off.y * 1.2)).a * 0.55;
                float outA = max(max(cardMax, diagMax * 0.92), shadowA);

                float finalA = max(centerA, outA * _OutlineColor.a) * i.color.a * edgeFade;
                if (finalA < 0.01) discard;

                fixed3 rgb = lerp(_OutlineColor.rgb, i.color.rgb, saturate(centerA * 1.18));
                return fixed4(rgb, finalA);
            }
            ENDCG
        }
    }
}

// 切歌一次性氛围预滤波着色器：将 512x512 解码封面降采样为 64x64 纯净液态色彩场，消除文字重影并大幅降低背景采样开销。
Shader "SleepSanctuary/GPU/BackdropPrefilter"
{
    Properties
    {
        _MainTex ("解码封面纹理", 2D) = "black" {}
        _BlurRadius ("预滤波半径", Range(0.08, 0.45)) = 0.28
    }

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _BlurRadius;

            float4 frag(v2f_img i) : SV_Target
            {
                float2 uv = saturate(i.uv * 0.84 + 0.08);
                float3 acc = float3(0, 0, 0);
                float wSum = 0.0;

                // 24 点黄金角圆盘采样高阶 Mip，彻底抹平封面文字与硬边缘
                for (int k = 0; k < 24; k++)
                {
                    float fk = (float)k;
                    float fracK = (fk + 0.5) / 24.0;
                    float rad = sqrt(fracK) * _BlurRadius;
                    float ang = fk * 2.39996323;
                    float2 tapUV = saturate(uv + float2(cos(ang), sin(ang)) * rad);
                    float w = exp(-1.85 * fracK);

                    float3 cFine = tex2Dlod(_MainTex, float4(tapUV, 0.0, 3.6)).rgb;
                    float3 cWide = tex2Dlod(_MainTex, float4(tapUV, 0.0, 5.4)).rgb;
                    acc += lerp(cFine, cWide, 0.55) * w;
                    wSum += w;
                }
                acc /= max(wSum, 0.0001);

                // 柔和压缩过黑与过曝，保留纯正情绪色相
                float luma = dot(acc, float3(0.299, 0.587, 0.114));
                float softLuma = smoothstep(0.0, 1.0, luma) * 0.72 + 0.10;
                acc = saturate(softLuma + (acc - luma) * 1.25);

                return float4(acc, 1.0);
            }
            ENDCG
        }
    }
}

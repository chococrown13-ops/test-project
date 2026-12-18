// 잉크 외곽선 (2026-12-18, 참고 그림 Little City의 손그림 테두리 시안). 화면 전체 후처리.
// 깊이(1/거리의 2차 차이: 평면에서는 0)와 법선 차이로 모서리를 찾아 어둡게. _HCInk = 0이면 그대로 통과.
Shader "HandCity/Ink"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off
        Pass
        {
            Name "Ink"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float _HCInk;        // 0 끔 ~ 1 진하게
            float _HCInkWidth;   // 화소 단위 굵기 (기본 1)

            float Inv(float2 uv) { return 1.0 / LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.texcoord;
                half4 c = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv);
                if (_HCInk <= 0.001) return c;

                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                if (raw <= 0.00001) return c;     // 하늘
                #else
                if (raw >= 0.99999) return c;
                #endif
                float d0 = LinearEyeDepth(raw, _ZBufferParams);
                float2 o = _BlitTexture_TexelSize.xy * max(_HCInkWidth, 1);
                float c0 = 1.0 / d0;
                float l = Inv(uv - float2(o.x, 0)), r = Inv(uv + float2(o.x, 0));
                float b = Inv(uv - float2(0, o.y)), t = Inv(uv + float2(0, o.y));
                // 평면이면 1/거리가 화면에서 직선이라 2차 차이가 0. 모서리·겹침에서만 커짐
                float dz = max(abs(l + r - 2 * c0), abs(b + t - 2 * c0)) / c0;
                float de = saturate((dz - 0.012) * 40);

                float3 n0 = SampleSceneNormals(uv);
                float3 nl = SampleSceneNormals(uv - float2(o.x, 0)), nr = SampleSceneNormals(uv + float2(o.x, 0));
                float3 nb = SampleSceneNormals(uv - float2(0, o.y)), nt = SampleSceneNormals(uv + float2(0, o.y));
                float nd = max(max(1 - dot(n0, nl), 1 - dot(n0, nr)), max(1 - dot(n0, nb), 1 - dot(n0, nt)));
                float ne = saturate((nd - 0.25) * 4);

                float e = max(de, ne);
                e *= saturate(1 - (d0 - 260) / 520);      // 멀리는 흐리게 (선이 뭉개지지 않게)
                e *= _HCInk;
                half3 ink = c.rgb * 0.18 + half3(0.05, 0.04, 0.04);
                c.rgb = lerp(c.rgb, ink, e);
                return c;
            }
            ENDHLSL
        }
    }
}

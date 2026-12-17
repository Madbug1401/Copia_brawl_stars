// Pós-processamento das cutscenes (Built-in RP): bloom, profundidade de campo, vinheta, correção de cor e grão.
Shader "Hidden/FPSLAN/CutscenePost"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex; float4 _MainTex_TexelSize;
        sampler2D _BloomTex; sampler2D _BlurTex;
        sampler2D_float _CameraDepthTexture;
        float4 _Params;   // x limiar do bloom, y intensidade do bloom, z vinheta, w grão
        float4 _Dof;      // x foco (m), y zona nítida, z transição, w quantidade
        float4 _Grade;    // x contraste, y saturação, z exposição, w tempo
        float4 _Tint;
        float4 _Dir;

        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };

        v2f vert(appdata_img v)
        {
            v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; o.uv2 = v.texcoord;
            #if UNITY_UV_STARTS_AT_TOP
            if (_MainTex_TexelSize.y < 0) o.uv2.y = 1 - o.uv2.y;
            #endif
            return o;
        }

        half4 fragPrefilter(v2f i) : SV_Target
        {
            half3 c = min(tex2D(_MainTex, i.uv).rgb, 6);
            half br = max(c.r, max(c.g, c.b));
            half k = max(0, br - _Params.x) / max(br, 1e-4);
            return half4(c * k, 1);
        }

        half4 fragBlur(v2f i) : SV_Target
        {
            float2 d = _Dir.xy * _MainTex_TexelSize.xy;
            half3 c = tex2D(_MainTex, i.uv).rgb * 0.227027;
            c += (tex2D(_MainTex, i.uv + d * 1.3846).rgb + tex2D(_MainTex, i.uv - d * 1.3846).rgb) * 0.316216;
            c += (tex2D(_MainTex, i.uv + d * 3.2308).rgb + tex2D(_MainTex, i.uv - d * 3.2308).rgb) * 0.070270;
            return half4(c, 1);
        }

        half4 fragComposite(v2f i) : SV_Target
        {
            half3 c = tex2D(_MainTex, i.uv).rgb;
            if (_Dof.w > 0.001)
            {
                float depth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv2));
                float coc = saturate((abs(depth - _Dof.x) - _Dof.y) / _Dof.z);
                c = lerp(c, tex2D(_BlurTex, i.uv2).rgb, coc * _Dof.w);
            }
            c += tex2D(_BloomTex, i.uv2).rgb * _Params.y;
            c *= _Grade.z;
            half l = dot(c, half3(0.2126, 0.7152, 0.0722));
            c = lerp(l.xxx, c, _Grade.y);
            c = max(0, (c - 0.5) * _Grade.x + 0.5);
            c *= _Tint.rgb;
            float2 q = (i.uv - 0.5) * float2(1.0, 0.85);
            c *= lerp(1.0, smoothstep(0.80, 0.22, length(q)), _Params.z);
            float n = frac(sin(dot(i.uv * _ScreenParams.xy + _Grade.w * 37.0, float2(12.9898, 78.233))) * 43758.5453);
            c += (n - 0.5) * _Params.w;
            return half4(c, 1);
        }
        ENDCG

        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPrefilter
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragBlur
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG }
    }
    Fallback Off
}

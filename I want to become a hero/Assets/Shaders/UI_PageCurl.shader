// 씬 전환용 종이 넘김 셰이더 (UI RawImage에 씀)
//   _MainTex = 이전 화면을 찍은 사진. 오른쪽 아래 모서리부터 접혀 넘어가고, 넘어간 자리는 투명(다음 씬이 보임)
//   _Progress: 0 = 그대로, 1 = 완전히 넘어감. 코드에서 0 → 1로 올린다
//   _Aspect: 화면 가로 / 세로 (코드가 넣어 줌, 접히는 모양이 찌그러지지 않게)
Shader "UI/PageCurl"
{
    Properties
    {
        [PerRendererData] _MainTex ("Screen Shot", 2D) = "white" {}
        _Progress ("Progress", Range(0, 1)) = 0
        _Aspect ("Aspect (w / h)", Float) = 0.5625
        _Dir ("Fold Direction (toward top-left)", Vector) = (-0.55, 1, 0, 0)
        _PaperColor ("Paper Back", Color) = (0.965, 0.957, 0.933, 1)
        _InkColor ("Outline / Shadow", Color) = (0.18, 0.133, 0.184, 1)
        _Outline ("Outline Width", Float) = 0.006
        _Shadow ("Shadow Width", Float) = 0.03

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
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float _Progress, _Aspect, _Outline, _Shadow;
            float4 _Dir;
            fixed4 _PaperColor, _InkColor;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(v.vertex);
                OUT.texcoord = v.texcoord;
                return OUT;
            }

            // 화면(종이) 안인지: 가로 0 ~ _Aspect, 세로 0 ~ 1
            bool Inside(float2 p)
            {
                return p.x >= 0 && p.x <= _Aspect && p.y >= 0 && p.y <= 1;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                fixed4 shot = tex2D(_MainTex, IN.texcoord);
                shot.a = 1;
                #ifndef UNITY_COLORSPACE_GAMMA
                shot.rgb = GammaToLinearSpace(shot.rgb);   // Linear 프로젝트: 사진은 이미 감마가 적용된 색이라 한 번 되돌림 (안 하면 하얗게 뜸)
                #endif
                if (_Progress <= 0) return shot;

                float2 q = float2(IN.texcoord.x * _Aspect, IN.texcoord.y);   // 가로세로 비율을 맞춘 좌표
                float2 d = normalize(_Dir.xy);                               // 접힌 선이 나아가는 방향 (오른쪽 아래 → 왼쪽 위)
                float2 corner = float2(_Aspect, 0);                          // 들리기 시작하는 모서리 (오른쪽 아래)
                float total = dot(float2(0, 1) - corner, d);                 // 반대쪽 모서리까지 거리
                float2 fold = corner + d * (_Progress * (total + _Shadow * 2));
                float s = dot(q - fold, d);                                  // 접힌 선에서 떨어진 거리 (+ : 아직 안 넘어간 쪽)

                // 1) 이미 넘어간 자리: 투명 (다음 씬) + 접힌 선 근처에 그림자
                if (s < 0)
                    return fixed4(_InkColor.rgb, saturate(1 + s / _Shadow) * 0.35);

                // 2) 넘어가는 종이의 뒷면 (접힌 선에 비친 자리)
                float2 r = q - 2 * s * d;
                if (Inside(r))
                {
                    float edge = min(min(r.x, _Aspect - r.x), min(r.y, 1 - r.y));
                    if (edge < _Outline || s < _Outline * 0.5) return fixed4(_InkColor.rgb, 1);   // 종이 테두리
                    float shade = saturate(s / (_Shadow * 2));                                       // 접힌 선 쪽이 살짝 어둡게
                    return fixed4(_PaperColor.rgb * (0.8 + 0.2 * shade), 1);
                }

                // 3) 아직 안 넘어간 앞면 (이전 화면) + 넘어가는 종이의 그림자
                float2 r2 = q - 2 * (s - _Shadow * 0.5) * d;
                if (Inside(r2)) shot.rgb = lerp(shot.rgb, _InkColor.rgb, 0.25);
                return shot;
            }
        ENDCG
        }
    }
}

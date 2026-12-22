// SCRUM-708 start animation (GameIntro.cs). UI sprite shader with three extras:
//  _AlphaPow: the intro was designed in gamma space, the project blends in linear, so light overlays get alpha^p (p > 1) to match.
//  _SWEEP: the light band across PARADISE (masked by the word texture), _GLINT: the glint across the hut window (glass mask),
//  _WAVE: the flag cloth waves in the wind (columns shift vertically, 0 at the pole, growing to the tip).
//  _SNAP: the logo snapshot a tap fades out (premultiplied render texture, drawn with _SrcBlend = One).
// Alpha blends One / OneMinusSrcAlpha so a render texture keeps a true coverage alpha (the screen ignores it).
Shader "ParadiseTycoon/UI Intro"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _AlphaPow ("Alpha exponent", Float) = 1
        _Rect ("Sprite rect in logo px (x, y, w, h)", Vector) = (0, 0, 1, 1)
        _Fx ("Effect params", Vector) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 5
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend [_SrcBlend] OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_local __ _SWEEP _GLINT _WAVE _SNAP
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex;
            float _AlphaPow;
            float4 _Rect, _Fx;
            v2f vert (appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
            #if _WAVE
                // _Fx: x = pivot x (logo px, the pole's edge), y = cloth length, z = wave height at the tip, w = time (s)
                float xr = max((_Rect.x + uv.x * _Rect.z - _Fx.x) / _Fx.y, 1e-5);
                uv.y += _Fx.z * pow(xr, 1.3) * sin(6.2831853 * (1.4 * _Fx.w - 0.9 * xr)) / _Rect.w;
            #endif
                fixed4 t = tex2D(_MainTex, uv);
                fixed4 c = t * i.color;
            #if _SWEEP
                // _Fx: xy = band centre (logo px, y down), z = band half width (logo px); band axis tilted 20 deg clockwise
                float2 p = float2(_Rect.x + uv.x * _Rect.z, _Rect.y + (1 - uv.y) * _Rect.w) - _Fx.xy;
                float d = abs(dot(p, float2(0.9396926, 0.3420201))) / _Fx.z;
                c = fixed4(1, 1, 1, pow(1 - smoothstep(0, 1, d), 1.5) * 0.68 * t.a * i.color.a);
            #elif _GLINT
                // _Fx.x = band position along the window diagonal (mask px)
                float2 q = float2(uv.x * _Rect.z, (1 - uv.y) * _Rect.w) - 0.5;
                float d = (q.x + q.y) * 0.70710678 - _Fx.x;
                float b = exp(-(d / 3.2) * (d / 3.2)) + 0.55 * exp(-((d + 9) / 1.6) * ((d + 9) / 1.6));
                c = fixed4(1, 1, 1, saturate(b * t.a * 0.75) * i.color.a);
            #elif _SNAP
                c = t * i.color.a;
            #endif
                c.a = pow(saturate(c.a), _AlphaPow);
                return c;
            }
            ENDCG
        }
    }
}

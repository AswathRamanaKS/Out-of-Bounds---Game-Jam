// Same as UOR/Toon with alpha cut-out and no back-face culling (feathers, leaves).
Shader "UOR/ToonCutout"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (A = cut-out)", 2D) = "white" {}
        _ShadeColor ("Shade band", Color) = (0.50,0.50,0.66,1)
        _MidColor ("Mid band", Color) = (0.80,0.77,0.80,1)
        _LitColor ("Lit band", Color) = (1.05,1.0,0.92,1)
        _Band1 ("Shade to mid", Range(0,1)) = 0.32
        _Band2 ("Mid to lit", Range(0,1)) = 0.62
        _Soft ("Band softness", Range(0.001,0.2)) = 0.03
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        LOD 200
        CGPROGRAM
        #pragma surface surf Toon fullforwardshadows addshadow alphatest:_Cutoff
        #pragma target 3.0
        #include "UOR_ToonLighting.cginc"
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}

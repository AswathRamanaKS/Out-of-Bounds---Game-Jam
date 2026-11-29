// Window glass: see-through tint with a bright rim, no lighting, both sides.
Shader "UOR/Glass"
{
    Properties
    {
        _Color ("Tint (A = opacity)", Color) = (0.62,0.80,0.88,0.28)
        _RimColor ("Rim", Color) = (1,1,1,0.6)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color, _RimColor;
            struct v2f { float4 pos : SV_POSITION; float rim : TEXCOORD0; };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                float3 view = normalize(WorldSpaceViewDir(v.vertex));
                o.rim = 1 - abs(dot(n, view));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = _Color;
                c.rgb = lerp(c.rgb, _RimColor.rgb, i.rim * i.rim * _RimColor.a);
                c.a = saturate(c.a + i.rim * 0.25);
                return c;
            }
            ENDCG
        }
    }
}

#ifndef UOR_TOON_LIGHTING
#define UOR_TOON_LIGHTING
sampler2D _MainTex;
fixed4 _Color, _ShadeColor, _MidColor, _LitColor;
half _Band1, _Band2, _Soft;

struct Input { float2 uv_MainTex; };

void surf (Input IN, inout SurfaceOutput o)
{
    fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
    o.Albedo = c.rgb;
    o.Alpha = c.a;
}

half4 LightingToon (SurfaceOutput s, half3 lightDir, half atten)
{
    half ndl = saturate(dot(s.Normal, lightDir));
    half l = ndl * atten;
    half t1 = smoothstep(_Band1 - _Soft, _Band1 + _Soft, l);
    half t2 = smoothstep(_Band2 - _Soft, _Band2 + _Soft, l);
    half3 band = lerp(lerp(_ShadeColor.rgb, _MidColor.rgb, t1), _LitColor.rgb, t2);
    #ifdef UNITY_PASS_FORWARDADD
        // Point/spot lights: only light the side they reach, stepped like the sun.
        band = lerp(0, band, smoothstep(0.02, 0.12, l));
    #endif
    half4 r;
    r.rgb = s.Albedo * _LightColor0.rgb * band;
    r.a = s.Alpha;
    return r;
}
#endif

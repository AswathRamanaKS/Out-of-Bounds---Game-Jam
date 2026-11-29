// Soft cel-shaded dark silhouette for the intro human. Cheap surface shader (Built-in RP, WebGL safe).
// _Reveal blends from an unknown charcoal shape (strong cool rim, faint grain) to a readable dark-grey person.
Shader "UOR/HumanSilhouette"
{
    Properties
    {
        _Color ("Unknown base", Color) = (0.05, 0.052, 0.06, 1)
        _RevealColor ("Revealed base", Color) = (0.24, 0.23, 0.225, 1)
        _Reveal ("Reveal", Range(0, 1)) = 0
        _RimColor ("Rim", Color) = (0.38, 0.5, 0.8, 1)
        _RimPower ("Rim power", Range(1, 8)) = 3
        _RimStrength ("Rim strength", Range(0, 2)) = 0.55
        _Grain ("Grain", Range(0, 0.2)) = 0.035
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf SoftCel fullforwardshadows
        #pragma target 3.0

        fixed4 _Color, _RevealColor, _RimColor;
        half _Reveal, _RimPower, _RimStrength, _Grain;

        struct Input { float3 viewDir; float4 screenPos; };

        half4 LightingSoftCel(SurfaceOutput s, half3 lightDir, half atten)
        {
            half nl = dot(s.Normal, lightDir);
            half ramp = smoothstep(-0.05, 0.2, nl) * 0.8 + saturate(nl * 0.5 + 0.5) * 0.2;
            half4 c;
            c.rgb = s.Albedo * _LightColor0.rgb * ramp * atten;
            c.a = s.Alpha;
            return c;
        }

        float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

        void surf(Input IN, inout SurfaceOutput o)
        {
            o.Albedo = lerp(_Color.rgb, _RevealColor.rgb, _Reveal);
            half rim = pow(1.0 - saturate(dot(normalize(IN.viewDir), o.Normal)), _RimPower);
            o.Emission = _RimColor.rgb * rim * _RimStrength * (1.0 - _Reveal * 0.65);
            float2 px = floor(IN.screenPos.xy / max(IN.screenPos.w, 1e-4) * _ScreenParams.xy * 0.5);
            half g = Hash(px + floor(_Time.y * 12.0)) - 0.5;
            o.Emission += g * _Grain * (1.0 - _Reveal);
            o.Alpha = 1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}

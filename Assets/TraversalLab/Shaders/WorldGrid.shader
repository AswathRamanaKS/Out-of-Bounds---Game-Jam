// Neutral test-course surface: a world-space grid (1 m cells, heavier line every 4 m) so motion,
// scale and orientation read clearly on floors, walls and ceilings alike.
Shader "TraversalLab/WorldGrid"
{
    Properties
    {
        _Color ("Base", Color) = (0.6, 0.62, 0.65, 1)
        _LineColor ("Lines", Color) = (0.42, 0.44, 0.48, 1)
        _Cell ("Cell size", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        struct Input { float3 worldPos; float3 worldNormal; };
        fixed4 _Color, _LineColor;
        float _Cell;

        float GridLine(float2 uv, float width)
        {
            float2 g = abs(frac(uv - 0.5) - 0.5) / (fwidth(uv) * width);
            return 1 - saturate(min(g.x, g.y));
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 p = IN.worldPos / _Cell;
            float3 n = abs(IN.worldNormal);
            float2 uv = (n.x > n.y && n.x > n.z) ? p.yz : (n.y > n.z ? p.xz : p.xy);
            float lines = max(GridLine(uv, 1.0) * 0.55, GridLine(uv / 4, 1.6));
            o.Albedo = lerp(_Color.rgb, _LineColor.rgb, lines);
            o.Smoothness = 0.12;
        }
        ENDCG
    }
    FallBack "Diffuse"
}

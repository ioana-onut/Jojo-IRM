Shader "Jojo/SunriseSkybox"
{
    Properties
    {
        _Blend ("Sunrise Progress", Range(0, 1)) = 0

        _NightZenith ("Night Zenith", Color) = (0.015, 0.025, 0.06, 1)
        _NightHorizon ("Night Horizon", Color) = (0.06, 0.09, 0.16, 1)

        _DawnZenith ("Dawn Zenith", Color) = (0.42, 0.51, 0.64, 1)
        _DawnHorizon ("Dawn Horizon", Color) = (0.95, 0.65, 0.40, 1)

        _SunColor ("Sun Color", Color) = (1, 0.87, 0.62, 1)
        _SunAzimuth ("Sun Direction", Range(0, 360)) = 270
        _SunSize ("Sun Size", Range(0.5, 10)) = 3

        _SunStartElevation ("Sun Start Elevation", Range(-60, 60)) = -25
        _SunEndElevation ("Sun End Elevation", Range(-60, 60)) = -8

        _LandscapeElevation ("Landscape Elevation", Range(-60, 30)) = -15

        _NightHills ("Night Hills", Color) = (0.015, 0.022, 0.04, 1)
        _DawnHills ("Dawn Hills", Color) = (0.27, 0.28, 0.34, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"

            float _Blend;

            float4 _NightZenith;
            float4 _NightHorizon;
            float4 _DawnZenith;
            float4 _DawnHorizon;

            float4 _SunColor;
            float _SunAzimuth;
            float _SunSize;

            float _SunStartElevation;
            float _SunEndElevation;

            float _LandscapeElevation;

            float4 _NightHills;
            float4 _DawnHills;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;

                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                o.position = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;

                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 dir = normalize(i.direction);
                float progress = saturate(_Blend);

                // 1. Tranzitia culorilor cerului

                float height = pow(saturate(dir.y), 0.45);

                float3 nightSky = lerp(
                    _NightHorizon.rgb,
                    _NightZenith.rgb,
                    height
                );

                float3 dawnSky = lerp(
                    _DawnHorizon.rgb,
                    _DawnZenith.rgb,
                    height
                );

                float3 sky = lerp(
                    nightSky,
                    dawnSky,
                    progress
                );

                // 2. Pozitia soarelui

                float elevation = radians(
                    lerp(
                        _SunStartElevation,
                        _SunEndElevation,
                        progress
                    )
                );

                float azimuth = radians(_SunAzimuth);

                float3 sunDirection = float3(
                    cos(elevation) * sin(azimuth),
                    sin(elevation),
                    cos(elevation) * cos(azimuth)
                );

                float sunDot = dot(dir, sunDirection);
                float radius = radians(_SunSize);

                float sun = smoothstep(
                    cos(radius * 1.05),
                    cos(radius * 0.95),
                    sunDot
                );

                float glow = pow(
                    saturate(sunDot),
                    100.0
                );

                float visibility = smoothstep(
                    0.05,
                    0.5,
                    progress
                );

                sky += _SunColor.rgb * glow
                       * visibility * 0.18;

                sky = lerp(
                    sky,
                    _SunColor.rgb,
                    sun * visibility
                );

                // 3. Peisajul exterior

                float angle = atan2(dir.x, dir.z);

                float distantHills =
                    0.025
                    + sin(angle * 3.0) * 0.018
                    + sin(angle * 7.0) * 0.012
                    + sin(angle * 13.0) * 0.006;

                float nearHills =
                    -0.035
                    + sin(angle * 5.0 + 1.0) * 0.015
                    + sin(angle * 11.0) * 0.009;

                float viewElevation = degrees(
                    asin(clamp(dir.y, -1.0, 1.0))
                );

                float distantHillElevation =
                    degrees(asin(distantHills))
                    + _LandscapeElevation;

                float nearHillElevation =
                    degrees(asin(nearHills))
                    + _LandscapeElevation;

                float3 hillColor = lerp(
                    _NightHills.rgb,
                    _DawnHills.rgb,
                    progress
                );

                if (viewElevation < distantHillElevation)
                {
                    sky = hillColor;
                }

                if (viewElevation < nearHillElevation)
                {
                    sky = hillColor * 0.55;
                }

                return float4(sky, 1);
            }

            ENDCG
        }
    }

    Fallback Off
}
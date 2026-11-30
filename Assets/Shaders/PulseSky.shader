Shader "Pulse/Sky"
{
    Properties
    {
        _ZenithColor ("Zenith Color", Color) = (0.14, 0.34, 0.68, 1)
        _HorizonColor ("Horizon Color", Color) = (0.68, 0.80, 0.92, 1)
        _GroundColor ("Ground Color", Color) = (0.22, 0.25, 0.22, 1)
        _SunGlowColor ("Sun Glow Color", Color) = (1.0, 0.82, 0.56, 1)
        _CloudLitColor ("Cloud Lit Color", Color) = (1.0, 0.97, 0.92, 1)
        _CloudShadowColor ("Cloud Shadow Color", Color) = (0.50, 0.60, 0.74, 1)
        _CloudCoverage ("Cloud Coverage", Range(0.2, 0.85)) = 0.50
        _CloudSpeed ("Cloud Drift Speed", Range(0, 0.05)) = 0.008
        _SunSize ("Sun Disc Size", Range(0.005, 0.08)) = 0.022
        _Exposure ("Exposure", Range(0.5, 2.0)) = 1.08
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir        : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _ZenithColor;
                float4 _HorizonColor;
                float4 _GroundColor;
                float4 _SunGlowColor;
                float4 _CloudLitColor;
                float4 _CloudShadowColor;
                float  _CloudCoverage;
                float  _CloudSpeed;
                float  _SunSize;
                float  _Exposure;
            CBUFFER_END

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                float2x2 rot = float2x2(0.80, -0.60, 0.60, 0.80);
                for (int i = 0; i < 5; i++)
                {
                    v += a * Noise2D(p);
                    p = mul(rot, p) * 2.04 + float2(17.1, 31.7);
                    a *= 0.5;
                }
                return v;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                // Main directional sun direction (fallback to warm late-afternoon angle)
                float3 sunDir = normalize(length(_MainLightPosition.xyz) > 0.001 ? _MainLightPosition.xyz : float3(0.55, 0.50, -0.66));
                float sunDot = saturate(dot(d, sunDir));

                // 1. Atmospheric Rayleigh + Mie sky gradient
                float upT = pow(saturate(y), 0.52);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, upT);

                // Warm golden-hour horizon scatter near sun azimuth
                float horizonBand = exp(-abs(y) * 5.2);
                float sunHorizon = pow(sunDot, 3.0) * horizonBand;
                float sunHalo = pow(sunDot, 14.0) * 0.45 + pow(sunDot, 96.0) * 0.85;
                sky += _SunGlowColor.rgb * (sunHorizon * 0.55 + sunHalo * 0.48);

                // Crisp solar disc
                float sunDisc = smoothstep(cos(_SunSize * 1.15), cos(_SunSize * 0.72), dot(d, sunDir));
                sky += _SunGlowColor.rgb * sunDisc * 3.8;

                // 2. Multi-layered drifting cumulus & high wispy cirrus clouds (above horizon)
                if (y > 0.008)
                {
                    float2 wind = float2(_Time.y * _CloudSpeed, _Time.y * _CloudSpeed * 0.35);

                    // Project ray onto curved sky dome plane for natural perspective
                    float2 uvCumulus = d.xz / (y + 0.16) * 0.58 + wind;
                    float2 uvCirrus  = d.xz / (y + 0.24) * 1.35 + wind * 1.7 + float2(9.2, 4.7);

                    // Cumulus base density + sunlit offset sample for realistic 3D self-shadowing
                    float nBase = Fbm(uvCumulus);
                    float nDetail = Noise2D(uvCumulus * 6.5 - wind * 2.0);
                    float cRaw = nBase * 0.82 + nDetail * 0.18;
                    float cMask = smoothstep(_CloudCoverage, _CloudCoverage + 0.28, cRaw);

                    // Directional light-marching offset toward sun for bright sunlit tops & cool undersides
                    float2 sunStep = normalize(sunDir.xz + 1e-4) * 0.11;
                    float nSun = Fbm(uvCumulus + sunStep);
                    float lightAmt = saturate(0.52 + (cRaw - nSun) * 2.8 + pow(sunDot, 5.0) * 0.55);

                    // Silver-lining rim near the sun
                    float silverLining = pow(sunDot, 10.0) * smoothstep(0.0, 0.45, cMask) * (1.0 - cMask * 0.65);
                    float3 cloudCol = lerp(_CloudShadowColor.rgb, _CloudLitColor.rgb, lightAmt);
                    cloudCol += _SunGlowColor.rgb * silverLining * 0.85;

                    // High wispy cirrus streaks
                    float cirrus = smoothstep(0.60, 0.86, Fbm(uvCirrus * float2(1.0, 2.2))) * 0.30;
                    float3 cirrusCol = lerp(_CloudLitColor.rgb, _SunGlowColor.rgb, pow(sunDot, 4.0) * 0.5);

                    // Soft horizon aerial perspective fade so clouds melt naturally into the distance
                    float horizonFade = smoothstep(0.015, 0.22, y);
                    sky = lerp(sky, cirrusCol, cirrus * horizonFade * 0.65);
                    sky = lerp(sky, cloudCol, cMask * horizonFade * 0.90);
                }

                // 3. Soft distant horizon mist + ground hemisphere blend
                float mist = exp(-abs(y) * 18.0) * 0.28;
                sky = lerp(sky, _HorizonColor.rgb * 1.02 + _SunGlowColor.rgb * (sunHorizon * 0.25), mist);

                if (y < 0.0)
                {
                    float gT = saturate(-y * 4.5);
                    sky = lerp(_HorizonColor.rgb * 0.85, _GroundColor.rgb, pow(gT, 0.6));
                }

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}

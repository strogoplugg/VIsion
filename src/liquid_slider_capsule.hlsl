// VISION Launcher v3.3.0 — Exact Liquid-Glass-v5 Slider Capsule Optical Shader (WPF ps_2_0)
// Runs on BOTH GPU hardware AND WPF software/RenderTargetBitmap (<=64 ALU slots).

float4 optics : register(c3);
#ifdef HD
sampler2D behind : register(s1);
#endif
sampler2D trackTex : register(s0);
float4 box     : register(c0); // x=renderW, y=renderH, z=centerX, w=centerY
float4 capsule : register(c1); // x=seg(a-b), y=b, z=invRimSpan(1.92/b), w=clarity
float4 motion  : register(c2); // x=dispScale, y=invW, z=invH, w=lightX

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = uv * box.xy;
    float2 rel = p - box.zw;

    // Exact stadium SDF (semicircular ends of radius b)
    float2 dvec = float2(rel.x - clamp(rel.x, -capsule.x, capsule.x), rel.y);
    float invArc = rsqrt(dot(dvec, dvec) + 0.0001);
    float dep = capsule.y - (1.0 / invArc);
    float cover = saturate(0.5 + dep * 1.25);

    // Base track + soft contact shadow
    float4 srcBase = tex2D(trackTex, uv);
    float shD = saturate(1.0 + dep * 0.14);
    float4 under = float4(srcBase.rgb, srcBase.a + (1.0 - srcBase.a) * (0.18 * shD * shD));

    // Analytical normal & optical bevel refraction of real underlying track
    float2 n = dvec * invArc;
    float rim = saturate(1.0 - max(0.0, dep) * capsule.z);
    float tilt = rim * rim;
    float2 refrPx = p - n * (tilt * motion.x) - float2(0.028 * rel.x, rel.y * (0.025 + 0.65 * tilt * abs(n.x)));
    float4 srcRefr = tex2D(trackTex, clamp(refrPx * motion.yz, 0.001, 0.999));

#ifdef HD
    float2 delta=n*motion.yz*tilt*1.3;
    float2 at=refrPx*motion.yz;
    srcRefr.r=tex2D(trackTex,at-delta).r;
    srcRefr.b=tex2D(trackTex,at+delta).b;
    float2 step=motion.yz*optics.w*.28;
    srcRefr=srcRefr*.5+(tex2D(trackTex,at+step)+tex2D(trackTex,at-step))*.25;
    float4 scene = tex2D(behind, at);
    scene.r=tex2D(behind,at-delta).r;
    scene.b=tex2D(behind,at+delta).b;
    srcRefr += scene*(1-srcRefr.a);
    float l=dot(srcRefr.rgb,float3(.299,.587,.114));
    srcRefr.rgb=clamp(lerp(l.xxx,srcRefr.rgb,optics.z)*optics.y,0,srcRefr.a);
#endif
    // Directional specular rim + glass veil
    float face = dot(n, float2(motion.w, -0.82));
    float spec = face * face;
    spec *= spec;
    float rimBand = saturate(1.0 - abs(dep - 0.85) * 0.55);
    float white = saturate((0.46 + 0.48 * spec) * rimBand * rimBand + 0.22 * spec * tilt);
#ifdef HD
    white=saturate(white*optics.x);
#endif
    float veil = 0.12 + 0.14 * tilt;

    // Crossfade: opaque pearl-white (clarity=0) <-> refracting optical glass (clarity=1)
    float4 tinted = srcRefr + (1.0 - srcRefr.a) * veil;
    float4 glass = lerp(tinted, float4(1.0, 1.0, 1.0, 1.0), white);
    float4 surf = lerp(float4(0.99, 0.995, 1.0, 1.0), glass, capsule.w);

    return lerp(under, surf, cover);
}

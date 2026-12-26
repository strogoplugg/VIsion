// VISION Launcher v3.1.0 — Apple Liquid Glass Optical Material (WPF ps_3_0)
// Adapted from physical superellipse SDF + Snell's law bevel refraction + Fresnel rim + chromatic dispersion + contrast adaptation.

float4 material : register(c3); // blur, exposure, saturation, flyout progress (-1 for normal)
sampler2D backdrop : register(s0);
float4 geom     : register(c0); // x=width, y=height, z=cornerRadius, w=bendStrength
float4 lighting : register(c1); // x=lightDirX, y=lightDirY, z=shineStrength, w=contrastAdapt
float4 tint     : register(c2); // rgb=VISION glass tint, a=baseTintAlpha

float roundedBoxSdf(float2 p, float2 halfSize, float radius)
{
    float2 q = abs(p) - halfSize + radius;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
}

float3 sampleSoft(float2 uv, float2 stepUv)
{
    float3 c = tex2D(backdrop, clamp(uv, 0.002, 0.998)).rgb * 0.40;
    c += tex2D(backdrop, clamp(uv + float2( stepUv.x,  stepUv.y), 0.002, 0.998)).rgb * 0.15;
    c += tex2D(backdrop, clamp(uv + float2(-stepUv.x,  stepUv.y), 0.002, 0.998)).rgb * 0.15;
    c += tex2D(backdrop, clamp(uv + float2( stepUv.x, -stepUv.y), 0.002, 0.998)).rgb * 0.15;
    c += tex2D(backdrop, clamp(uv + float2(-stepUv.x, -stepUv.y), 0.002, 0.998)).rgb * 0.15;
    return c;
}

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 size = max(geom.xy, float2(2.0, 2.0));
    float2 halfSize = size * 0.5;
    float r = min(geom.z, min(halfSize.x, halfSize.y));
    float bend = geom.w;
    float shine = lighting.z;
    float adapt = lighting.w;

    float2 p = (uv - 0.5) * size;
    float dist = roundedBoxSdf(p, halfSize, r);
    float bulb = 0;
    if (material.w >= 0) {
        float t = material.w;
        float2 ball = p - float2(0, halfSize.y-23);
        // At rest both SDFs coincide. At full travel the lower edge meets the
        // circle exactly at its top. A smooth union keeps a continuous neck.
        float2 panel = ball + float2(0, 136*t);
        halfSize = lerp(float2(21,21),float2(123,115),t);
        r = 21+10*t;
        float panelD = roundedBoxSdf(panel,halfSize,r);
        float ballD = length(ball)-21;
        float k = max(.001,32*t);
        bulb = saturate(.5+.5*(panelD-ballD)/k);
        dist = lerp(panelD,ballD,bulb)-k*bulb*(1-bulb);
        p = lerp(panel,ball,bulb);
    }
    float depth = -dist;
    float minR = lerp(max(6.0, min(halfSize.x, halfSize.y)),21,bulb);
    float scale = clamp(minR / 44.0, 0.65, 1.55);

    // Anti-aliased coverage
    float cover = saturate(depth * 0.85 + 0.5);
    if (cover <= 0.001)
        return float4(0.0, 0.0, 0.0, 0.0);

    // Analytical outward normal of rounded-rect bevel
    float2 q = abs(p) - halfSize + r;
    float2 grad = (q.x > 0.0 && q.y > 0.0) ? q : ((q.x > q.y) ? float2(1.0, 0.0) : float2(0.0, 1.0));
    float gradLen = max(0.0001, length(grad));
    float2 n = sign(p) * (grad / gradLen);
    if(material.w>=0) n=normalize(lerp(n,normalize(p+0.0001),bulb)+0.0001);
    float2 radial = p / max(halfSize, float2(1.0, 1.0));

    // Bevel slope & Snell's law refraction (n_ior = 1.49)
    float h = max(0.0, depth);
    float rim = saturate(1.0 - h / (minR * 0.36));
    float tilt = pow(rim, 2.6);
    float theta = tilt * 1.46;
    float sinT = clamp(sin(theta) / 1.49, -0.99, 0.99);
    float beta = theta - asin(sinT);

    float2 dir = lerp(n, radial, 0.45);
    float2 dispPx = (dir * tan(beta) * minR * 0.82 + p * 0.055) * bend;
    // Sidebar lens: keep central type readable and curve strokes at the bevel.
    if(material.w < -1.5){
        float shoulder = saturate(1.0 - h / (minR*.85));
        dispPx = (p * float2(.046,.078) + n * (4.8*shoulder*shoulder + 3.2*tilt)) * bend;
    }
    float2 refrUv = uv - dispPx / size;

    // Chromatic dispersion at curved edges
    float2 chromaUv = (dir * (tilt * 2.6 + 0.05) * scale * bend) / size;
    float2 blurStep = (material.x * scale * .45) / size;
    float3 col;
    col.r = sampleSoft(refrUv - chromaUv, blurStep).r;
    col.g = sampleSoft(refrUv, blurStep).g;
    col.b = sampleSoft(refrUv + chromaUv, blurStep).b;

    // Fresnel internal reflection along edge bevel
    float edge = h / scale;
    float fresnel = exp(-edge * 0.21);
    float3 envRef = tex2D(backdrop, clamp(uv - (dir * minR * (1.25 - edge * 0.06) * bend) / size, 0.002, 0.998)).rgb;
    col = lerp(col, envRef, 0.55 * fresnel);

    // Thickness internal shadow band (gives glass real volume)
    col *= (1.0 - 0.32 * exp(-abs(edge - 3.6) * 0.58));

    // Contrast adaptation to background luminance + VISION emerald tint
    float luma = dot(col, float3(0.299, 0.587, 0.114));
    col = saturate(lerp(luma.xxx,col,material.z)*material.y);
    float adaptiveAlpha = saturate(tint.a + adapt * (luma - 0.35) * 0.35);
    col = lerp(col, tint.rgb, adaptiveAlpha);

    // Dynamic directional specular + sharp glint + crisp hairline silhouette
    float2 lightDir = normalize(lighting.xy + float2(0.0001, 0.0001));
    float facing = abs(dot(n, lightDir));
    float spec = pow(facing, 4.0);
    float glint = pow(facing, 24.0);
    float sky = 0.5 - radial.y * 0.5;

    float gloss = (0.11 * tilt + 0.22 * fresnel) * (0.30 + 0.70 * spec);
    gloss += 0.42 * glint * exp(-edge * 0.10);
    gloss += 0.28 * exp(-abs(edge - 6.0) * 0.48) * spec;

    float hairline = 1.0 - smoothstep(0.35, 1.45, abs(edge - 1.0));
    if(material.w < -1.5) hairline=0;
    gloss += hairline * (0.34 + 0.58 * spec + 0.44 * glint);
    gloss += (0.04 + 0.46 * spec) * exp(-abs(edge - 2.1) * 1.75);
    gloss += 0.10 * pow(max(sky, 0.0), 4.0);

    col = lerp(col, float3(0.95, 1.0, 0.98), saturate(gloss * shine));
    col += float3(0.08, 0.12, 0.10) * spec * hairline * shine;

    // Premultiplied alpha for WPF ShaderEffect
    return float4(col * cover, cover);
}

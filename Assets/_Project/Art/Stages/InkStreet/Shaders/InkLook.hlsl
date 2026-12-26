#ifndef CH_INK_LOOK
#define CH_INK_LOOK
// How the ink street is drawn. Tone is worked out in the values of the picture (sRGB), as it would be on paper.

float4 _InkSun;    // the way to the sun
float4 _InkSlide;  // xy: pixels by which dots and hatching go along with the picture when the camera moves
float _InkFight;   // 1 in the fight: no red at the height of the fighters, quieter behind them
float _InkNight;   // 1 in an entrance by night: the street in white lines on black, held back
float4 _InkFlip;   // xyz where a super began, w metres that its ink has spread; negative while it draws back
float4 _InkSpeed;  // xy where a hard hit landed (0 to 1 over the picture), z how strong its speed lines are, w a number for each of its drawings

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float3 normalWS : TEXCOORD1;
    float2 uv : TEXCOORD2;
    float depth : TEXCOORD3;
};

Varyings vert(Attributes v)
{
    Varyings o;
    float3 p = v.positionOS.xyz, n = v.normalOS;
    Move(p, n, v.marks, v.uv1, v.uv2);
    o.positionWS = TransformObjectToWorld(p);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(n);
    o.uv = v.uv;
    o.depth = o.positionCS.w;
    return o;
}

float RawDepth(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture, sampler_PointClamp, uv, 0).r; }
half4 Around(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_CameraNormalsTexture, sampler_PointClamp, uv, 0); }

half Line(half x, half sharp) { return saturate(x * sharp + 0.5h); }
half Luma(half3 c) { return dot(c, half3(0.299h, 0.587h, 0.114h)); }

// Dots and hatching for a tone from 0 (paper) to 1 (black): x grey dots, y ink. They have the same size on every screen.
half2 Screen(half t, float2 px, half wobble)
{
    float2 a = px * (3.14159 / 5.2 / 1.414);
    half dots = (cos(a.x + a.y) * cos(a.x - a.y) + 1) * 0.5h;
    float2 h = float2(px.x + px.y, px.x - px.y) / (6.4 * 1.414) + wobble;
    half2 stripes = abs(frac(h) - 0.5) * 2;
    half grey = Line(dots - (1 - clamp((t - 0.17h) * 1.25h, 0, 0.62h)), 4) * step(0.17h, t);
    half one = Line(clamp((t - 0.50h) * 1.9h, 0, 0.8h) - stripes.x, 3.2h) * step(0.50h, t);
    half two = Line(clamp((t - 0.64h) * 2.2h, 0, 0.8h) - stripes.y, 3.2h) * step(0.64h, t);
    return half2(grey, max(max(one, two) * 0.88h, Line(t - 0.80h, 26)));
}

// The glow of the lamps of an entrance on a street by night
half3 Lamps(float3 at, half3 n, float2 uv)
{
    half3 sum = 0;
    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = at;
    inputData.normalizedScreenSpaceUV = uv;
    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light lamp = GetAdditionalLight(lightIndex, at, half4(1, 1, 1, 1));
        sum += lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation * saturate(dot(n, lamp.direction)));
    LIGHT_LOOP_END
    #endif
    return sum;
}

half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
{
    float2 size = _ScreenParams.xy, uv = i.positionCS.xy / size;
    float K = size.y / 1080, z = i.depth;
    float2 px = i.positionCS.xy / K;
    float2 one = K / size;

    // ------------------------------------------------ what lies here and around, from the pass before
    float d0 = RawDepth(uv);
    half4 n0 = Around(uv);
    bool fighterHere = n0.a < 0.05h;
    float seen = LinearEyeDepth(d0, _ZBufferParams);
    half near = saturate((26 - z) / 12);

    float spread = 0; // how far the ink of a super has come, against this point
    half flipped = _InkNight;
    if (_InkFlip.w != 0)
    {
        float3 off = i.positionWS - _InkFlip.xyz;
        float rough = 1 + 0.35 * (SAMPLE_TEXTURE2D_LOD(_Paper, sampler_Paper, uv * float2(1.8, 1) * 1.5, 0).g - 0.5);
        spread = length(off) * rough;
        flipped = _InkFlip.w > 0 ? step(spread, _InkFlip.w) : step(-_InkFlip.w, spread);
    }
    // the project is linear, so Unity has turned the colours of the material into light: back to what was picked
    half3 paper = LinearToSRGB(_PaperColor.rgb), ink = LinearToSRGB(_InkColor.rgb);
    half shine = _InkNight > 0.5h ? 0.42h : 0.92h;
    half3 lineColor = flipped > 0.5h ? lerp(ink, paper, shine) : ink;

    // covered by something nearer, which only shares the edge of the pixel: that edge is a line
    if (seen < z * 0.985 - 0.03) return half4(SRGBToLinear(fighterHere ? half3(0.043, 0.039, 0.078) : lineColor), 1);

    static const float2 Way[8] = { float2(1, 0), float2(0, 1), float2(0.7, 0.7), float2(0.7, -0.7), float2(-1, 0), float2(0, -1), float2(-0.7, -0.7), float2(-0.7, 0.7) };
    half inner = 0, outer = 0, rim = 0, body = 0;
    half reach = lerp(1.0h, 1.7h, near);
    {
        float d[8];
        UNITY_LOOP for (uint k = 0; k < 8; k++)
        {
            float2 to = Way[k] * one;
            half4 n = Around(uv + to * 1.1);
            half other = step(0.05h, n.a);
            half differs = max(step(0.62h, dot(abs(n.rgb - n0.rgb), 1)), step(0.0025h, abs(n.a - n0.a)));
            inner += differs * other * (k % 4 < 2 ? 0.17h : 0.1h);
            d[k] = RawDepth(uv + to * reach);
            body += step(Around(uv + to * 2.0).a, 0.05h) + step(Around(uv + to * 3.9).a, 0.05h);
            rim += step(Around(uv + to * 5.5).a, 0.05h) + step(Around(uv + to * 10).a, 0.05h);
        }
        // a plane is straight in the depth buffer, whichever way it is turned; a step is not
        UNITY_LOOP for (int q = 0; q < 4; q++) outer += step(0.035, abs(d[q] + d[q + 4] - 2 * d0) / max(d0, 1e-6)) * (q < 2 ? 0.34h : 0.24h);
    }
    if (_Kind > 2.5) inner = 0; // the house draws the line against the sky, thick enough for both

    // ------------------------------------------------ the picture on it, and the light
    half3 art = saturate(SAMPLE_TEXTURE2D(_Art, sampler_Art, i.uv).rgb * _Lift);
    half3 normal = normalize(i.normalWS) * (front ? 1 : -1);
    half3 grain = SAMPLE_TEXTURE2D(_Paper, sampler_Paper, (px + _InkSlide.xy) / 512).rgb;
    half red = saturate((art.r - max(art.g, art.b) - 0.2h) * 7);
    float2 up = uv;
    if (_ProjectionParams.x > 0) up.y = 1 - up.y; // 0 at the foot of the picture
    half behind = _InkFight * smoothstep(3.0, 6.0, i.positionWS.z) * smoothstep(0.80h, 0.55h, up.y); // where the fighters are seen
    red *= lerp(1, saturate((up.y - 0.60h) * 22), _InkFight);

    half t;
    if (_Kind > 2.5) t = 0;
    else
    {
        half shade = 1;
        #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
        if (z < 45) shade = MainLightRealtimeShadow(TransformWorldToShadowCoord(i.positionWS));
        #endif
        // on the floor of the fight a shadow is hatched, further back it is only dotted
        half deep = smoothstep(5.0, 3.0, i.positionWS.z) * step(0.5h, normal.y) * 0.17h;
        half lit = 0.60h - deep + (0.52h + deep * 1.41h) * saturate(dot(normal, _InkSun.xyz)) * shade;
        lit *= normal.y < -0.5h ? 0.72h : 1;
        t = saturate(1 - Luma(art) * lit * 1.06h);
    }
    half haze = saturate((z - 22) / 83) * 0.72h * step(_Kind, 2.5);
    haze *= lerp(1, 0.35h, red);

    // ------------------------------------------------ drawn on paper
    float2 at = px + _InkSlide.xy;
    half2 screen = Screen(t, at, grain.b * 0.25h);
    half3 c = paper * (1 + 0.05h * (grain.r - 0.5h));
    c = lerp(c, LinearToSRGB(_DotColor.rgb), screen.x * 0.75h * (1 - red) * (1 - 0.45h * behind));
    c = lerp(c, ink, screen.y * (1 - red) * (1 - 0.5h * behind));
    half3 paint = LinearToSRGB(_RedColor.rgb) * (1 - 0.5h * saturate(0.62h - art.r)) * (1 + 0.10h * (grain.b - 0.5h));
    c = lerp(c, paint, red);
    if (_Kind > 2.5) // clouds in ink wash
    {
        half2 wash = SAMPLE_TEXTURE2D_LOD(_Paper, sampler_Paper, i.uv * float2(3, 1.4) + float2(_InkTime * 0.0012, 0), 0).gb;
        c = lerp(c, half3(0.718, 0.702, 0.706), saturate((wash.x + 0.3h * wash.y - 0.72h) * 2.6h) * 0.55h * smoothstep(0, 0.12, i.uv.y));
    }
    c = lerp(c, paper, haze);

    half press = 0.75h + 0.5h * grain.b;
    half far = saturate(1.2 - z / 95);
    half pen = max(saturate(inner * 1.5h * press) * max(far, 0.12h), saturate(outer * 1.6h) * clamp(1.35 - z / 95, 0.2, 1));
    pen *= 1 - 0.45h * behind;
    c = lerp(c, ink, pen);

    if (_InkSpeed.z > 0.01)
    {
        float2 to = (up - _InkSpeed.xy) * float2(size.x / size.y, 1);
        float slot = (atan2(to.y, to.x) / 6.2832 + 0.5) * 230, mine = floor(slot);
        float3 dice = frac(sin((mine + _InkSpeed.w * 17) * float3(12.9898, 78.233, 37.719)) * 43758.5453);
        half stripe = step(0.62, dice.x) * Line((0.10h + 0.40h * dice.y) * saturate((length(to) - 0.40 - 0.25 * dice.z) * 1.7) * _InkSpeed.z - abs(frac(slot) - 0.5h), 8);
        c = lerp(c, ink, stripe * 0.92h);
    }

    // ------------------------------------------------ white on black
    if (flipped > 0.5h)
    {
        half3 turned = lerp(ink, paper, (1 - Luma(c)) * shine);
        c = lerp(turned, c * (_InkNight > 0.5h ? 0.45h : 1), red);
        if (_InkNight > 0.5h)
        {
            half3 glow = Lamps(i.positionWS, normal, uv);
            half much = 1 - exp(-0.30h * max(glow.r, max(glow.g, glow.b)));
            half3 tint = glow / max(0.001h, max(glow.r, max(glow.g, glow.b)));
            half2 pool = Screen(1 - much * 0.8h * (0.4h + 0.6h * Luma(art)), at, 0);
            c = max(c, tint * (0.16h * much + 0.30h * (1 - pool.y) * much));
        }
    }
    if (_InkFlip.w != 0) // the wet edge of the spreading ink
        c = lerp(c, flipped > 0.5h ? ink : paper, saturate(1 - abs(spread - abs(_InkFlip.w)) / 0.35));

    // ------------------------------------------------ fighters stand clear of it
    half clear = smoothstep(0.05h, 0.38h, rim / 16), edge = smoothstep(0.06h, 0.36h, body / 16);
    c = lerp(c, flipped > 0.5h ? ink : paper, clear * (_InkNight > 0.5h ? 0 : 1));
    c = lerp(c, half3(0.043, 0.039, 0.078), edge);
    return half4(SRGBToLinear(c), 1);
}
#endif

#ifndef CH_INK_MOTION
#define CH_INK_MOTION
// What moves on the ink street moves here, in the vertex shader: the wind, the crowd, the birds, the loose pages, the steam.
// InkStreet.cs sets the few numbers it depends on.

TEXTURE2D(_Art); SAMPLER(sampler_Art);
TEXTURE2D(_Paper); SAMPLER(sampler_Paper);

CBUFFER_START(UnityPerMaterial)
    half4 _PaperColor, _InkColor, _DotColor, _RedColor;
    float _Lift, _Kind;
CBUFFER_END

float _InkTime;   // seconds
float _InkGust;   // 0 a light wind, 1 the blast of a hard hit
float _InkRattle; // 0 to 1: signs shake on their hooks
float _InkCheer;  // 0 to 1: the share of the crowd that is on its feet
float _InkBurst;  // seconds since the birds and the pages were last blown up

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    half4 marks : COLOR;
    float2 uv : TEXCOORD0;
    float2 uv1 : TEXCOORD1;
    float2 uv2 : TEXCOORD2;
};

float3 TurnY(float3 p, float a) { float s = sin(a), c = cos(a); return float3(c * p.x + s * p.z, p.y, c * p.z - s * p.x); }
float3 TurnX(float3 p, float a) { float s = sin(a), c = cos(a); return float3(p.x, c * p.y - s * p.z, s * p.y + c * p.z); }

void Sway(inout float3 p, half4 marks)
{
    float turn = marks.g * 6.2832;
    if (marks.b > 0.5) // on hooks: still until somebody is hit hard
    {
        p.xy += float2(0.075, 0.03) * marks.r * _InkRattle * sin(_InkTime * 46 + turn * 7);
        return;
    }
    float t = _InkTime * (1.5 + 2 * _InkGust);
    float wave = sin(t + turn + p.x * 0.5) + 0.45 * sin(t * 2.3 + turn * 3 - p.y * 1.7);
    p.xz += float2(0.10, 0.07) * marks.r * (wave * (0.6 + 1.6 * _InkGust) + 1.5 * _InkGust);
}

#define WAY 46.0 // metres that a passer-by walks before starting over

void Walk(inout float3 p, inout float3 n, half4 marks, float2 uv1, inout bool shown)
{
    float gone = uv1.x + uv1.y * _InkTime;
    float at = gone - WAY * floor(gone / WAY);
    shown = (frac(_InkTime * abs(uv1.y) * 0.9 + marks.g) > 0.5) == (marks.b > 0.5);
    p.y += 0.02 * abs(sin(_InkTime * abs(uv1.y) * 0.9 * 6.2832));
    // in and out by a side street, behind the house fronts
    float out_ = max(saturate(1 - at / 5), saturate((at - WAY + 5) / 5));
    p.x += (p.x < 0 ? -5 : 5) * out_;
    p.z += at;
}

void Stand(inout float3 p, half4 marks, float2 uv1, inout bool shown)
{
    bool up = uv1.x < _InkCheer;
    shown = up == (marks.b > 0.5);
    float turn = marks.g * 6.2832, high = marks.r;
    if (up)
    {
        float beat = _InkTime * (1.7 + 0.6 * marks.g) + marks.g;
        p.y += 0.13 * abs(sin(beat * 3.1416)) * (0.4 + 0.6 * _InkCheer);
        p.x += 0.05 * saturate(high * 2 - 1.2) * sin(beat * 9.4 + turn);
    }
    else
    {
        p.x += 0.035 * high * high * sin(_InkTime * 0.9 + turn);
        p.y += 0.008 * high * sin(_InkTime * 1.9 + turn);
    }
}

void Fly(inout float3 p, inout float3 n, half4 marks, float3 middle, inout bool shown)
{
    float3 d = p - middle;
    float r = marks.g, side = frac(r * 7.31) < 0.5 ? -1 : 1, s = _InkBurst - r * 0.35;
    if (marks.r > 0.8) // a bird: up and away, and back to its wire when it is quiet again
    {
        const float Away = 13;
        bool flying = s > 0 && s < Away;
        float frame = flying ? (frac(_InkTime * 5.5 + r) < 0.5 ? 0.5 : 1) : 0;
        shown = abs(marks.b - frame) < 0.2;
        if (!flying) return;
        bool back = s > Away * 0.5;
        float f = back ? Away - s : s;
        float3 to = normalize(float3(side * (0.35 + frac(r * 3.7)), 0.55 + 0.5 * frac(r * 11.3), 0.5 * frac(r * 5.1)));
        float yaw = atan2(-to.x, -to.z) + (back ? 3.1416 : 0);
        d = TurnY(d * 1.15, yaw);
        n = TurnY(n, yaw);
        p = middle + d + to * (3.2 * f + 0.55 * f * f) + float3(0, 0.12 * sin(_InkTime * 11 + r * 40), 0);
    }
    else if (marks.r > 0.4) // a page: blown up and out of the picture; later the wind brings another one along
    {
        if (s <= 0 || s > 11) return;
        float size = 1;
        if (s < 3.4)
        {
            float tumble = s * (4 + 3 * r);
            d = TurnY(TurnX(d, tumble), tumble * 0.6);
            n = TurnY(TurnX(n, tumble), tumble * 0.6);
            p = middle + float3(side * 7 * (1 - exp(-0.9 * s)), (1.3 + 2.2 * r) * sin(min(s / 3.4, 1) * 3.1416) + 0.25 * sin(s * 5 + r * 9) * saturate(s), 0.8 * sin(s * 2 + r * 6) * saturate(s));
            size = saturate((3.4 - s) * 3);
        }
        else
        {
            float u = saturate((s - 7.5 - r) / 2.5), rest = 1 - u;
            p = middle + float3(-side * 9 * rest * rest, 0.10 * abs(sin(u * 14)) * rest, 0);
            d = TurnY(d, rest * 5);
            size = saturate(u * 8);
        }
        p += d * size;
    }
    else // a puff of steam
    {
        float f = frac(_InkTime * 0.33 + r);
        p = middle + d * sin(f * 3.1416) * (0.5 + 0.9 * f) + float3(0.25 * sin(f * 5 + r * 20) + 0.5 * f * f, 1.5 * f, -0.25 * f);
    }
}

void Move(inout float3 p, inout float3 n, half4 marks, float2 uv1, float2 uv2)
{
    if (_Kind < 0.5) { Sway(p, marks); return; }
    if (_Kind > 2.5) return;
    bool shown = true;
    if (_Kind > 1.5) Fly(p, n, marks, float3(uv1.x, uv2.x, uv1.y), shown);
    else if (abs(uv1.y) > 0.01) Walk(p, n, marks, uv1, shown);
    else Stand(p, marks, uv1, shown);
    if (!shown) p = 0; // the other frame of it is on: all its faces fall into one point
}
#endif

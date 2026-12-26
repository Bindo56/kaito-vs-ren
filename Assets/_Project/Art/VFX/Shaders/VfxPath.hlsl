#ifndef CH_VFX_PATH
#define CH_VFX_PATH
// Paint laid along the way of a fist or foot (VfxTrail), for the paint and the fire shader.

float _PaintTurns; // 1 in a fight: paint that hangs on a point turns with the camera (EventPlayer sets it)

// The way the picture looks, without its roll. In the fight view these are the axes of the world.
void Picture(out float3 right, out float3 up, out float3 fore)
{
    fore = lerp(float3(0, 0, 1), -UNITY_MATRIX_V[2].xyz, _PaintTurns);
    right = normalize(cross(float3(0, 1, 0), fore));
    up = cross(fore, right);
}

// Paint deeper than the fighter would slide off them as they move away from the middle of the picture, and from a turned
// camera it would be seen from the side. Pinned paint faces the picture and hangs on the line of sight through its pin, so
// it meets the fighter at the same point from everywhere, and what is modelled behind them stays behind them.
void Hang(float3 pin, inout float3 w, inout float3 n)
{
    float3 right, up, fore, d = w - pin, sight = pin - _WorldSpaceCameraPos;
    Picture(right, up, fore);
    // from the side the two bodies reach deeper into the picture
    float deep = d.z * (d.z > 0 ? 1 + 0.6 * abs(fore.x) : 1);
    w = pin + right * d.x + up * d.y + sight * (deep / max(0.5, dot(sight, fore)));
    n = right * n.x + up * n.y + fore * n.z;
}

#ifdef _ALONG_PATH
#define PATH_POINTS 32
float4 _Path[PATH_POINTS]; // from the limb back, evenly spaced, world; w: the depth the limb was really at
float4 _PathHow;           // metres between them, breadth, facing, and how it stands: 0 across the way, 1 upright, 2 upright whichever way it turns, 3 flat on the floor

// The mesh lies along x, its head at 0 and the rest behind it (x < 0). Its depth stays the depth of the world, so what is
// modelled at the back is at the back wherever the way goes.
void Bend(inout float3 p, inout float3 n)
{
    float s = -p.x / _PathHow.x;
    float k = clamp(s, 0, PATH_POINTS - 1.001);
    int i = (int)k;
    float f = k - i;
    float3 a = _Path[i].xyz, b = _Path[i + 1].xyz, before = _Path[max(0, i - 1)].xyz, after = _Path[min(PATH_POINTS - 1, i + 2)].xyz;
    float3 back = lerp(b - before, after - a, f);
    back /= max(length(back), 1e-4);
    float3 fore = -back, deep = float3(0, 0, 1);
    // upright paint leans outwards, or a round trail would end in a straight upright edge where it turns
    float3 up = _PathHow.w > 0.5 ? float3(back.z * 0.45, 1, -back.x * 0.45) : float3(-fore.y, fore.x, 0) * _PathHow.z;
    if (_PathHow.w > 1.5)
    {
        float3 side = cross(float3(0, 1, 0), fore);
        side /= max(length(side), 1e-4);
        up = _PathHow.w > 2.5 ? side : cross(fore, side);
        deep = _PathHow.w > 2.5 ? float3(0, 0.15, 0) : side;
    }
    up /= max(length(up), 1e-4);
    float real = lerp(_Path[i].w, _Path[i + 1].w, f);
    float3 on = lerp(a, b, f);
    on.xy += (on.xy - _WorldSpaceCameraPos.xy) * (on.z - real) / max(0.5, real - _WorldSpaceCameraPos.z); // pushed back, yet seen at the same place
    p = on + back * (s - k) * _PathHow.x + (up * p.y + deep * p.z) * _PathHow.y;
    n = normalize(fore * n.x + up * n.y + deep * n.z);
}
#endif
#endif

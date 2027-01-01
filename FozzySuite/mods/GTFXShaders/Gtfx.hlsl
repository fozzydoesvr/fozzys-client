Texture2D _Src : register(t0); Texture2D _Eye : register(t1); Texture2D _Light : register(t2); Texture2D _Glow : register(t3);
Texture2D<float> _Depth : register(t4); Texture2DMS<float> _DepthMS : register(t5); Texture2D _Comp : register(t6); Texture2D _Air : register(t7); Texture2D _Lut : register(t8);
SamplerState sL : register(s0); SamplerState sP : register(s1);
cbuffer Way : register(b1) { float4 _Way; }
#define FAR 150.0
#define TIME _Time2.x
#define PI 3.14159265

struct V { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
V vert(uint id : SV_VertexID) { V o; float2 t = float2((id << 1) & 2, id & 2); o.pos = float4(t * 2 - 1, 0, 1); o.uv = float2(t.x, 1 - t.y); return o; }

float3 Ray(float2 uv) { float4 p = mul(_InvP, float4(uv.x * 2 - 1, 1 - uv.y * 2, 0.5, 1)); return p.xyz / -p.z; }
float EyeAt(float2 uv) { return _Eye.SampleLevel(sP, uv, 0).r; }
float3 At(float2 uv) { return Ray(uv) * EyeAt(uv); }
float3 World(float3 v) { return mul(_InvV, float4(v, 1)).xyz; }
float3 ToWorld(float3 d) { return mul((float3x3)_InvV, d); }
float3 ToView(float3 d) { return mul(d, (float3x3)_InvV); }
float3 Cam() { return float3(_InvV._m03, _InvV._m13, _InvV._m23); }
float2 Project(float3 v) { float4 c = mul(_P, float4(v, 1)); c.xy /= c.w; return float2(c.x * 0.5 + 0.5, 0.5 - c.y * 0.5); }
float Dither(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
float Lum(float3 c) { return dot(c, float3(0.2126, 0.7152, 0.0722)); }
float H1(float2 p) { float3 q = frac(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float2 H2(float2 p) { float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973)); q += dot(q, q.yzx + 33.33); return frac((q.xx + q.yz) * q.zy); }
float H3(float3 p) { p = frac(p * 0.1031); p += dot(p, p.zyx + 31.32); return frac((p.x + p.y) * p.z); }
float3 H33(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
float N2(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(H1(i), H1(i + float2(1, 0)), f.x), lerp(H1(i + float2(0, 1)), H1(i + 1), f.x), f.y); }
float N3(float3 p)
{
    float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    float4 a = float4(H3(i), H3(i + float3(1, 0, 0)), H3(i + float3(0, 1, 0)), H3(i + float3(1, 1, 0))), b = float4(H3(i + float3(0, 0, 1)), H3(i + float3(1, 0, 1)), H3(i + float3(0, 1, 1)), H3(i + 1));
    float4 c = lerp(a, b, f.z); float2 d = lerp(c.xz, c.yw, f.x); return lerp(d.x, d.y, f.y);
}
float3 Normal(float2 uv, float3 p)
{
    float2 e = _Half.zw; float3 r = At(uv + float2(e.x, 0)) - p, l = p - At(uv - float2(e.x, 0)), u = At(uv + float2(0, e.y)) - p, d = p - At(uv - float2(0, e.y));
    float3 x = abs(r.z) < abs(l.z) ? r : l, y = abs(u.z) < abs(d.z) ? u : d, n = normalize(cross(x, y) + 1e-9); return dot(n, p) > 0 ? -n : n;
}
float Linear(float raw, float2 uv) { float4 p = mul(_InvP, float4(uv.x * 2 - 1, 1 - uv.y * 2, raw, 1)); return raw <= 0.0000001 ? 1000.0 : min(1000.0, -p.z / p.w); }
float EyePS(V i) : SV_Target { return Linear(_Depth.Load(int3(i.uv * _Full.xy, 0)), i.uv); }
float EyeMSPS(V i) : SV_Target { return Linear(_DepthMS.Load(int2(i.uv * _Full.xy), 0), i.uv); }

// 1 day, 2 sunset, 3 night, 4 space, 5 storm. With no sky chosen the colors follow the time of day in the game.
float3 Sky(float3 d, bool detail)
{
    float up = saturate(d.y), s = saturate(dot(d, _Sun.xyz)); float3 c;
    if (fx_sky < 0.5) c = lerp(float3(0.60, 0.70, 0.80), float3(0.25, 0.45, 0.80), sqrt(up)) * lerp(0.05, 1, _Bolt.w);
    else if (fx_sky < 1.5) c = lerp(float3(0.62, 0.78, 0.92), float3(0.10, 0.28, 0.66), pow(up, 0.55));
    else if (fx_sky < 2.5) c = lerp(lerp(float3(1.0, 0.45, 0.16), float3(0.62, 0.22, 0.34), saturate(up * 3)), float3(0.09, 0.09, 0.27), saturate(up * 1.4)) + float3(0.7, 0.25, 0.04) * pow(s, 5) * 0.6;
    else if (fx_sky < 3.5) c = lerp(float3(0.035, 0.05, 0.10), float3(0.006, 0.010, 0.032), sqrt(up));
    else if (fx_sky < 4.5) { float n = N3(d * 2.6 + 4) * 0.6 + N3(d * 6) * 0.4; c = float3(0.004, 0.004, 0.012) + smoothstep(0.45, 0.9, n) * lerp(float3(0.22, 0.03, 0.30), float3(0.02, 0.16, 0.34), N3(d * 1.7 + 9)); }
    else c = lerp(float3(0.17, 0.19, 0.22), float3(0.05, 0.06, 0.08), sqrt(up));
    if (!detail) return c;
    bool dark = fx_sky > 2.5 && fx_sky < 4.5;
    if (dark)
    {
        float3 q = d * 90, id = floor(q); float3 r = H33(id); float star = smoothstep(0.10, 0.0, length(frac(q) - 0.25 - r * 0.5)) * step(0.90, H3(id + 7)); c += star * (0.5 + 0.5 * sin(TIME * (1 + r.x * 3) + r.y * 40)) * lerp(float3(0.7, 0.8, 1), float3(1, 0.85, 0.7), r.z);
        c += smoothstep(0.9988, 0.9992, s) * float3(0.85, 0.87, 0.95) * (0.75 + 0.25 * N3(d * 60)) + pow(s, 350) * 0.12;
    }
    else if (fx_sky < 4.5) c += (smoothstep(0.9990, 0.9995, s) * 5 + pow(s, 220) * 0.7) * float3(1, 0.86, 0.62);
    return c;
}
float3 SunColor() { return fx_sky > 4.5 ? float3(0.45, 0.5, 0.6) : fx_sky > 2.5 ? float3(0.35, 0.42, 0.6) : fx_sky > 1.5 ? float3(1, 0.52, 0.25) : float3(1, 0.88, 0.68) * lerp(0.2, 1, _Bolt.w); }
float Foliage(float3 c) { return saturate((c.g - max(c.r * 0.92, c.b * 1.05)) * 14 / (c.g + 0.05)); }

float4 LightPS(V i) : SV_Target
{
    float eye = EyeAt(i.uv); if (eye > FAR) return float4(0, 0, 0, 1);
    float3 p = Ray(i.uv) * eye, n = Normal(i.uv, p), look = normalize(p), nw = ToWorld(n), src = _Src.SampleLevel(sL, i.uv, 0).rgb; float noise = Dither(i.pos.xy), shade = 0; float3 bounce = 0;
    float reach = 0.6; float2 size = min(0.2, reach * abs(float2(_P[0][0], _P[1][1])) * 0.5 / eye); int rays = 6 + (int)fx_quality * 4;
    [loop] for (int k = 0; k < rays; k++)
    {
        float r = (k + noise) / rays, a = k * 2.399963 + noise * 6.2832, s, c; sincos(a, s, c); float2 uv = i.uv + float2(c, s) * size * sqrt(r + 0.02); float3 d = At(uv) - p; float q = dot(d, d), near = max(0, dot(d, n) - 0.015 - eye * 0.002) / (q + 0.02) * saturate(1 - q / (reach * reach));
        shade += near; if (fx_bounce > 0) bounce += _Src.SampleLevel(sL, uv, 0).rgb * near;
    }
    float far = saturate(eye / 60), ao = lerp(saturate(1 - shade / rays * 1.35 * fx_ao), 1, far); bounce *= fx_bounce * 1.6 / rays * (1 - far) * (0.25 + src);
    float3 sun = ToView(_Sun.xyz); float lit = 1, facing = dot(n, sun);
    if (fx_shadows > 0 && eye < 45 && facing > 0.05)
    {
        float stride = 0.045 + eye * 0.006; float3 q = p + n * (0.012 + eye * 0.003) + sun * stride * noise; int most = 7 + (int)fx_quality * 4;
        [loop] for (int k = 0; k < most; k++) { q += sun * stride; stride *= 1.22; float2 uv = Project(q); if (any(uv < 0) || any(uv > 1)) break; float gap = -q.z - EyeAt(uv); if (gap > 0.02 && gap < 0.4) { lit = 1 - 0.6 * saturate(fx_shadows) * (1 - k / (float)most) * saturate(facing * 4) * (1 - eye / 45); break; } }
    }
    float grey = 1 - saturate((max(src.r, max(src.g, src.b)) - min(src.r, min(src.g, src.b))) / (max(src.r, max(src.g, src.b)) + 0.02) * 4), flat = smoothstep(0.55, 0.92, nw.y), graze = pow(1 - saturate(dot(-look, n)), 3); float3 wp = World(p);
    float puddle = fx_wet > 0 ? smoothstep(0.42, 0.62, N2(wp.xz * 0.9)) : 0, shine = (fx_wet * flat * (0.25 + 0.75 * puddle) * _Time2.w * lerp(0.35, 1, graze) + fx_metal * grey * lerp(0.35, 0.95, graze)) * saturate(1.4 - eye / 45); float3 mirror = 0;
    if (shine > 0.02)
    {
        if (fx_rain > 0 && flat > 0.3) n = normalize(n + ToView(float3(N2(wp.xz * 22 + TIME * 5) - 0.5, 0, N2(wp.xz * 22 - TIME * 5 + 40) - 0.5)) * 0.10 * fx_rain * _Time2.w);
        float3 dir = reflect(look, n), q = p + n * (0.02 + eye * 0.004), last = q; float stride = 0.04 + eye * 0.03; q += dir * stride * noise * 0.8; bool hit = false; float2 uv = 0; int most = 14 + (int)fx_quality * 8;
        [loop] for (int k = 0; k < most; k++) { last = q; q += dir * stride; if (q.z > -0.05) break; uv = Project(q); if (any(uv < 0) || any(uv > 1)) break; float gap = -q.z - EyeAt(uv); if (gap > 0 && gap < stride * 1.6 + 0.15) { hit = true; break; } stride *= 1.2; }
        float3 sky = Sky(ToWorld(dir), false) * 0.45 * saturate(ToWorld(dir).y * 2) * _Time2.w; mirror = sky * shine;
        if (hit) { [unroll] for (int b = 0; b < 4; b++) { float3 mid = (last + q) * 0.5; uv = Project(mid); if (-mid.z > EyeAt(uv)) q = mid; else last = mid; } float2 edge = smoothstep(0, 0.12, uv) * smoothstep(0, 0.12, 1 - uv); mirror = lerp(mirror, _Src.SampleLevel(sL, uv, 0).rgb * shine, edge.x * edge.y); }
    }
    return float4(mirror + bounce, ao * lit);
}

float4 SoftenPS(V i) : SV_Target
{
    float eye = EyeAt(i.uv); float4 sum = 0; float all = 0;
    [unroll] for (int y = -1; y <= 2; y++) [unroll] for (int x = -1; x <= 2; x++) { float2 uv = i.uv + (float2(x, y) - 0.5) * _Half.zw; float w = 1.0 / (0.02 + abs(EyeAt(uv) - eye) / max(eye, 0.1)); sum += _Light.SampleLevel(sP, uv, 0) * w; all += w; }
    return sum / all;
}

float Cloud(float3 p) { float3 q = p * 0.0042 + float3(TIME * 0.012 * (0.3 + fx_wind), 0, TIME * 0.006); float n = N3(q) * 0.55 + N3(q * 2.3 + 3) * 0.28 + N3(q * 5.1) * 0.17; return saturate((n - (0.72 - 0.34 * fx_clouds)) * 5); }
// Fog, clouds and sun rays. rgb is light added on the way, a is what is still visible behind it.
float4 AirPS(V i) : SV_Target
{
    float eye = EyeAt(i.uv); float3 v = Ray(i.uv), dir = normalize(ToWorld(v)), cam = Cam(); float dist = eye * length(v), noise = Dither(i.pos.xy); bool sky = eye > FAR; float3 add = 0; float left = 1; float s = saturate(dot(dir, _Sun.xyz));
    if (fx_fog > 0)
    {
        int n = 8 + (int)fx_quality * 5; float far = min(dist, 80), was = 0; float3 fog = lerp(Sky(normalize(float3(dir.x, 0.05, dir.z)), false), 0.5 * SunColor(), pow(s, 8) * 0.6);
        [loop] for (int k = 0; k < n; k++) { float u = (k + noise) / n, at = far * u * u, len = max(0.001, at - was); was = at; float3 p = cam + dir * at; float d = fx_fog * 0.14 * exp(-max(0, p.y - _Sun.w) / max(0.3, fx_foglevel)) * (0.35 + 1.3 * N3(p * 0.28 + float3(TIME * 0.12 * (0.3 + fx_wind), TIME * 0.03, 0))), a = exp(-d * len); add += left * (1 - a) * fog; left *= a; }
    }
    if (sky && fx_clouds > 0 && dir.y > 0.03)
    {
        int n = 8 + (int)fx_quality * 5; float low = 220 / dir.y, high = 330 / dir.y, len = min((high - low) / n, 60), thick = 0; float3 base = lerp(Sky(float3(0, 0.2, 1), false), 1, fx_sky > 2.5 ? 0.05 : 0.45) * (fx_sky > 4.5 ? 0.5 : 1); float3 c = 0; float open = 1;
        [loop] for (int k = 0; k < n; k++) { float3 p = dir * (low + (k + noise) * len) + float3(cam.x, 0, cam.z); float d = Cloud(p); if (d > 0.01) { float shade = Cloud(p + _Sun.xyz * 45), a = exp(-d * len * 0.022); float3 lit = base * lerp(0.95, 0.42, shade) + SunColor() * (0.35 + 0.7 * pow(s, 10)) * (1 - shade) * 0.6 + _Time2.z * 0.8; c += open * (1 - a) * lit; open *= a; } if (open < 0.03) break; }
        float edge = smoothstep(0.03, 0.18, dir.y); add += left * c * edge; left *= lerp(1, open, edge);
    }
    if (fx_godrays > 0)
    {
        float3 sv = ToView(_Sun.xyz);
        if (sv.z < -0.05) { float2 to = Project(sv * 100); int n = 16 + (int)fx_quality * 10; float beam = 0; [loop] for (int k = 0; k < n; k++) { float2 uv = lerp(i.uv, to, (k + noise) / n * 0.92); if (any(uv < 0) || any(uv > 1)) continue; beam += (EyeAt(uv) > FAR ? 1 : 0) * (1 - k / (float)n * 0.6); } add += beam / n * SunColor() * fx_godrays * (0.05 + 0.75 * pow(s, 5)) * (sky ? 0.25 : saturate(dist / 6)); }
    }
    return float4(add, left);
}

float4 BrightPS(V i) : SV_Target
{
    float3 c = 0; float2 e = _Full.zw * 2; [unroll] for (int k = 0; k < 4; k++) c += _Src.SampleLevel(sL, i.uv + e * float2(k & 1 ? 1 : -1, k & 2 ? 1 : -1), 0).rgb; c *= 0.25;
    float top = max(c.r, max(c.g, c.b)), low = min(c.r, min(c.g, c.b)), sat = (top - low) / (top + 0.02), t = fx_glowstart; float3 g = c * smoothstep(t, t + 0.4, top); g += c * smoothstep(0.35, 0.75, top) * smoothstep(0.5, 0.85, sat) * fx_emissive * 2; return float4(g, 1);
}
float4 SpreadPS(V i) : SV_Target { float4 c = _Glow.SampleLevel(sL, i.uv, 0) * 0.227; c += (_Glow.SampleLevel(sL, i.uv + _Way.xy * 1.385, 0) + _Glow.SampleLevel(sL, i.uv - _Way.xy * 1.385, 0)) * 0.316; c += (_Glow.SampleLevel(sL, i.uv + _Way.xy * 3.231, 0) + _Glow.SampleLevel(sL, i.uv - _Way.xy * 3.231, 0)) * 0.0703; return c; }

float4 Fine(Texture2D t, float2 at, float eye)
{
    float2 cell = at * _Half.xy - 0.5, f = frac(cell), b = (floor(cell) + 0.5) * _Half.zw; float4 sum = 0; float all = 0;
    [unroll] for (int k = 0; k < 4; k++) { float2 o = float2(k & 1, k >> 1), uv = b + o * _Half.zw, m = lerp(1 - f, f, o); float w = (m.x * m.y + 0.01) / (0.01 + abs(EyeAt(uv) - eye) / max(eye, 0.1)); sum += t.SampleLevel(sP, uv, 0) * w; all += w; } return sum / all;
}
float Ripple(float2 p, out float2 push)
{
    push = 0; float sum = 0; [unroll] for (int k = 0; k < 2; k++) { float2 q = p * (3.2 + k * 1.7) + k * 17.3, id = floor(q), r = H2(id); float age = frac(TIME * (0.9 + r.x * 0.5) + r.y); float2 d = frac(q) - 0.3 - H2(id + floor(TIME * (0.9 + r.x * 0.5) + r.y)) * 0.4; float l = length(d), ring = smoothstep(0.05, 0.0, abs(l - age * 0.38)) * (1 - age); sum += ring; push += d / (l + 0.01) * ring; } return sum;
}
float3 Waves(float2 p, float h) { float2 e = float2(0.08, 0); float t = TIME * 0.7;
#define WAVE(q) (N2((q) * 1.3 + t) * 0.6 + N2((q) * 3.1 - t * 1.4) * 0.3 + N2((q) * 7.0 + t * 2.0) * 0.1)
    float a = WAVE(p), b = WAVE(p + e.xy), c = WAVE(p + e.yx); return normalize(float3((a - b) * h * 3, 1, (a - c) * h * 3)); }
float Caustic(float2 p) { float a = N2(p * 2.2 + TIME * 0.5), b = N2(p * 2.6 - TIME * 0.45 + 20); return pow(1 - abs(a - b), 9); }

float4 FinalPS(V i) : SV_Target
{
    float2 uv = i.uv; bool under = _Count.w > 0.5 && fx_underwater > 0; if (under) uv = saturate(uv + float2(sin(uv.y * 22 + TIME * 1.7), cos(uv.x * 19 + TIME * 1.4)) * 0.0022 * fx_underwater * _Time2.y);
    float eye = EyeAt(uv); float3 v = Ray(uv), dir = normalize(ToWorld(v)), cam = Cam(); float dist = eye * length(v); bool sky = eye > FAR; float3 p = v * eye, wp = cam + dir * dist;

    // Glass: every box the game calls glass bends and mirrors what is behind it.
    float pane = 0; float3 paneN = 0; if (fx_glass > 0) [loop] for (int g = 0; g < (int)_Count.x; g++)
    {
        float3 o = mul(_Glass[g], float4(cam, 1)).xyz, d = mul((float3x3)_Glass[g], dir), inv = 1 / (abs(d) < 1e-5 ? 1e-5 : d), a = (-0.5 - o) * inv, b = (0.5 - o) * inv, lo = min(a, b), hi = max(a, b); float t0 = max(lo.x, max(lo.y, lo.z)), t1 = min(hi.x, min(hi.y, hi.z));
        if (t1 > max(t0, 0) && t0 > 0 && t0 < dist) { float3 face = lo.x > lo.y && lo.x > lo.z ? float3(1, 0, 0) : lo.y > lo.z ? float3(0, 1, 0) : float3(0, 0, 1); paneN = normalize(mul(face, (float3x3)_Glass[g])); if (dot(paneN, dir) > 0) paneN = -paneN; pane = 1; float3 at = cam + dir * t0; uv = saturate(uv + (float2(N3(at * 9), N3(at * 9 + 40)) - 0.5) * 0.02 * fx_glass / (1 + t0)); }
    }
    float3 src = _Src.SampleLevel(sL, uv, 0).rgb, c = src, n = float3(0, 0, 1), nw = float3(0, 1, 0); if (!sky) { n = Normal(uv, p); nw = ToWorld(n); } float green = Foliage(src);

    if (!sky)
    {
        if (fx_grass > 0 && eye < 22 && nw.y > 0.72 && dir.y < -0.05 && max(green, fx_grassany) > 0.15)
        {
            float tall = fx_grassheight, fade = saturate((22 - eye) / 8) * saturate(max(green, fx_grassany) * 3); int n2 = 8 + (int)fx_quality * 5; float dense = 16;
            [loop] for (int k = 0; k < n2; k++)
            {
                float h = 1 - k / (float)n2; float2 q = wp.xz + dir.xz / dir.y * h * tall; float sway = (N2(q * 0.7 + TIME * (0.5 + fx_wind)) - 0.5) * h * h * 0.12 * (0.4 + fx_wind); q = (q + sway) * dense; float2 id = floor(q), r = H2(id); if (H1(id + 3) > fx_grass) continue;
                float high = 0.45 + 0.55 * r.x; if (h > high) continue; float2 off = frac(q) - 0.28 - r * 0.44; if (length(off) < 0.24 * (1 - h / high) + 0.05) { float3 blade = lerp(float3(0.03, 0.09, 0.015), float3(0.24, 0.42, 0.08), h) * (0.75 + 0.5 * r.y) * (0.4 + 3.2 * min(Lum(src), 0.3)); c = lerp(c, blade, fade); break; }
            }
        }
        if (_On.x > 0.5)
        {
            float4 l = Fine(_Light, uv, eye); c *= lerp(float3(0.06, 0.07, 0.13), 1, l.a); float wet = fx_wet * smoothstep(0.4, 0.9, nw.y) * _Time2.w; c *= 1 - wet * 0.38; c = c * (1 - saturate(Lum(l.rgb)) * 0.35) + l.rgb;
        }
        float3 h = normalize(_Sun.xyz - dir); float spec = pow(saturate(dot(nw, h)), 38) * saturate(dot(nw, _Sun.xyz) * 3); c += spec * fx_specular * SunColor() * (0.15 + Lum(src));
        if (fx_leaves > 0) c += src * green * SunColor() * fx_leaves * (pow(saturate(dot(dir, _Sun.xyz)), 4) * 2.5 + 0.25 * saturate(-dot(nw, _Sun.xyz))) * (nw.y > 0.8 ? 0.2 : 1);
        if (fx_splashes > 0 && nw.y > 0.6 && eye < 14) { float2 push; float ring = Ripple(wp.xz, push) * saturate((14 - eye) / 5) * fx_splashes * _Time2.w; c += ring * (Sky(float3(0, 1, 0), false) * 0.4 + 0.05); }
        c += src * _Time2.z * 1.3 * _Time2.w * saturate(nw.y * 0.5 + 0.5);
    }
    else
    {
        if (fx_sky > 0.5) c = Sky(dir, true);
        if (_Time2.z > 0.01) { c += _Time2.z * float3(0.25, 0.28, 0.4); float a = atan2(dir.x, dir.z) - _Bolt.x; a = abs(a) > PI ? a - sign(a) * 2 * PI : a; float y = saturate(dir.y / 0.7), way = (N2(float2(y * 9, _Bolt.y)) - 0.5) * 0.22 + (N2(float2(y * 34, _Bolt.y + 5)) - 0.5) * 0.05, w = abs(a - way); c += (smoothstep(0.006, 0.001, w) * 6 + 0.012 / (w + 0.02)) * step(dir.y, 0.7) * step(0, dir.y) * _Time2.z * float3(0.75, 0.8, 1); }
    }

    if (fx_water > 0) [loop] for (int w = 0; w < (int)_Count.y; w++)
    {
        float4 a = _Water[w * 2], b = _Water[w * 2 + 1]; float gap = a.y - cam.y, t = gap / (abs(dir.y) < 1e-4 ? 1e-4 : dir.y); if (gap > 0 || t <= 0 || t > dist) continue; float3 at = cam + dir * t; if (any(abs(at.xz - a.xz) > b.xz)) continue;
        float3 wave = Waves(at.xz, fx_waves); float deep = min(dist - t, 30); float2 bent = uv + ToView(wave - float3(0, 1, 0)).xy * float2(1, -1) * 0.07 * saturate(deep); float3 bed = EyeAt(bent) * length(Ray(bent)) > t ? _Src.SampleLevel(sL, bent, 0).rgb : c;
        bed = lerp(bed, bed * (0.8 + Caustic(wp.xz) * 1.6), saturate(1 - deep / 6)); float3 body = lerp(bed * exp(-deep * float3(0.38, 0.13, 0.09)), float3(0.012, 0.10, 0.13) * lerp(0.25, 1.2, _Bolt.w), 1 - exp(-deep * 0.16)); float3 r = reflect(dir, wave); r.y = abs(r.y); float fres = 0.03 + 0.97 * pow(1 - saturate(dot(-dir, wave)), 5);
        body = lerp(body, Sky(r, false), fres) + pow(saturate(dot(r, _Sun.xyz)), 180) * SunColor() * 2; float foam = smoothstep(0.35, 0.0, deep) * N2(at.xz * 9 + TIME * 0.6); c = lerp(c, body + foam * 0.25, saturate(fx_water)); dist = t; eye = t / length(v); sky = false; break;
    }
    if (pane > 0) { float3 r = reflect(dir, paneN); float f = 0.05 + 0.95 * pow(1 - saturate(dot(-dir, paneN)), 5); c = lerp(c * lerp(1, float3(0.88, 0.97, 0.95), fx_glass), Sky(r, false) * 0.7, saturate(f * fx_glass)); }

    if (fx_haze > 0 && !sky) c = lerp(c, Sky(normalize(float3(dir.x, 0.06, dir.z)), false), (1 - exp(-max(0, dist - 3) * 0.022 * fx_haze)));
    if (_On.y > 0.5) { float4 a = Fine(_Air, uv, EyeAt(uv)); c = c * a.a + a.rgb; }

    if (fx_rain > 0 && _Time2.w > 0.01)
    {
        float flat = max(1e-3, length(dir.xz)); float2 d = dir.xz / flat; float drops = 0; int n3 = 8 + (int)fx_quality * 4;
        [loop] for (int k = 0; k < n3; k++) { float2 id = floor((cam.xz + d * (0.5 + k * 0.62)) / 0.62), r = H2(id); if (H1(id + 9) > fx_rain) continue; float2 o = (id + 0.12 + r * 0.76) * 0.62 - cam.xz; float t = dot(o, d); if (t < 0.35 || t / flat > dist) continue; float off = abs(o.x * d.y - o.y * d.x), y = cam.y + dir.y * t / flat, fall = frac(y * 0.45 + TIME * (3.2 + r.x) + r.y); drops += smoothstep(0.0035 + t * 0.0011, 0, off) * smoothstep(0.16, 0.0, fall) * saturate(1.3 - t / 9); }
        c += drops * (Sky(float3(0, 0.4, 1), false) * 0.55 + 0.05) * _Time2.w;
    }
    if (fx_dust > 0)
    {
        float specks = 0; [loop] for (int k = 0; k < 9; k++) { float3 at = cam + dir * (0.4 + k * 0.5) - float3(TIME * 0.05, sin(TIME * 0.2) * 0.1, TIME * 0.03), id = floor(at / 0.5), r = H33(id); if (r.x > fx_dust) continue; float3 o = (id + 0.2 + H33(id + 5) * 0.6) * 0.5 + float3(TIME * 0.05, sin(TIME * 0.2) * 0.1, TIME * 0.03) - cam; float t = dot(o, dir); if (t < 0.25 || t > dist) continue; specks += smoothstep(0.0035 + t * 0.0009, 0, length(o - dir * t)) * (0.5 + 0.5 * sin(TIME * (0.6 + r.y) + r.z * 40)); }
        c += specks * SunColor() * 0.55;
    }
    if (under) { float3 tint = float3(0.03, 0.22, 0.28) * lerp(0.4, 1.1, _Bolt.w); if (!sky) c *= 1 + Caustic(wp.xz * 0.9 + wp.y * 0.3) * 0.9 * saturate(nw.y + 0.3) * fx_underwater; c = lerp(c, c * exp(-dist * float3(0.22, 0.05, 0.035)), fx_underwater); c = lerp(c, tint, (1 - exp(-dist * 0.075)) * fx_underwater); }

    if (_On.z > 0.5) c += _Glow.SampleLevel(sL, i.uv, 0).rgb * (fx_bloom + fx_emissive * 0.6);
    if (fx_flare > 0 && _On.z > 0.5) { float2 m = 0.5 - i.uv; float3 f = 0; [unroll] for (int k = 1; k <= 4; k++) { float2 q = i.uv + m * k * 0.55; f += _Glow.SampleLevel(sL, q, 0).rgb * float3(1, 0.6 + 0.1 * k, 1.2 - 0.2 * k) * saturate(1 - length(q - 0.5) * 1.6); } c += f * fx_flare * 0.35; }

    c = max(0, c) * exp2(fx_exposure); c *= float3(1 + fx_warmth * 0.28 + fx_tint * 0.08, 1 - fx_tint * 0.14, 1 - fx_warmth * 0.32 + fx_tint * 0.08); c = pow(c / 0.18 + 1e-6, fx_contrast) * 0.18;
    float grey = Lum(c), top = max(c.r, max(c.g, c.b)), sat = (top - min(c.r, min(c.g, c.b))) / (top + 1e-4); c = max(0, lerp(grey.xxx, c, fx_saturation + fx_vibrance * (1 - sat)));
    if (fx_hue != 0) { float s, k; sincos(fx_hue * PI / 180, s, k); float3 a = 0.57735; c = max(0, c * k + cross(a, c) * s + a * dot(a, c) * (1 - k)); }
    if (fx_filmic > 0) { float3 f = (c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14); c = lerp(c, f, fx_filmic); }
    c = pow(max(0, c), 1 / max(0.2, fx_gamma)); c = lerp(c, c + fx_shadowlift * 0.12 * (1 - saturate(c * 3)), 1); c = saturate(c * (1 + fx_highlights * smoothstep(0.4, 1, Lum(c)) * 0.6));
    if (fx_toon > 0) { float l = Lum(pow(c, 0.4545)), steps = 7, q = (floor(l * steps) + 0.35 + smoothstep(0.3, 0.7, frac(l * steps)) * 0.75) / steps; c = lerp(c, saturate(c * pow(max(0.02, q) / max(0.02, l), 2.2)), fx_toon); }
    if (fx_lut > 0 && _Count.z > 1) { float s = _Count.z; float3 g = pow(saturate(c), 0.4545) * (s - 1); float b = floor(g.b), nb = min(b + 1, s - 1); float2 a = (g.rg + 0.5) / float2(s * s, s); float3 r = lerp(_Lut.SampleLevel(sL, float2(a.x + b / s, a.y), 0).rgb, _Lut.SampleLevel(sL, float2(a.x + nb / s, a.y), 0).rgb, g.b - b); c = lerp(c, pow(r, 2.2), fx_lut); }
    return float4(c, 1);
}

float3 Take(float2 uv) { return _Comp.SampleLevel(sL, uv, 0).rgb; }
// Everything that works on the finished picture.
float4 LensPS(V i) : SV_Target
{
    float2 uv = i.uv, px = _Full.zw; if (fx_pixels > 0) { float rows = lerp(480, 110, saturate(fx_pixels)); float2 q = float2(rows * _Full.x * px.y, rows); uv = (floor(uv * q) + 0.5) / q; }
    float3 c = Take(uv); float eye = EyeAt(uv);
    if (fx_aa > 0 && fx_pixels <= 0)
    {
        float m = Lum(c), a = Lum(Take(uv + px * float2(-0.5, -0.5))), b = Lum(Take(uv + px * float2(0.5, -0.5))), d = Lum(Take(uv + px * float2(-0.5, 0.5))), e = Lum(Take(uv + px * 0.5)), lo = min(m, min(min(a, b), min(d, e))), hi = max(m, max(max(a, b), max(d, e)));
        if (hi - lo > max(0.012, hi * 0.10)) { float2 g = float2(-((a + b) - (d + e)), (a + d) - (b + e)); float k = 1 / (min(abs(g.x), abs(g.y)) + max((a + b + d + e) * 0.03, 0.004)); g = clamp(g * k, -8, 8) * px; float3 r1 = 0.5 * (Take(uv - g / 6) + Take(uv + g / 6)), r2 = r1 * 0.5 + 0.25 * (Take(uv - g * 0.5) + Take(uv + g * 0.5)); float l = Lum(r2); c = lerp(c, l < lo || l > hi ? r1 : r2, saturate(fx_aa)); }
    }
    if (fx_motionblur > 0 && _Time2.y > 0.5 && eye > 0.6) { float3 wp = World(Ray(uv) * min(eye, 300)); float4 q = mul(_PrevVP, float4(wp, 1)); if (q.w > 0.01) { float2 was = float2(q.x / q.w * 0.5 + 0.5, 0.5 - q.y / q.w * 0.5), go = (uv - was) * fx_motionblur * 0.7; float l = length(go); go *= min(1, 0.05 / max(l, 1e-5)); if (l > 0.0006) { float3 sum = c; float d = Dither(i.pos.xy) - 0.5; [unroll] for (int k = 1; k < 9; k++) sum += Take(uv + go * ((k + d) / 8 - 0.5)); c = sum / 9; } } }
    if (fx_dof > 0) { float focus = max(0.3, _Bolt.z), coc = saturate(abs(eye - focus) / max(eye, 0.1) * 1.3 - 0.12) * fx_dof; if (eye > FAR) coc = fx_dof * saturate(1 - focus / 60); float r = coc * 0.012; if (r > 0.0006) { float3 sum = c; float all = 1; int n = 12 + (int)fx_quality * 8; float turn = Dither(i.pos.xy) * 6.28; [loop] for (int k = 0; k < n; k++) { float a = k * 2.399963 + turn, s, o; sincos(a, s, o); float2 q = uv + float2(o * _Full.y * px.x, s) * r * sqrt((k + 0.5) / n); float e = EyeAt(q), w = e < focus * 0.85 || e > eye * 0.8 ? 1 : 0.08; float3 t = Take(q); w *= 1 + Lum(t) * 2; sum += t * w; all += w; } c = sum / all; } }
    if (fx_chroma > 0) { float2 d = (uv - 0.5) * dot(uv - 0.5, uv - 0.5) * 0.035 * fx_chroma; c.r = Take(uv + d).r; c.b = Take(uv - d).b; }
    if (fx_sharpen > 0 && fx_pixels <= 0) { float3 s = Take(uv + float2(px.x, 0)) + Take(uv - float2(px.x, 0)) + Take(uv + float2(0, px.y)) + Take(uv - float2(0, px.y)); float3 k = c + (c * 4 - s) * fx_sharpen * 0.22; c = clamp(k, 0, max(c * 1.6, 0.02)); }
    if (fx_outline > 0 && eye < 90) { float2 o = px * 1.4; float a = EyeAt(uv + float2(o.x, 0)), b = EyeAt(uv - float2(o.x, 0)), d = EyeAt(uv + float2(0, o.y)), e = EyeAt(uv - float2(0, o.y)), edge = max(abs(a + b - 2 * eye), abs(d + e - 2 * eye)) / eye; c *= 1 - saturate((edge - 0.035) * 14) * fx_outline; }
    if (fx_retro > 0) { float3 g = pow(saturate(c), 0.4545); float steps = lerp(32, 5, saturate(fx_retro)); float2 cell = fx_pixels > 0 ? floor(uv * _Full.xy * 0.25) : i.pos.xy; static const float bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }; int2 b = int2(cell) & 3; g = floor(g * steps + (bayer[b.y * 4 + b.x] + 0.5) / 16) / steps; c = pow(g, 2.2); }
    float2 v = uv - 0.5; c *= 1 - saturate(dot(v, v) * 1.9 * fx_vignette); if (fx_grain > 0) c = max(0, c + (H1(i.pos.xy + frac(TIME * 7.13) * 911) - 0.5) * fx_grain * 0.16 * (0.15 + sqrt(saturate(Lum(c)))) );
    c += (Dither(i.pos.xy) - 0.5) / 255.0; return float4(max(0, c), 1);
}

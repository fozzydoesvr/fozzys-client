Texture2D _Src : register(t0); Texture2D _Eye : register(t1); Texture2D _Light : register(t2); Texture2D _Glow : register(t3);
Texture2D<float> _Depth : register(t4);
Texture2DMS<float> _DepthMS : register(t5);
SamplerState sampler_LinearClamp : register(s0); SamplerState sampler_PointClamp : register(s1);
cbuffer Frame : register(b0) { float4x4 _P, _InvP, _InvV; float4 _Full, _Half, _Quarter, _Tune, _Time2; }
cbuffer Way : register(b1) { float4 _Way; }
#define FAR 150.0

struct V { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
V vert(uint id : SV_VertexID)
{
V o; float2 t = float2((id << 1) & 2, id & 2);
o.pos = float4(t * 2 - 1, 0, 1); o.uv = float2(t.x, 1 - t.y); return o;
}
float3 Ray(float2 uv)
{
float4 p = mul(_InvP, float4(uv.x * 2 - 1, 1 - uv.y * 2, 0.5, 1));
return p.xyz / -p.z;
}
float EyeAt(float2 uv) { return _Eye.SampleLevel(sampler_PointClamp, uv, 0).r; }
float3 At(float2 uv) { return Ray(uv) * EyeAt(uv); }
float Noise(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
float2 Project(float3 v) { float4 c = mul(_P, float4(v, 1)); c.xy /= c.w; return float2(c.x * 0.5 + 0.5, 0.5 - c.y * 0.5); }
float3 Normal(float2 uv, float3 p)
{
float2 e = _Half.zw;
float3 r = At(uv + float2(e.x, 0)) - p, l = p - At(uv - float2(e.x, 0));
float3 u = At(uv + float2(0, e.y)) - p, d = p - At(uv - float2(0, e.y));
float3 x = abs(r.z) < abs(l.z) ? r : l, y = abs(u.z) < abs(d.z) ? u : d;
float3 n = normalize(cross(x, y) + 1e-9);
return dot(n, p) > 0 ? -n : n;
}
float Linear(float raw, float2 uv)
{
float4 p = mul(_InvP, float4(uv.x * 2 - 1, 1 - uv.y * 2, raw, 1));
return raw <= 0.0000001 ? 1000.0 : min(1000.0, -p.z / p.w);
}

float EyePS(V i) : SV_Target { return Linear(_Depth.Load(int3(i.uv * _Full.xy, 0)), i.uv); }

float EyeMSPS(V i) : SV_Target { return Linear(_DepthMS.Load(int2(i.uv * _Full.xy), 0), i.uv); }

float4 LightPS(V i) : SV_Target
{
    float eye = EyeAt(i.uv);
    if (eye > FAR) return float4(0, 0, 0, 1);
    float3 p = Ray(i.uv) * eye, n = Normal(i.uv, p), look = normalize(p);
    float noise = Noise(i.pos.xy);
    float3 nw = mul((float3x3)_InvV, n);

    float reach = 0.55, shade = 0;
    float2 size = min(0.18, reach * abs(float2(_P[0][0], _P[1][1])) * 0.5 / eye);
    [unroll] for (int k = 0; k < 8; k++)
    {
        float r = (k + noise) / 8.0, a = k * 2.399963 + noise * 6.2832, s, c;
        sincos(a, s, c);
        float3 d = At(i.uv + float2(c, s) * size * sqrt(r + 0.02)) - p;
        float q = dot(d, d);
        shade += max(0, dot(d, n) - 0.015 - eye * 0.002) / (q + 0.02) * saturate(1 - q / (reach * reach));
    }
    float ao = saturate(1 - shade * 0.16 * _Tune.x);
    ao = lerp(ao, 1, saturate(eye / 60.0));

    float3 sun = normalize(mul(float3(0.45, 0.8, 0.35), (float3x3)_InvV));
    float lit = 1, facing = dot(n, sun);
    if (eye < 40 && facing > 0.05)
    {
        float stride = 0.05 + eye * 0.006;
        float3 q = p + n * (0.012 + eye * 0.003) + sun * stride * noise;
        [loop] for (int k = 0; k < 7; k++)
        {
            q += sun * stride; stride *= 1.25;
            float2 uv = Project(q);
            if (any(uv < 0) || any(uv > 1)) break;
            float gap = -q.z - EyeAt(uv);
            if (gap > 0.02 && gap < 0.35) { lit = 1 - 0.45 * _Tune.x * (1 - k / 7.0) * saturate(facing * 4) * (1 - eye / 40.0); break; }
        }
    }

    float3 mirror = 0;
    float grazing = pow(1 - saturate(dot(-look, n)), 3);
    float shine = (smoothstep(0.55, 0.92, nw.y) + 0.12) * lerp(0.26, 0.9, grazing) * _Tune.y * saturate(1.4 - eye / 45.0);
    if (shine > 0.02)
    {
        float3 dir = reflect(look, n), q = p + n * (0.02 + eye * 0.004);
        float stride = 0.04 + eye * 0.03;
        q += dir * stride * noise * 0.8;
        float3 last = q; bool hit = false; float2 uv = 0;
        [loop] for (int k = 0; k < 22; k++)
        {
            last = q; q += dir * stride;
            if (q.z > -0.05) break;
            uv = Project(q);
            if (any(uv < 0) || any(uv > 1)) break;
            float gap = -q.z - EyeAt(uv);
            if (gap > 0 && gap < stride * 1.6 + 0.15) { hit = true; break; }
            stride *= 1.2;
        }
        if (hit)
        {
            [unroll] for (int b = 0; b < 4; b++)
            {
                float3 mid = (last + q) * 0.5; uv = Project(mid);
                if (-mid.z > EyeAt(uv)) q = mid; else last = mid;
            }
            float2 edge = smoothstep(0, 0.12, uv) * smoothstep(0, 0.12, 1 - uv);
            mirror = _Src.SampleLevel(sampler_LinearClamp, uv, 0).rgb * shine * edge.x * edge.y;
        }
    }
    return float4(mirror, ao * lit);
}

float4 SoftenPS(V i) : SV_Target
{
    float eye = EyeAt(i.uv); float4 sum = 0; float all = 0;
    [unroll] for (int y = -1; y <= 2; y++)
        [unroll] for (int x = -1; x <= 2; x++)
        {
            float2 uv = i.uv + (float2(x, y) - 0.5) * _Half.zw;
            float w = 1.0 / (0.02 + abs(EyeAt(uv) - eye) / max(eye, 0.1));
            sum += _Light.SampleLevel(sampler_PointClamp, uv, 0) * w; all += w;
        }
    return sum / all;
}

float4 BrightPS(V i) : SV_Target
{
    float3 c = 0; float2 e = _Full.zw * 2;
    c += _Src.SampleLevel(sampler_LinearClamp, i.uv + e * float2(-1, -1), 0).rgb;
    c += _Src.SampleLevel(sampler_LinearClamp, i.uv + e * float2(1, -1), 0).rgb;
    c += _Src.SampleLevel(sampler_LinearClamp, i.uv + e * float2(-1, 1), 0).rgb;
    c += _Src.SampleLevel(sampler_LinearClamp, i.uv + e * float2(1, 1), 0).rgb;
    c *= 0.25; float top = max(c.r, max(c.g, c.b));
    return float4(c * smoothstep(_Tune.w, _Tune.w + 0.45, top), 1);
}

            float4 SpreadPS(V i) : SV_Target
{
    float4 c = _Glow.SampleLevel(sampler_LinearClamp, i.uv, 0) * 0.227;
    c += (_Glow.SampleLevel(sampler_LinearClamp, i.uv + _Way.xy * 1.385, 0) + _Glow.SampleLevel(sampler_LinearClamp, i.uv - _Way.xy * 1.385, 0)) * 0.316;
    c += (_Glow.SampleLevel(sampler_LinearClamp, i.uv + _Way.xy * 3.231, 0) + _Glow.SampleLevel(sampler_LinearClamp, i.uv - _Way.xy * 3.231, 0)) * 0.0703;
    return c;
}

float4 FinalPS(V i) : SV_Target
{
    float3 c = _Src.SampleLevel(sampler_LinearClamp, i.uv, 0).rgb;
    float2 cell = i.uv * _Half.xy - 0.5, f = frac(cell), base = (floor(cell) + 0.5) * _Half.zw;
    float eye = EyeAt(i.uv); float4 light = 0; float all = 0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float2 o = float2(k & 1, k >> 1), uv = base + o * _Half.zw, m = lerp(1 - f, f, o);
        float w = (m.x * m.y + 0.01) / (0.01 + abs(EyeAt(uv) - eye) / max(eye, 0.1));
        light += _Light.SampleLevel(sampler_PointClamp, uv, 0) * w; all += w;
    }
    light /= all;
    float3 glow = _Glow.SampleLevel(sampler_LinearClamp, i.uv, 0).rgb;
    bool sky = eye > FAR;
glow *= (1 - 0.8 * saturate(max(c.r, max(c.g, c.b)))) * (sky ? 0.35 : 1);
    float3 shadow = lerp(_Tune.y > 1.2 ? float3(0.02, 0.01, 0.015) : float3(0.06, 0.07, 0.13), 1, light.a);
    c *= shadow;
    float wet = dot(light.rgb, 0.333);
    c = c * (1 - saturate(wet) * 0.35) + light.rgb;

    if (_Time2.y > 0.5)
    {
        float grey = dot(c, float3(0.3, 0.59, 0.11));
        c = lerp(grey.xxx, c, 0.45) * float3(0.42, 0.34, 0.36);
        float beam = saturate(1.15 - length((i.uv - 0.5) * float2(_Full.x * _Full.w, 1)) * 1.7);
        c *= 0.36 + 1.5 * beam * beam * saturate(1.2 - eye / 26.0);
        float mist = 1 - exp(-max(0, eye - 2.0) * 0.055);
        c = lerp(c, float3(0.012, 0.004, 0.005), sky ? 0.93 : mist);
        c += glow * float3(0.5, 0.1, 0.08);
        c *= 0.93 + 0.07 * sin(_Time2.x * 11.0) * sin(_Time2.x * 3.7);
    }
    else
    {
        float grey = dot(c, float3(0.3, 0.59, 0.11));
        c = max(0, lerp(grey.xxx, c, 1.05));
        c = c * 1.08 + glow * float3(0.6, 0.56, 0.52);
        c = lerp(c, c * c * (3 - 2 * saturate(c)), 0.35);
        if (!sky) c += float3(0.045, 0.06, 0.09) * saturate((eye - 12) / 90.0);
        c = c / (1 + max(0, c - 0.75) * 0.55);
    }
    float2 v = i.uv - 0.5;
    if (_Time2.z > 0.5) c *= 1 - dot(v, v) * 0.35;
    c += (Noise(i.pos.xy) - 0.5) / 255.0;
    return float4(max(0, c), 1);
}

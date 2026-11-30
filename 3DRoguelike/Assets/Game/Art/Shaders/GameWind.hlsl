// 공용 바람(정점 이동). 모든 바람 셰이더(Game/Wind Lit, 고라니 털)가 이 파일 하나를 쓴다 — Shader Graph의 서브그래프 자리.
// 전역 값은 GameWind.cs(Data/Wind.asset)가 Shader.SetGlobalVector로 넣는다. 시간은 _Time(게임 시간) — 고속화(timeScale)를 따라 느려진다.
// 정점은 화면에서만 움직인다(충돌 · NavMesh는 그대로).
#ifndef GAME_WIND_INCLUDED
#define GAME_WIND_INCLUDED

// 머티리얼 속성이 아닌 전역 값(SRP Batcher · GPU Instancing과 상관없음)
float4 _GameWindDirection; // xz = 바람이 부는 쪽(정규화), y = 0, w = 세기(배율)
float4 _GameWindGust;      // x = 돌풍 세기, y = 돌풍 주기(초), z = 물결 길이(m), w = 흔들림 빠르기(Hz)
float4 _GameWindFlutter;   // x = 잎 떨림 빠르기(Hz)
float4 _GameWindPusher;    // xyz = 고라니 발 위치, w = 눕히는 반경(m, 0 = 없음)

#define GAME_WIND_TAU 6.2831853

// 부드러운 -1..1 물결(사인 셋을 겹쳐 되풀이가 덜 보이게)
float GameWindNoise(float x)
{
    return sin(x) * 0.55 + sin(x * 2.31 + 1.7) * 0.3 + sin(x * 4.87 + 0.4) * 0.15;
}

// 돌풍 0..x: 바람 방향으로 흘러가는 넓은 띠(물결 길이의 4배)
float GameWindGustAt(float2 p)
{
    float period = max(_GameWindGust.y, 0.1);
    float along = dot(p, _GameWindDirection.xz) / max(_GameWindGust.z * 4.0, 1.0);
    float g = saturate(GameWindNoise((along - _Time.y / period) * GAME_WIND_TAU) * 0.5 + 0.5);
    return g * g * _GameWindGust.x;
}

// 월드 공간 정점 이동.
// originWS: 오브젝트 원점(바닥). scaleY: 오브젝트 키 배율. 세기 마스크 = (높이 / heightRef)², 바닥은 고정.
// sway: heightRef 높이에서 휘는 거리(m) · flutter: 정점마다 떨림(m) · speed: 흔들림 빠르기 배율 · wiggle: 꿈틀(m) · push: 고라니 둘레에서 눕는 거리(m)
void GameWindDisplace(inout float3 positionWS, inout float3 normalWS, float3 originWS, float scaleY,
    float sway, float flutter, float heightRef, float speed, float wiggle, float push)
{
    float scale = max(scaleY, 0.01);
    float h = max(positionWS.y - originWS.y, 0.0);
    float k = h / max(heightRef * scale, 0.01);
    float mask = min(k * k, 2.25);
    float lin = saturate(k);

    float2 dir = _GameWindDirection.xz;
    float2 perp = float2(-dir.y, dir.x);
    float strength = _GameWindDirection.w;
    float t = _Time.y;
    float waveLen = max(_GameWindGust.z, 0.5);
    // 물결이 바람 쪽으로 흘러가고, 오브젝트마다 위상이 조금 다르다
    float phase = dot(originWS.xz, dir) / waveLen * GAME_WIND_TAU + frac(dot(originWS.xz, float2(0.1373, 0.0711))) * 2.0;
    float freq = _GameWindGust.w * speed * GAME_WIND_TAU;
    float gust = GameWindGustAt(originWS.xz);
    float osc = GameWindNoise(t * freq - phase);
    float lean = strength * (0.45 + 0.35 * osc) + gust * (0.8 + 0.25 * osc);
    float side = (strength + gust) * 0.22 * GameWindNoise(t * freq * 0.73 - phase * 1.3 + 2.0);
    float2 offset = (dir * lean + perp * side) * (sway * scale * mask);

    // 꿈틀(촉수 덩굴): 높이를 따라 옆으로 흐르는 물결
    offset += perp * (sin(t * 2.3 * speed - h / scale * 2.6 + phase) * wiggle * scale * sqrt(lin));

    // 고라니 둘레에서 바깥으로 눕기(높이가 비슷할 때만)
    if (push > 0.0 && _GameWindPusher.w > 0.0)
    {
        float2 d = positionWS.xz - _GameWindPusher.xz;
        float dist = length(d);
        float near = saturate(1.0 - dist / _GameWindPusher.w);
        near = near * near * (3.0 - 2.0 * near);
        near *= saturate(1.0 - abs(_GameWindPusher.y - originWS.y) / 1.5);
        offset += d / max(dist, 0.001) * (near * push * scale * lin);
    }

    // 길이를 대략 지키게 휜 만큼 내려앉는다
    float drop = min(dot(offset, offset) / (2.0 * max(h, 0.05)), h * 0.8);

    // 잎 떨림(정점마다 다른 위상)
    float vp = dot(positionWS, float3(1.7, 2.3, 1.3)) * 3.0;
    float ff = _GameWindFlutter.x * GAME_WIND_TAU * t;
    float3 flut = float3(sin(ff + vp), sin(ff * 1.13 + vp * 1.7) * 0.6, sin(ff * 0.91 + vp * 0.8))
        * (flutter * scale * (strength + gust) * lin);

    positionWS += float3(offset.x, -drop, offset.y) + flut;

    // 노멀 보정: 높이²로 휜 모양의 기울기(2 · 이동 / 높이)만큼 기울인다
    float2 shear = offset * (2.0 / max(h, 0.05));
    normalWS.y -= dot(shear, normalWS.xz);
    normalWS = normalize(normalWS);
}

#endif

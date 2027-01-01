// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

#ifndef GILLA_PVP_INCLUDED
#define GILLA_PVP_INCLUDED

// Shared bits of the PvP arena shaders (Gilla/PvpHall, Gilla/PvpGrass, Gilla/PvpStorm).
// Include after URP Core.hlsl and the shader's UnityPerMaterial CBUFFER.
//
// All three agree on one lightning clock, so a strike lights the hall, the grass and the storm
// outside the windows on the same frame:
//   * time is _Clock (seconds) when a script drives it (>= 0), otherwise the live _Time.y,
//     wrapped to the hour so it stays precise;
//   * time is cut into slots of _FlashEvery seconds (at least 2); each slot hashes its index,
//     70% of slots get a strike, at a random moment inside the slot (leaving 1.8 s for it to play).

// ---------------------------------------------------------------------------------------------
// Integer hashes (the build's own constants, so strikes land exactly where they did)
// ---------------------------------------------------------------------------------------------
uint GillaPvpMix(uint h)
{
    h *= 1597334677u;
    h ^= h >> 16;
    h *= 2246822519u;
    h ^= h >> 13;
    return h;
}

// One integer (e.g. the lightning slot) with a seed picking an independent stream.
uint GillaPvpHash1(float i, uint seed)
{
    uint x = (uint)(int)i;
    return GillaPvpMix((x * 0x5F356495u + 0xB24A8000u) ^ seed);
}

// A 2D integer cell (pass whole numbers; the fraction is dropped).
uint GillaPvpHash2(float2 cell)
{
    uint2 c = (uint2)(int2)cell;
    return GillaPvpMix((c.x * 0x5F356495u + 0xB24A8000u) ^ (c.y * 0xE336BEB9u + 0x5F5C8000u));
}

// 0..1 from all 32 bits.
float GillaPvpRand(uint h)
{
    return h * 2.3283064e-10;   // 1 / 2^32
}

// Byte n (0..3) of a hash, 0..255.
float GillaPvpByte(uint h, uint n)
{
    return (float)((h >> (n * 8u)) & 255u);
}

// ---------------------------------------------------------------------------------------------
// Lightning clock
// ---------------------------------------------------------------------------------------------
float GillaPvpClock(float clock)
{
    float t = clock < 0.0 ? _Time.y : clock;
    return fmod(t, 3600.0);
}

struct GillaPvpStrike
{
    float slot;     // index of the current _FlashEvery slot
    float t;        // seconds since this slot's strike began (negative: not yet)
    float strikes;  // 1 if this slot has a strike at all
    float light;    // the strike's light on the arena: quick rise, then an exponential fade
};

GillaPvpStrike GillaPvpLightning(float clockT, float flashEvery)
{
    GillaPvpStrike s;
    float period = max(flashEvery, 2.0);
    s.slot = floor(clockT / period);
    float inSlot = clockT - s.slot * period;

    float start = GillaPvpRand(GillaPvpHash1(s.slot, 2638206914u));           // when, inside the slot
    s.strikes = GillaPvpHash1(s.slot, 1032339851u) >= 1288490240u ? 1.0 : 0.0; // 70% of slots (>= 0.3 * 2^32)
    s.t = inSlot - start * (period - 1.8);

    float on = s.t >= 0.0 ? 1.0 : 0.0;
    float rise = smoothstep(0.0, 1.0, saturate(s.t / 0.14));    // 0.14 s to full brightness
    float fade = exp(-3.2 * max(s.t - 0.14, 0.0));
    float end = saturate((1.8 - s.t) * 4.0);                    // gone by 1.8 s
    s.light = on * s.strikes * rise * fade * end;
    return s;
}

// The arena's baked light: rgb is the scene's own bake, alpha is where the lightning reaches.
half3 GillaPvpBakedLight(half4 baked, half lightScale, half3 stormColor, half strikeLight)
{
    return baked.rgb * lightScale + stormColor * (baked.a * baked.a * strikeLight);
}

#endif // GILLA_PVP_INCLUDED

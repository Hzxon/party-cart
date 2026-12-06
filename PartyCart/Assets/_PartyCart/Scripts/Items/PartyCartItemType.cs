using System;
using System.Collections.Generic;
using UnityEngine;

public enum PartyCartItemType
{
    None = 0,
    TurboBoost = 1,
    BobOmb = 2,
    Shield = 3
}

/// <summary>
/// Metadata, procedural arcade icons, and deterministic probability rules for the Party Cart Item Box system.
/// </summary>
public static class PartyCartItemDatabase
{
    public const float RouletteDuration = 1.1f;
    public const float TurboDuration = 1.65f;
    public const float TurboSpeedMultiplier = 1.38f;
    public const float TurboAccelMultiplier = 3.2f;
    public const float ShieldDuration = 6.0f;
    public const float BombStunDuration = 0.5f;
    public const float BoxRespawnSeconds = 4.5f;

    public static readonly PartyCartItemType[] AllItems =
    {
        PartyCartItemType.TurboBoost,
        PartyCartItemType.BobOmb,
        PartyCartItemType.Shield
    };

    private static readonly Dictionary<PartyCartItemType, Texture2D> IconCache = new Dictionary<PartyCartItemType, Texture2D>();

    public static string GetDisplayName(PartyCartItemType item)
    {
        switch (item)
        {
            case PartyCartItemType.TurboBoost: return "TURBO BOOST";
            case PartyCartItemType.BobOmb: return "HOMING ROCKET";
            case PartyCartItemType.Shield: return "KART SHIELD";
            default: return "NONE";
        }
    }

    public static string GetShortCode(PartyCartItemType item)
    {
        switch (item)
        {
            case PartyCartItemType.TurboBoost: return "TB";
            case PartyCartItemType.BobOmb: return "RK";
            case PartyCartItemType.Shield: return "SH";
            default: return "?";
        }
    }

    public static string GetActionHint(PartyCartItemType item)
    {
        switch (item)
        {
            case PartyCartItemType.TurboBoost: return "PRESS E / SHIFT — TURBO BOOST";
            case PartyCartItemType.BobOmb: return "PRESS E / SHIFT — FIRE HOMING ROCKET";
            case PartyCartItemType.Shield: return "PRESS E / SHIFT — ACTIVATE SHIELD";
            default: return "HIT ITEM BOXES ON THE TRACK";
        }
    }

    public static Color32 GetThemeColor(PartyCartItemType item)
    {
        switch (item)
        {
            case PartyCartItemType.TurboBoost: return new Color32(233, 240, 89, 255);  // Acid Yellow
            case PartyCartItemType.BobOmb: return new Color32(232, 108, 74, 255);     // Terracotta Orange
            case PartyCartItemType.Shield: return new Color32(97, 198, 198, 255);     // Cyan Teal
            default: return new Color32(246, 243, 231, 255);                          // Warm Paper
        }
    }

    /// <summary>
    /// Returns a crisp, anti-aliased 128x128 arcade icon texture for the given item type.
    /// </summary>
    public static Texture2D GetIconTexture(PartyCartItemType item)
    {
        if (item == PartyCartItemType.None) return null;
        if (IconCache.TryGetValue(item, out var cached) && cached != null) return cached;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PartyCart_Icon_" + item,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                Color c = Color.clear;
                switch (item)
                {
                    case PartyCartItemType.BobOmb:
                        c = SampleBobOmbIcon(u, v);
                        break;
                    case PartyCartItemType.TurboBoost:
                        c = SampleTurboIcon(u, v);
                        break;
                    case PartyCartItemType.Shield:
                        c = SampleShieldIcon(u, v);
                        break;
                }
                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, false);
        IconCache[item] = tex;
        return tex;
    }

    private static float SmoothMask(float signedDistance, float softness = 0.014f)
    {
        return Mathf.Clamp01(0.5f - signedDistance / softness);
    }

    private static float SdfCircle(Vector2 p, Vector2 center, float radius)
    {
        return Vector2.Distance(p, center) - radius;
    }

    private static float SdfSegment(Vector2 p, Vector2 a, Vector2 b, float radius)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude - radius;
    }

    private static float SdfBox(Vector2 p, Vector2 center, Vector2 halfSize, float cornerRadius = 0f)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - halfSize + Vector2.one * cornerRadius;
        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - cornerRadius;
    }

    private static Color BlendOver(Color bottom, Color top)
    {
        float a = top.a + bottom.a * (1f - top.a);
        if (a <= 0.0001f) return Color.clear;
        Vector3 rgb = (new Vector3(top.r, top.g, top.b) * top.a + new Vector3(bottom.r, bottom.g, bottom.b) * bottom.a * (1f - top.a)) / a;
        return new Color(rgb.x, rgb.y, rgb.z, a);
    }

    private static Color SampleBobOmbIcon(float u, float v)
    {
        // Rotate UV around center (-45 deg) so rocket aligns pointing toward top-right corner
        Vector2 c = new Vector2(u - 0.50f, v - 0.50f);
        const float cosA = 0.70710678f;
        const float sinA = 0.70710678f;
        // Local coordinates: +x = forward toward nose, +y = perpendicular width
        Vector2 r = new Vector2(c.x * cosA + c.y * sinA, -c.x * sinA + c.y * cosA);

        Color result = Color.clear;
        Color outlineCol = new Color(0.965f, 0.953f, 0.906f, 1f);
        Color redCol = new Color(0.89f, 0.19f, 0.16f, 1f);
        Color darkRedCol = new Color(0.62f, 0.11f, 0.11f, 1f);
        Color goldCol = new Color(0.98f, 0.82f, 0.25f, 1f);
        Color finCol = new Color(0.14f, 0.20f, 0.27f, 1f);
        Color windowCol = new Color(0.38f, 0.84f, 0.96f, 1f);
        Color flameOuterCol = new Color(0.95f, 0.42f, 0.14f, 1f);
        Color flameInnerCol = new Color(0.98f, 0.91f, 0.34f, 1f);

        // Rocket capsule body + pointed cone approximation along +x (-0.18..+0.34)
        float dBody = SdfSegment(r, new Vector2(-0.16f, 0f), new Vector2(0.14f, 0f), 0.118f);
        float noseTaper = Mathf.Clamp01((r.x - 0.14f) / 0.22f);
        float noseHalfW = Mathf.Lerp(0.116f, 0.008f, noseTaper);
        float dNose = r.x < 0.14f
            ? (0.14f - r.x)
            : (r.x > 0.36f ? Mathf.Sqrt((r.x - 0.36f) * (r.x - 0.36f) + r.y * r.y) - 0.008f : Mathf.Abs(r.y) - noseHalfW);
        float dRocket = Mathf.Min(dBody, dNose);

        // Swept tail fins (symmetric top/bottom)
        float finBackX = -0.18f - Mathf.Max(0f, Mathf.Abs(r.y) - 0.09f) * 0.65f;
        float dFinTop = SdfSegment(r, new Vector2(-0.07f, 0.09f), new Vector2(-0.22f, 0.22f), 0.036f);
        float dFinBot = SdfSegment(r, new Vector2(-0.07f, -0.09f), new Vector2(-0.22f, -0.22f), 0.036f);
        float dFinCut = Mathf.Min(dFinTop, dFinBot);
        if (r.x < finBackX - 0.06f) dFinCut += 0.04f;

        // Thruster nozzle & exhaust flame toward -x
        float dNozzle = SdfBox(r, new Vector2(-0.19f, 0f), new Vector2(0.035f, 0.072f), 0.015f);
        float flameT = Mathf.Clamp01((-0.21f - r.x) / 0.19f);
        float flameRadius = Mathf.Lerp(0.078f, 0.006f, flameT);
        float dFlame = r.x > -0.21f
            ? r.x + 0.21f
            : (r.x < -0.40f ? Mathf.Sqrt((-0.40f - r.x) * (-0.40f - r.x) + r.y * r.y) - 0.006f : Mathf.Abs(r.y) - flameRadius);

        float dSilhouette = Mathf.Min(Mathf.Min(dRocket, dFinCut), Mathf.Min(dNozzle, dFlame));
        float stickerMask = SmoothMask(dSilhouette - 0.032f);
        result = BlendOver(result, new Color(outlineCol.r, outlineCol.g, outlineCol.b, stickerMask));

        // Tail flames
        result = BlendOver(result, new Color(flameOuterCol.r, flameOuterCol.g, flameOuterCol.b, SmoothMask(dFlame)));
        result = BlendOver(result, new Color(flameInnerCol.r, flameInnerCol.g, flameInnerCol.b, SmoothMask(dFlame + 0.025f)));

        // Fins & thruster collar
        result = BlendOver(result, new Color(finCol.r, finCol.g, finCol.b, SmoothMask(Mathf.Min(dFinCut, dNozzle))));

        // Red/shaded body & gold nose cone
        float rocketMask = SmoothMask(dRocket);
        bool isNoseTip = r.x >= 0.16f;
        Color shellCol = isNoseTip ? goldCol : (r.y < -0.02f ? darkRedCol : redCol);
        result = BlendOver(result, new Color(shellCol.r, shellCol.g, shellCol.b, rocketMask));

        // Glossy stripe along upper side of fuselage
        float dStripe = SdfSegment(r, new Vector2(-0.10f, 0.055f), new Vector2(0.11f, 0.055f), 0.018f);
        result = BlendOver(result, new Color(1f, 0.94f, 0.90f, SmoothMask(dStripe) * rocketMask * 0.65f));

        // Targeting porthole ring
        float dPortOuter = SdfCircle(r, new Vector2(0.02f, 0f), 0.058f);
        float dPortInner = SdfCircle(r, new Vector2(0.02f, 0f), 0.038f);
        result = BlendOver(result, new Color(outlineCol.r, outlineCol.g, outlineCol.b, SmoothMask(dPortOuter)));
        result = BlendOver(result, new Color(windowCol.r, windowCol.g, windowCol.b, SmoothMask(dPortInner)));

        return result;
    }

    private static Color SampleTurboIcon(float u, float v)
    {
        Vector2 p = new Vector2(u, v);
        Color result = Color.clear;

        Color inkCol = new Color(0.06f, 0.18f, 0.21f, 1f);
        Color orangeCol = new Color(0.91f, 0.42f, 0.29f, 1f);
        Color yellowCol = new Color(0.91f, 0.94f, 0.35f, 1f);
        Color whiteCol = new Color(0.99f, 0.98f, 0.92f, 1f);

        // Twin stylized nitro boost chevrons + flame trail angled forward-right
        // Chevron 1 (upper/front) & Chevron 2 (lower/back)
        Vector2 tip1 = new Vector2(0.78f, 0.72f);
        float dChev1 = Mathf.Min(
            SdfSegment(p, new Vector2(0.36f, 0.78f), tip1, 0.068f),
            SdfSegment(p, new Vector2(0.60f, 0.34f), tip1, 0.068f));

        Vector2 tip2 = new Vector2(0.56f, 0.54f);
        float dChev2 = Mathf.Min(
            SdfSegment(p, new Vector2(0.20f, 0.60f), tip2, 0.064f),
            SdfSegment(p, new Vector2(0.40f, 0.20f), tip2, 0.064f));

        float dFlameTail = SdfSegment(p, new Vector2(0.18f, 0.22f), new Vector2(0.45f, 0.48f), 0.075f);
        float dCombined = Mathf.Min(Mathf.Min(dChev1, dChev2), dFlameTail);

        // Outer dark sticker outline
        result = BlendOver(result, new Color(inkCol.r, inkCol.g, inkCol.b, SmoothMask(dCombined - 0.036f)));

        // Outer Terracotta Orange flame glow
        result = BlendOver(result, new Color(orangeCol.r, orangeCol.g, orangeCol.b, SmoothMask(dCombined - 0.008f)));

        // Inner Acid Yellow core
        float dYellow = Mathf.Min(dChev1 + 0.018f, dChev2 + 0.018f);
        result = BlendOver(result, new Color(yellowCol.r, yellowCol.g, yellowCol.b, SmoothMask(dYellow)));

        // Hot white center highlight on front chevron
        float dHot = dChev1 + 0.038f;
        result = BlendOver(result, new Color(whiteCol.r, whiteCol.g, whiteCol.b, SmoothMask(dHot)));

        return result;
    }

    private static float HexDist2D(Vector2 p)
    {
        p = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
        float r = Vector2.Dot(p, new Vector2(0.5f, 0.8660254f));
        return Mathf.Max(r, p.x);
    }

    private static float HexGrid2D(Vector2 uv)
    {
        Vector2 r = new Vector2(1f, 1.7320508f);
        Vector2 h = r * 0.5f;
        Vector2 a = new Vector2(uv.x - r.x * Mathf.Floor(uv.x / r.x), uv.y - r.y * Mathf.Floor(uv.y / r.y)) - h;
        Vector2 uvH = uv - h;
        Vector2 b = new Vector2(uvH.x - r.x * Mathf.Floor(uvH.x / r.x), uvH.y - r.y * Mathf.Floor(uvH.y / r.y)) - h;
        Vector2 g = a.sqrMagnitude < b.sqrMagnitude ? a : b;
        return HexDist2D(g);
    }

    private static Color SampleShieldIcon(float u, float v)
    {
        Vector2 p = new Vector2(u, v);
        Vector2 center = new Vector2(0.5f, 0.5f);
        float radius = 0.37f;
        float dSphere = Vector2.Distance(p, center) - radius;
        if (dSphere > 0.03f) return Color.clear;

        // Spherical projection for the hex grid so it looks like a 3D round hexagonal sphere (PF_Shield_Sphere)
        Vector2 rel = (p - center) / radius;
        float r2 = Mathf.Clamp01(rel.sqrMagnitude);
        float z = Mathf.Sqrt(Mathf.Max(0.001f, 1f - r2));
        Vector2 sphereUV = rel / (0.38f + 0.62f * z) * 3.4f;

        float hDist = HexGrid2D(sphereUV);
        float hexEdge = Mathf.SmoothStep(0.39f, 0.49f, hDist);

        float fresnel = Mathf.Pow(1f - z, 1.85f);
        float topLeftSpec = Mathf.Pow(Mathf.Clamp01(Vector3.Dot(new Vector3(rel.x, rel.y, z).normalized, new Vector3(-0.45f, 0.55f, 0.70f))), 8f);

        float sphereMask = SmoothMask(dSphere, 0.015f);
        float rimRing = SmoothMask(Mathf.Abs(dSphere + 0.012f) - 0.014f, 0.012f);

        Color deepBlue = new Color(0.03f, 0.24f, 0.48f, 0.65f);
        Color electricBlue = new Color(0.12f, 0.68f, 1.0f, 1f);
        Color cyanGlow = new Color(0.55f, 0.94f, 1.0f, 1f);

        float intensity = Mathf.Clamp01(0.22f + hexEdge * 0.72f + fresnel * 0.85f + topLeftSpec * 0.55f);
        Color rgb = Color.Lerp(deepBlue, electricBlue, Mathf.Clamp01(hexEdge * 0.85f + fresnel));
        rgb = Color.Lerp(rgb, cyanGlow, Mathf.Clamp01(rimRing + topLeftSpec * 0.8f + hexEdge * fresnel * 0.7f));
        float alpha = sphereMask * Mathf.Clamp01(0.38f + intensity * 0.62f);

        return new Color(rgb.r, rgb.g, rgb.b, alpha);
    }

    /// <summary>
    /// Chooses an item weighted by race standing (1-based rank).
    /// Leaders get more defensive/trap items; trailing racers get more catch-up boosts.
    /// </summary>
    public static PartyCartItemType RollItemForRank(int rank, int totalRacers, float random01)
    {
        random01 = Mathf.Clamp01(random01);
        if (rank <= 1)
        {
            // 1st place: 45% Shield, 40% Bob-omb, 15% Turbo Boost
            if (random01 < 0.45f) return PartyCartItemType.Shield;
            if (random01 < 0.85f) return PartyCartItemType.BobOmb;
            return PartyCartItemType.TurboBoost;
        }
        if (totalRacers > 2 && rank >= totalRacers)
        {
            // Last place: 55% Turbo Boost, 30% Bob-omb, 15% Shield
            if (random01 < 0.55f) return PartyCartItemType.TurboBoost;
            if (random01 < 0.85f) return PartyCartItemType.BobOmb;
            return PartyCartItemType.Shield;
        }
        // Middle pack: 40% Bob-omb, 35% Turbo Boost, 25% Shield
        if (random01 < 0.40f) return PartyCartItemType.BobOmb;
        if (random01 < 0.75f) return PartyCartItemType.TurboBoost;
        return PartyCartItemType.Shield;
    }
}

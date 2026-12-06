using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-car Garage Shop cosmetic skins (paint, stripe, spoiler accent, driver outfit, headwear/mask finish).
/// Applied identically in 3D gameplay (PartyCartCharacterVehicleApplier) and live 2D shop previews.
/// </summary>
public sealed class PartyCartCosmeticOption
{
    public string Id { get; }
    public string CharacterId { get; }
    public string DisplayName { get; }
    public string Tagline { get; }
    public int Price { get; }
    public Color BaseColor { get; }
    public Color TrimColor { get; }
    public Color StripeColor { get; }
    public Color AccentColor { get; }
    public Color JacketColor { get; }
    public Color GloveColor { get; }
    public Color PotColor { get; }
    public float MetalPot { get; }

    public bool IsDefault => Price <= 0 || string.Equals(Id, PartyCartCosmetics.DefaultId, StringComparison.OrdinalIgnoreCase);

    public PartyCartCosmeticOption(
        string id,
        string characterId,
        string displayName,
        string tagline,
        int price,
        string baseHex,
        string trimHex,
        string stripeHex,
        string accentHex,
        string jacketHex,
        string gloveHex,
        string potHex,
        float metalPot = 0f)
    {
        Id = id;
        CharacterId = characterId;
        DisplayName = displayName;
        Tagline = tagline;
        Price = price;
        BaseColor = ParseHex(baseHex);
        TrimColor = ParseHex(trimHex);
        StripeColor = ParseHex(stripeHex);
        AccentColor = ParseHex(accentHex);
        JacketColor = ParseHex(jacketHex);
        GloveColor = ParseHex(gloveHex);
        PotColor = ParseHex(potHex);
        MetalPot = Mathf.Clamp01(metalPot);
    }

    private static Color ParseHex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }
}

public sealed class PartyCartTopperOption
{
    public string Id { get; }
    public string DisplayName { get; }
    public string Tagline { get; }
    public int Price { get; }
    public Color PreviewColor { get; }
    public bool IsDefault => Price <= 0 || string.Equals(Id, PartyCartCosmetics.NoneId, StringComparison.OrdinalIgnoreCase);

    public PartyCartTopperOption(string id, string displayName, string tagline, int price, string hex)
    {
        Id = id;
        DisplayName = displayName;
        Tagline = tagline;
        Price = price;
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        PreviewColor = c;
    }
}

public sealed class PartyCartUnderglowOption
{
    public string Id { get; }
    public string DisplayName { get; }
    public int Price { get; }
    public Color GlowColor { get; }
    public bool IsRgb { get; }
    public bool IsDefault => Price <= 0 || string.Equals(Id, PartyCartCosmetics.OffId, StringComparison.OrdinalIgnoreCase);

    public PartyCartUnderglowOption(string id, string displayName, int price, string hex, bool isRgb = false)
    {
        Id = id;
        DisplayName = displayName;
        Price = price;
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        GlowColor = c;
        IsRgb = isRgb;
    }

    public Color EvaluateColor(float time)
    {
        if (!IsRgb) return GlowColor;
        return Color.HSVToRGB(Mathf.Repeat(time * 0.35f, 1f), 0.92f, 1f);
    }
}

public sealed class PartyCartTrailOption
{
    public string Id { get; }
    public string DisplayName { get; }
    public string Tagline { get; }
    public int Price { get; }
    public Color PrimaryColor { get; }
    public Color SecondaryColor { get; }
    public bool IsRgb { get; }
    public bool IsDefault => Price <= 0 || string.Equals(Id, PartyCartCosmetics.ClassicTrailId, StringComparison.OrdinalIgnoreCase);

    public PartyCartTrailOption(string id, string displayName, string tagline, int price, string primaryHex, string secondaryHex, bool isRgb = false)
    {
        Id = id;
        DisplayName = displayName;
        Tagline = tagline;
        Price = price;
        ColorUtility.TryParseHtmlString("#" + primaryHex, out Color p);
        ColorUtility.TryParseHtmlString("#" + secondaryHex, out Color s);
        PrimaryColor = p;
        SecondaryColor = s;
        IsRgb = isRgb;
    }

    public Color EvaluatePrimary(float time)
    {
        if (!IsRgb) return PrimaryColor;
        return Color.HSVToRGB(Mathf.Repeat(time * 0.45f, 1f), 0.92f, 1f);
    }

    public Color EvaluateSecondary(float time)
    {
        if (!IsRgb) return SecondaryColor;
        return Color.HSVToRGB(Mathf.Repeat(time * 0.45f + 0.18f, 1f), 0.78f, 1f);
    }
}

public static class PartyCartCosmetics
{
    public const string DefaultId = "default";
    public const string NoneId = "none";
    public const string OffId = "off";
    public const string ClassicTrailId = "classic";

    public static readonly PartyCartTopperOption[] Toppers =
    {
        new PartyCartTopperOption(NoneId, "NONE", "Clean Factory Roof", 0, "64748B"),
        new PartyCartTopperOption("crown", "CROWN", "Champion Golden Crown", 500, "FACC15"),
        new PartyCartTopperOption("halo", "HALO", "Floating Neon Halo", 400, "22D3EE"),
        new PartyCartTopperOption("horns", "HORNS", "Crimson Devil Horns", 450, "EF4444"),
        new PartyCartTopperOption("nitro", "NITRO", "Twin Rear Nitro Tank", 600, "38BDF8")
    };

    public static readonly PartyCartUnderglowOption[] Underglows =
    {
        new PartyCartUnderglowOption(OffId, "OFF", 0, "1E3A8A"),
        new PartyCartUnderglowOption("cyan", "CYAN", 250, "22D3EE"),
        new PartyCartUnderglowOption("pink", "PINK", 350, "F43F5E"),
        new PartyCartUnderglowOption("gold", "GOLD", 450, "FACC15"),
        new PartyCartUnderglowOption("rgb", "RGB", 650, "A855F7", true)
    };

    public static readonly PartyCartTrailOption[] Trails =
    {
        new PartyCartTrailOption(ClassicTrailId, "CLASSIC FLAME", "Arcade Cyan Sparks & Orange Flame", 0, "FF6B2B", "FFE45E"),
        new PartyCartTrailOption("plasma", "CYBER PLASMA", "Electric Cyan Ribbons & Ice Sparks", 300, "06B6D4", "CFFAFE"),
        new PartyCartTrailOption("sakura", "SAKURA PETAL", "Blossom Pink Boost & Gold Sparks", 450, "EC4899", "FDE047"),
        new PartyCartTrailOption("toxic", "EMERALD ACID", "Neon Emerald Flame & Lime Wake", 550, "10B981", "A3E635"),
        new PartyCartTrailOption("rainbow", "HYPER RAINBOW", "Prismatic Cycling Boost & Drift", 850, "F43F5E", "38BDF8", true)
    };

    public static PartyCartTopperOption GetTopper(string id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            for (int i = 0; i < Toppers.Length; i++)
                if (string.Equals(Toppers[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Toppers[i];
        }
        return Toppers[0];
    }

    public static PartyCartUnderglowOption GetUnderglow(string id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            for (int i = 0; i < Underglows.Length; i++)
                if (string.Equals(Underglows[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Underglows[i];
        }
        return Underglows[0];
    }

    public static PartyCartTrailOption GetTrail(string id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            for (int i = 0; i < Trails.Length; i++)
                if (string.Equals(Trails[i].Id, id, StringComparison.OrdinalIgnoreCase)) return Trails[i];
        }
        return Trails[0];
    }

    private static readonly Dictionary<string, PartyCartCosmeticOption[]> Catalog =
        new Dictionary<string, PartyCartCosmeticOption[]>(StringComparer.OrdinalIgnoreCase)
        {
            {
                PartyCartCharacterVehicleApplier.IdPotHead,
                new[]
                {
                    new PartyCartCosmeticOption(
                        DefaultId, PartyCartCharacterVehicleApplier.IdPotHead,
                        "CLASSIC MINT", "Factory Teal & Coral", 0,
                        "79C5C1", "173F47", "F5E8CB", "CE6047", "C56548", "EAE0C9", "F3E7CE", 0f),
                    new PartyCartCosmeticOption(
                        "crimson-gp", PartyCartCharacterVehicleApplier.IdPotHead,
                        "CRIMSON GP", "Racing Red & Gold Alloy", 250,
                        "D92B2B", "1B1E28", "FFF6EA", "F4B936", "A81C24", "F7F2E8", "E8D8BE", 0.85f),
                    new PartyCartCosmeticOption(
                        "sakura-gold", PartyCartCharacterVehicleApplier.IdPotHead,
                        "SAKURA BLOOM", "Cherry Pink & Pearl White", 450,
                        "F27BA5", "4A2040", "FFF4F8", "F6C453", "D95887", "FFF8FA", "FDECF2", 0.35f),
                    new PartyCartCosmeticOption(
                        "cyber-eclipse", PartyCartCharacterVehicleApplier.IdPotHead,
                        "CYBER ECLIPSE", "Stealth Carbon & Neon Cyan", 750,
                        "1E2638", "0B101B", "22D3EE", "00F5D4", "2D384F", "D9F9FF", "BAC8D9", 1.0f),
                }
            },
            {
                PartyCartCharacterVehicleApplier.IdCardboardMask,
                new[]
                {
                    new PartyCartCosmeticOption(
                        DefaultId, PartyCartCharacterVehicleApplier.IdCardboardMask,
                        "KRAFT TURBO", "Coral Body & Classic Kraft", 0,
                        "E05A47", "1B3B42", "F4E8D0", "F2C14E", "285864", "EFE4CE", "C89B6E", 0f),
                    new PartyCartCosmeticOption(
                        "prime-stealth", PartyCartCharacterVehicleApplier.IdCardboardMask,
                        "PRIME PARCEL", "Matte Charcoal & Hazard Amber", 250,
                        "272E3D", "131722", "FFF3D1", "FFB703", "3A4357", "EFE4CE", "D4A373", 0f),
                    new PartyCartCosmeticOption(
                        "arctic-frost", PartyCartCharacterVehicleApplier.IdCardboardMask,
                        "ARCTIC FROST", "Glacier Blue & Ice Chrome", 450,
                        "38BDF8", "14375C", "F0F9FF", "7DD3FC", "1D4ED8", "F8FAFC", "DCEBFA", 0.65f),
                    new PartyCartCosmeticOption(
                        "gold-edition", PartyCartCharacterVehicleApplier.IdCardboardMask,
                        "GOLD EDITION", "Royal Gold & Crimson Trim", 750,
                        "F5B727", "1C1917", "FFFBEB", "E11D48", "991B1B", "FEF3C7", "E8D39B", 1.0f),
                }
            },
            {
                PartyCartCharacterVehicleApplier.IdRobberCar,
                new[]
                {
                    new PartyCartCosmeticOption(
                        DefaultId, PartyCartCharacterVehicleApplier.IdRobberCar,
                        "GOLD HEIST", "Classic Mustard & Crimson", 0,
                        "E8B84B", "1B3238", "F6EFE2", "C84B39", "243640", "F2D2B6", "32424A", 0f),
                    new PartyCartCosmeticOption(
                        "midnight-bandit", PartyCartCharacterVehicleApplier.IdRobberCar,
                        "MIDNIGHT BANDIT", "Obsidian Violet & Neon Pink", 250,
                        "2A1E47", "130D24", "FCE7F3", "EC4899", "3D2B66", "F2D2B6", "1E1B2E", 0f),
                    new PartyCartCosmeticOption(
                        "turbo-pursuit", PartyCartCharacterVehicleApplier.IdRobberCar,
                        "TURBO PURSUIT", "Enforcer Black & Siren Blue", 450,
                        "18202C", "0D1117", "F8FAFC", "3B82F6", "1E3A8A", "F2D2B6", "1F2937", 0f),
                    new PartyCartCosmeticOption(
                        "emerald-vip", PartyCartCharacterVehicleApplier.IdRobberCar,
                        "EMERALD VIP", "Emerald Metallic & Champagne", 750,
                        "10B981", "064E3B", "FFFBEB", "FBBF24", "065F46", "F2D2B6", "CBD5E1", 0.9f),
                }
            }
        };

    private static readonly Dictionary<string, Texture2D> PreviewCutoutCache =
        new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Texture2D> UiIconCache =
        new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCaches()
    {
        foreach (var tex in PreviewCutoutCache.Values)
        {
            if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
        }
        PreviewCutoutCache.Clear();
        foreach (var tex in UiIconCache.Values)
        {
            if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
        }
        UiIconCache.Clear();
    }

    public static PartyCartCosmeticOption[] GetOptions(string characterId)
    {
        if (!string.IsNullOrWhiteSpace(characterId) && Catalog.TryGetValue(characterId, out var options))
            return options;
        return Catalog[PartyCartCharacterVehicleApplier.IdPotHead];
    }

    public static PartyCartCosmeticOption GetOption(string characterId, string cosmeticId)
    {
        var options = GetOptions(characterId);
        if (!string.IsNullOrWhiteSpace(cosmeticId))
        {
            for (int i = 0; i < options.Length; i++)
            {
                if (string.Equals(options[i].Id, cosmeticId, StringComparison.OrdinalIgnoreCase))
                    return options[i];
            }
        }
        return options[0];
    }

    public static string GetStorageKey(string characterId, string cosmeticId)
    {
        return (characterId ?? string.Empty).ToLowerInvariant() + ":" + (cosmeticId ?? DefaultId).ToLowerInvariant();
    }

    public static void ApplyToMaterial(Material mat, string characterId, string cosmeticId, bool isFenderPart)
    {
        if (mat == null) return;
        var opt = GetOption(characterId, cosmeticId);

        int carType = 0;
        if (string.Equals(characterId, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase))
            carType = 1;
        else if (string.Equals(characterId, PartyCartCharacterVehicleApplier.IdRobberCar, StringComparison.OrdinalIgnoreCase))
            carType = 2;

        if (mat.HasProperty("_CarType")) mat.SetFloat("_CarType", carType);
        if (mat.HasProperty("_FenderPart")) mat.SetFloat("_FenderPart", isFenderPart ? 1f : 0f);
        if (!isFenderPart && mat.HasProperty("_ModelOffset")) mat.SetVector("_ModelOffset", Vector4.zero);
        if (mat.HasProperty("_MetalPot")) mat.SetFloat("_MetalPot", opt.MetalPot);

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", opt.BaseColor);
        if (mat.HasProperty("_TrimColor")) mat.SetColor("_TrimColor", opt.TrimColor);
        if (mat.HasProperty("_StripeColor")) mat.SetColor("_StripeColor", opt.StripeColor);
        if (mat.HasProperty("_AccentColor")) mat.SetColor("_AccentColor", opt.AccentColor);
        if (mat.HasProperty("_JacketColor")) mat.SetColor("_JacketColor", opt.JacketColor);
        if (mat.HasProperty("_GloveColor")) mat.SetColor("_GloveColor", opt.GloveColor);
        if (mat.HasProperty("_PotColor")) mat.SetColor("_PotColor", opt.PotColor);
    }

    /// <summary>
    /// Generates and caches a live color-shifted transparent kart cutout for the UI showcase preview.
    /// Falls back safely to the base cutout if GPU readback is unavailable.
    /// </summary>
    public static Texture2D ResolveCosmeticPreviewTexture(PartyCartCharacterOption character, PartyCartCosmeticOption cosmetic)
    {
        Texture2D baseTex = PartyCartArcadeVisuals.ResolveTransparentKartTexture(character, true);
        if (baseTex == null || cosmetic == null || cosmetic.IsDefault) return baseTex;

        string cacheKey = GetStorageKey(character?.id, cosmetic.Id);
        if (PreviewCutoutCache.TryGetValue(cacheKey, out var cached) && cached != null)
            return cached;

        Texture2D readableCopy = null;
        RenderTexture rt = null;
        RenderTexture prev = RenderTexture.active;
        try
        {
            int w = Mathf.Min(512, baseTex.width);
            int h = Mathf.Min(512, baseTex.height);
            rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(baseTex, rt);
            RenderTexture.active = rt;

            readableCopy = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "CosmeticPreview_" + cacheKey,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            readableCopy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        }
        catch (Exception)
        {
            if (readableCopy != null) UnityEngine.Object.DestroyImmediate(readableCopy);
            return baseTex;
        }
        finally
        {
            RenderTexture.active = prev;
            if (rt != null) RenderTexture.ReleaseTemporary(rt);
        }

        Color32[] pixels = readableCopy.GetPixels32();
        string charId = character?.id ?? PartyCartCharacterVehicleApplier.IdPotHead;
        RecolorCutoutPixels(pixels, charId, cosmetic);
        readableCopy.SetPixels32(pixels);
        readableCopy.Apply(false, true);
        PreviewCutoutCache[cacheKey] = readableCopy;
        return readableCopy;
    }

    private static void RecolorCutoutPixels(Color32[] pixels, string charId, PartyCartCosmeticOption cosmetic)
    {
        bool isPotHead = string.Equals(charId, PartyCartCharacterVehicleApplier.IdPotHead, StringComparison.OrdinalIgnoreCase);
        bool isCardboard = string.Equals(charId, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase);

        Color.RGBToHSV(cosmetic.BaseColor, out float bodyH, out float bodyS, out float bodyV);
        Color.RGBToHSV(cosmetic.AccentColor, out float accH, out float accS, out float accV);
        Color.RGBToHSV(cosmetic.TrimColor, out float trimH, out float trimS, out float trimV);

        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 c32 = pixels[i];
            if (c32.a < 8) continue;

            Color c = c32;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (v < 0.16f || s < 0.16f) continue;

            if (isPotHead)
            {
                // Teal shell -> BaseColor
                if (h >= 0.39f && h <= 0.58f && s >= 0.18f)
                {
                    float outV = Mathf.Clamp01(v * Mathf.Lerp(0.45f, 1.15f, bodyV));
                    float outS = Mathf.Clamp01(s * 0.35f + bodyS * 0.72f);
                    Color painted = Color.HSVToRGB(bodyH, outS, outV);
                    pixels[i] = new Color(painted.r, painted.g, painted.b, c.a);
                }
                // Coral orange wing / jacket -> AccentColor
                else if ((h <= 0.07f || h >= 0.93f) && s >= 0.28f)
                {
                    float outV = Mathf.Clamp01(v * Mathf.Lerp(0.55f, 1.12f, accV));
                    float outS = Mathf.Clamp01(s * 0.3f + accS * 0.75f);
                    Color painted = Color.HSVToRGB(accH, outS, outV);
                    pixels[i] = new Color(painted.r, painted.g, painted.b, c.a);
                }
            }
            else if (isCardboard)
            {
                // Red body shell -> BaseColor
                if ((h <= 0.06f || h >= 0.93f) && s >= 0.38f)
                {
                    float outV = Mathf.Clamp01(v * Mathf.Lerp(0.45f, 1.15f, bodyV));
                    float outS = Mathf.Clamp01(s * 0.35f + bodyS * 0.72f);
                    Color painted = Color.HSVToRGB(bodyH, outS, outV);
                    pixels[i] = new Color(painted.r, painted.g, painted.b, c.a);
                }
                // Deep teal stripes & jacket -> Trim/Accent blend
                else if (h >= 0.44f && h <= 0.62f && s >= 0.25f)
                {
                    float useH = accS > trimS ? accH : trimH;
                    float useS = accS > trimS ? accS : trimS;
                    float useV = accS > trimS ? accV : trimV;
                    Color painted = Color.HSVToRGB(useH, Mathf.Clamp01(useS * 0.85f), Mathf.Clamp01(v * Mathf.Lerp(0.5f, 1.15f, useV)));
                    pixels[i] = new Color(painted.r, painted.g, painted.b, c.a);
                }
            }
            else
            {
                // Robber Car: yellow-gold body -> BaseColor
                if (h >= 0.08f && h <= 0.17f && s >= 0.35f && v >= 0.32f)
                {
                    float outV = Mathf.Clamp01(v * Mathf.Lerp(0.38f, 1.12f, bodyV));
                    float outS = Mathf.Clamp01(s * 0.30f + bodyS * 0.78f);
                    Color painted = Color.HSVToRGB(bodyH, outS, outV);
                    pixels[i] = new Color(painted.r, painted.g, painted.b, c.a);
                }
                // Crimson door trim -> AccentColor
                else if ((h <= 0.06f || h >= 0.93f) && s >= 0.38f)
                {
                    float outV = Mathf.Clamp01(v * Mathf.Lerp(0.55f, 1.12f, accV));
                    float outS = Mathf.Clamp01(s * 0.3f + accS * 0.75f);
                    Color painted = Color.HSVToRGB(accH, outS, outV);
                    pixels[i] = new Color(painted.r, painted.g, painted.b, c.a);
                }
            }
        }
    }

    public static Texture2D GetTopperIcon(string topperId)
    {
        string id = string.IsNullOrWhiteSpace(topperId) ? NoneId : topperId.ToLowerInvariant();
        string key = "topper:" + id;
        if (UiIconCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PartyCartTopperIcon_" + id,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                Color c;
                switch (id)
                {
                    case "crown": c = SampleCrownIcon(u, v); break;
                    case "halo": c = SampleHaloIcon(u, v); break;
                    case "horns": c = SampleHornsIcon(u, v); break;
                    case "nitro": c = SampleNitroIcon(u, v); break;
                    default: c = SampleNoneIcon(u, v); break;
                }
                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);
        UiIconCache[key] = tex;
        return tex;
    }

    public static Texture2D GetUnderglowBarIcon(PartyCartUnderglowOption opt)
    {
        string id = opt != null ? opt.Id.ToLowerInvariant() : OffId;
        string key = "underglow:" + id;
        if (UiIconCache.TryGetValue(key, out var cached) && cached != null) return cached;

        const int w = 128;
        const int h = 64;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = "PartyCartUnderglowIcon_" + id,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color[w * h];

        bool isOff = opt == null || opt.IsDefault;
        bool isRgb = opt != null && opt.IsRgb;
        Color baseCol = opt != null ? opt.GlowColor : new Color(0.14f, 0.28f, 0.55f);

        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                // Rounded horizontal bar centered at (0.5, 0.5)
                Vector2 p = new Vector2((u - 0.5f) * 2f, (v - 0.5f));
                float d = SdfBox(p, Vector2.zero, new Vector2(0.72f, 0.135f), 0.085f);

                if (isOff)
                {
                    float mask = SmoothMask(d, 0.025f);
                    pixels[y * w + x] = new Color(0.16f, 0.34f, 0.66f, mask * 0.72f);
                }
                else
                {
                    Color col = isRgb
                        ? Color.HSVToRGB(Mathf.Clamp01((u - 0.12f) / 0.76f), 0.92f, 1f)
                        : baseCol;
                    float bloom = Mathf.Exp(-Mathf.Max(0f, d) * 8.5f) * 0.78f;
                    float bodyMask = SmoothMask(d, 0.022f);
                    float coreMask = SmoothMask(d + 0.048f, 0.028f);

                    Color c = new Color(col.r, col.g, col.b, bloom);
                    c = BlendOver(c, new Color(col.r, col.g, col.b, bodyMask));
                    c = BlendOver(c, new Color(1f, 1f, 1f, coreMask * 0.55f));
                    pixels[y * w + x] = c;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false, true);
        UiIconCache[key] = tex;
        return tex;
    }

    private static float SmoothMask(float d, float softness = 0.016f) => Mathf.Clamp01(0.5f - d / softness);

    private static float SdfCircle(Vector2 p, Vector2 c, float r) => Vector2.Distance(p, c) - r;

    private static float SdfBox(Vector2 p, Vector2 c, Vector2 halfSize, float radius)
    {
        Vector2 d = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - halfSize + Vector2.one * radius;
        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f) - radius;
    }

    private static float SdfSegment(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude - r;
    }

    private static float SdfTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 e0 = b - a, e1 = c - b, e2 = a - c;
        Vector2 v0 = p - a, v1 = p - b, v2 = p - c;
        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Mathf.Max(0.0001f, Vector2.Dot(e0, e0)));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Mathf.Max(0.0001f, Vector2.Dot(e1, e1)));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Mathf.Max(0.0001f, Vector2.Dot(e2, e2)));
        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        Vector2 d = Vector2.Min(Vector2.Min(
            new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
            new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
            new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
        return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
    }

    private static Color BlendOver(Color bottom, Color top)
    {
        float a = top.a + bottom.a * (1f - top.a);
        if (a <= 0.0001f) return Color.clear;
        Vector3 rgb = (new Vector3(top.r, top.g, top.b) * top.a + new Vector3(bottom.r, bottom.g, bottom.b) * bottom.a * (1f - top.a)) / a;
        return new Color(rgb.x, rgb.y, rgb.z, a);
    }

    private static Color SampleNoneIcon(float u, float v)
    {
        Vector2 p = new Vector2(u, v);
        float dRing = Mathf.Abs(SdfCircle(p, new Vector2(0.5f, 0.5f), 0.30f)) - 0.042f;
        float dSlash = SdfSegment(p, new Vector2(0.30f, 0.30f), new Vector2(0.70f, 0.70f), 0.040f);
        float d = Mathf.Min(dRing, dSlash);
        return new Color(0.42f, 0.64f, 0.94f, SmoothMask(d, 0.018f));
    }

    private static Color SampleCrownIcon(float u, float v)
    {
        Vector2 p = new Vector2(u, v);
        Color res = Color.clear;

        float dBase = SdfBox(p, new Vector2(0.5f, 0.32f), new Vector2(0.28f, 0.11f), 0.04f);
        float dMid = SdfTriangle(p, new Vector2(0.33f, 0.34f), new Vector2(0.67f, 0.34f), new Vector2(0.50f, 0.80f));
        float dLeft = SdfTriangle(p, new Vector2(0.23f, 0.34f), new Vector2(0.45f, 0.34f), new Vector2(0.18f, 0.72f));
        float dRight = SdfTriangle(p, new Vector2(0.55f, 0.34f), new Vector2(0.77f, 0.34f), new Vector2(0.82f, 0.72f));
        float dTipM = SdfCircle(p, new Vector2(0.50f, 0.81f), 0.042f);
        float dTipL = SdfCircle(p, new Vector2(0.18f, 0.73f), 0.036f);
        float dTipR = SdfCircle(p, new Vector2(0.82f, 0.73f), 0.036f);

        float dCrown = Mathf.Min(Mathf.Min(dBase, dMid), Mathf.Min(Mathf.Min(dLeft, dRight), Mathf.Min(dTipM, Mathf.Min(dTipL, dTipR))));
        // Dark amber outline
        res = BlendOver(res, new Color(0.44f, 0.21f, 0.03f, SmoothMask(dCrown - 0.028f)));

        // Golden body gradient
        float bodyMask = SmoothMask(dCrown);
        Color gold = Color.Lerp(new Color(0.95f, 0.64f, 0.08f), new Color(1.0f, 0.92f, 0.32f), Mathf.Clamp01((v - 0.2f) / 0.65f));
        if (Mathf.Abs(u - 0.45f) < 0.09f) gold = Color.Lerp(gold, Color.white, 0.25f);
        res = BlendOver(res, new Color(gold.r, gold.g, gold.b, bodyMask));

        // Bottom band trim
        float dBand = SdfBox(p, new Vector2(0.5f, 0.255f), new Vector2(0.26f, 0.035f), 0.015f);
        res = BlendOver(res, new Color(0.78f, 0.45f, 0.05f, SmoothMask(dBand) * bodyMask));

        // Center ruby & side sapphire jewels
        float dRuby = SdfCircle(p, new Vector2(0.50f, 0.42f), 0.052f);
        float dGemL = SdfCircle(p, new Vector2(0.32f, 0.38f), 0.036f);
        float dGemR = SdfCircle(p, new Vector2(0.68f, 0.38f), 0.036f);
        res = BlendOver(res, new Color(0.94f, 0.18f, 0.24f, SmoothMask(dRuby)));
        res = BlendOver(res, new Color(0.20f, 0.78f, 0.98f, SmoothMask(Mathf.Min(dGemL, dGemR))));

        return res;
    }

    private static Color SampleHaloIcon(float u, float v)
    {
        Vector2 p = new Vector2((u - 0.5f) / 0.38f, (v - 0.52f) / 0.135f);
        float d = Mathf.Abs(p.magnitude - 1f) * 0.24f;
        float bloom = Mathf.Exp(-Mathf.Max(0f, d - 0.025f) * 14f) * 0.85f;
        float ring = SmoothMask(d - 0.036f, 0.022f);
        float core = SmoothMask(d - 0.014f, 0.016f);

        Color c = new Color(0.08f, 0.86f, 1.0f, bloom);
        c = BlendOver(c, new Color(0.18f, 0.94f, 1.0f, ring));
        c = BlendOver(c, new Color(1f, 1f, 1f, core * 0.88f));
        return c;
    }

    private static Color SampleHornsIcon(float u, float v)
    {
        // Symmetric curved devil horns mirrored across u = 0.5
        float mx = Mathf.Abs(u - 0.5f);
        Vector2 p = new Vector2(mx, v);
        // Curved spine from base (0.14, 0.30) through mid (0.31, 0.46) to sharp tip (0.28, 0.78)
        float d1 = SdfSegment(p, new Vector2(0.15f, 0.30f), new Vector2(0.29f, 0.45f), Mathf.Lerp(0.105f, 0.072f, Mathf.Clamp01((v - 0.25f) / 0.25f)));
        float d2 = SdfSegment(p, new Vector2(0.29f, 0.45f), new Vector2(0.27f, 0.77f), Mathf.Lerp(0.072f, 0.014f, Mathf.Clamp01((v - 0.45f) / 0.33f)));
        float d = Mathf.Min(d1, d2);

        Color res = Color.clear;
        res = BlendOver(res, new Color(0.28f, 0.03f, 0.04f, SmoothMask(d - 0.026f)));
        float mask = SmoothMask(d);
        Color red = Color.Lerp(new Color(0.68f, 0.06f, 0.08f), new Color(0.98f, 0.22f, 0.18f), Mathf.Clamp01((v - 0.22f) / 0.56f));
        res = BlendOver(res, new Color(red.r, red.g, red.b, mask));

        // Glossy specular crescent
        float dSpec = SdfSegment(p, new Vector2(0.21f, 0.38f), new Vector2(0.28f, 0.62f), 0.018f);
        res = BlendOver(res, new Color(1f, 0.76f, 0.72f, SmoothMask(dSpec) * mask * 0.72f));
        return res;
    }

    private static Color SampleNitroIcon(float u, float v)
    {
        float mx = Mathf.Abs(u - 0.5f);
        Vector2 p = new Vector2(mx, v);
        float dTank = SdfBox(p, new Vector2(0.16f, 0.46f), new Vector2(0.105f, 0.24f), 0.075f);
        float dCap = SdfBox(p, new Vector2(0.16f, 0.74f), new Vector2(0.055f, 0.055f), 0.02f);
        float dAll = Mathf.Min(dTank, dCap);

        Color res = Color.clear;
        res = BlendOver(res, new Color(0.05f, 0.12f, 0.26f, SmoothMask(dAll - 0.026f)));
        float tankMask = SmoothMask(dTank);
        Color blue = Color.Lerp(new Color(0.04f, 0.44f, 0.85f), new Color(0.24f, 0.84f, 1.0f), Mathf.Clamp01((mx - 0.06f) / 0.18f));
        res = BlendOver(res, new Color(blue.r, blue.g, blue.b, tankMask));

        // Gold strap across cylinders
        float dStrap = SdfBox(p, new Vector2(0.16f, 0.46f), new Vector2(0.112f, 0.045f), 0.01f);
        res = BlendOver(res, new Color(0.98f, 0.80f, 0.20f, SmoothMask(dStrap) * tankMask));
        // Red valve cap
        res = BlendOver(res, new Color(0.94f, 0.22f, 0.20f, SmoothMask(dCap)));
        return res;
    }
}

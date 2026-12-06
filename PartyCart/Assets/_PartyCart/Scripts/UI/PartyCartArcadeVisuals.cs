using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Shared Party Cart Bright CTR Arcade UI primitives:
/// - Cached procedural radial gradient + checkered Texture2D backdrops
/// - Transparent kart cutout resolver (zero cream box backgrounds)
/// - Resolution-independent Painter2D layers for bright diagonal panels, Title emblem, and turntables.
/// </summary>
public static class PartyCartArcadeVisuals
{
    private static readonly Dictionary<string, Texture2D> CachedTextures = new Dictionary<string, Texture2D>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTextures()
    {
        foreach (var tex in CachedTextures.Values)
        {
            if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
        }
        CachedTextures.Clear();
    }

    /// <summary>
    /// Resolves the clean transparent-background PNG cutout for a Party Cart vehicle when available.
    /// </summary>
    public static Texture2D ResolveTransparentKartTexture(PartyCartCharacterOption character, bool fallbackPortrait = false)
    {
        if (character == null) return null;
        string id = character.id ?? string.Empty;
        string resourceName = null;

        if (string.Equals(id, PartyCartCharacterVehicleApplier.IdPotHead, StringComparison.OrdinalIgnoreCase))
            resourceName = "PartyCart/UI/Kart_PotHead_Cutout";
        else if (string.Equals(id, PartyCartCharacterVehicleApplier.IdRobberCar, StringComparison.OrdinalIgnoreCase))
            resourceName = "PartyCart/UI/Kart_RobberCar_Cutout";
        else if (string.Equals(id, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase))
            resourceName = "PartyCart/UI/Kart_CardboardMask_Cutout";

        if (!string.IsNullOrEmpty(resourceName))
        {
            var cutout = Resources.Load<Texture2D>(resourceName);
            if (cutout != null) return cutout;
        }

        return fallbackPortrait ? (character.portrait ?? character.preview) : (character.preview ?? character.portrait);
    }

    public static Texture2D GetOrCreateRadialCheckerTexture(
        string key,
        Color centerColor,
        Color edgeColor,
        float checkerAlpha = 0.06f,
        int width = 512,
        int height = 288,
        int tileSize = 34)
    {
        if (CachedTextures.TryGetValue(key, out var existing) && existing != null)
            return existing;

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = "PartyCartUI_" + key,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color32[width * height];
        float cx = width * 0.36f;
        float cy = height * 0.52f;
        float maxDist = Mathf.Sqrt(width * width * 0.65f + height * height * 0.65f);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float t = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / maxDist);
                Color col = Color.Lerp(centerColor, edgeColor, t * t * 0.7f + t * 0.3f);

                int ix = Mathf.FloorToInt(x / (float)tileSize);
                int iy = Mathf.FloorToInt(y / (float)tileSize);
                if (((ix + iy) & 1) == 0)
                {
                    col.r = Mathf.Clamp01(col.r + checkerAlpha);
                    col.g = Mathf.Clamp01(col.g + checkerAlpha);
                    col.b = Mathf.Clamp01(col.b + checkerAlpha);
                }

                pixels[y * width + x] = col;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        CachedTextures[key] = tex;
        return tex;
    }

    public static void ApplyBackgroundTexture(VisualElement target, Texture2D tex, ScaleMode mode = ScaleMode.ScaleAndCrop)
    {
        if (target == null || tex == null) return;
        target.style.backgroundImage = new StyleBackground(tex);
        target.style.backgroundSize = new BackgroundSize(
            mode == ScaleMode.ScaleToFit ? BackgroundSizeType.Contain : BackgroundSizeType.Cover);
        target.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
        target.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
        target.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
    }

    /// <summary>
    /// Installs a Painter2D layer behind an element's children (index 0, pickingMode = Ignore).
    /// </summary>
    public static VisualElement AttachPaintedLayer(VisualElement host, string layerName, Action<MeshGenerationContext> onDraw)
    {
        if (host == null) return null;
        var existing = host.Q<VisualElement>(layerName);
        if (existing != null) existing.RemoveFromHierarchy();

        var layer = new VisualElement
        {
            name = layerName,
            pickingMode = PickingMode.Ignore
        };
        layer.style.position = Position.Absolute;
        layer.style.left = 0;
        layer.style.right = 0;
        layer.style.top = 0;
        layer.style.bottom = 0;
        layer.generateVisualContent += onDraw;
        layer.RegisterCallback<GeometryChangedEvent>(_ => layer.MarkDirtyRepaint());
        host.Insert(0, layer);
        return layer;
    }

    /// <summary>
    /// Paints the Bright CTR Arcade diagonally slanted electric-blue panel (matching Attach 2).
    /// </summary>
    public static void AttachDiagonalBluePanel(VisualElement panel, float slantPx = 95f, bool rightSide = true)
    {
        AttachPaintedLayer(panel, "arcade-diagonal-bg", ctx =>
        {
            var rect = ctx.visualElement.contentRect;
            if (rect.width < 10f || rect.height < 10f) return;

            var p = ctx.painter2D;
            float w = rect.width;
            float h = rect.height;

            // Bright electric-royal CTR blue fill
            p.fillColor = new Color32(20, 118, 236, 246);
            p.BeginPath();
            if (rightSide)
            {
                p.MoveTo(new Vector2(slantPx, 0f));
                p.LineTo(new Vector2(w, 0f));
                p.LineTo(new Vector2(w, h));
                p.LineTo(new Vector2(0f, h));
            }
            else
            {
                p.MoveTo(new Vector2(0f, 0f));
                p.LineTo(new Vector2(w, 0f));
                p.LineTo(new Vector2(w - slantPx, h));
                p.LineTo(new Vector2(0f, h));
            }
            p.ClosePath();
            p.Fill();

            // Lower shade sweep for depth
            p.fillColor = new Color32(10, 70, 174, 125);
            p.BeginPath();
            if (rightSide)
            {
                p.MoveTo(new Vector2(slantPx * 0.48f, h * 0.45f));
                p.LineTo(new Vector2(w, h * 0.30f));
                p.LineTo(new Vector2(w, h));
                p.LineTo(new Vector2(0f, h));
            }
            else
            {
                p.MoveTo(new Vector2(0f, h * 0.35f));
                p.LineTo(new Vector2(w - slantPx * 0.45f, h * 0.48f));
                p.LineTo(new Vector2(w - slantPx, h));
                p.LineTo(new Vector2(0f, h));
            }
            p.ClosePath();
            p.Fill();

            // Subtle white checkered tiles
            p.fillColor = new Color32(255, 255, 255, 18);
            float tile = 48f;
            for (float y = 10f; y < h - 8f; y += tile)
            {
                float tY = y / h;
                float minX = rightSide ? Mathf.Lerp(slantPx, 0f, tY) + 18f : 10f;
                float maxX = rightSide ? w - 10f : Mathf.Lerp(w, w - slantPx, tY) - 18f;
                int row = Mathf.FloorToInt(y / tile);
                for (float x = minX; x + tile * 0.7f < maxX; x += tile)
                {
                    int col = Mathf.FloorToInt(x / tile);
                    if (((row + col) & 1) == 0)
                    {
                        p.BeginPath();
                        p.MoveTo(new Vector2(x, y));
                        p.LineTo(new Vector2(x + tile * 0.88f, y));
                        p.LineTo(new Vector2(x + tile * 0.88f - 6f, y + tile * 0.88f));
                        p.LineTo(new Vector2(x - 6f, y + tile * 0.88f));
                        p.ClosePath();
                        p.Fill();
                    }
                }
            }

            // Crisp bright white edge stripe
            p.strokeColor = new Color32(235, 248, 255, 215);
            p.lineWidth = 6f;
            p.BeginPath();
            if (rightSide)
            {
                p.MoveTo(new Vector2(slantPx, 0f));
                p.LineTo(new Vector2(0f, h));
            }
            else
            {
                p.MoveTo(new Vector2(w, 0f));
                p.LineTo(new Vector2(w - slantPx, h));
            }
            p.Stroke();
        });
    }

    /// <summary>
    /// Paints the Title Screen focal emblem: warm halo + royal-blue ring + crisp B&amp;W checkered disc.
    /// </summary>
    public static void AttachTitleEmblem(VisualElement host)
    {
        AttachPaintedLayer(host, "title-emblem-art", ctx =>
        {
            var rect = ctx.visualElement.contentRect;
            if (rect.width < 20f || rect.height < 20f) return;

            var p = ctx.painter2D;
            Vector2 c = rect.center;
            float outerR = Mathf.Min(rect.width, rect.height) * 0.46f;
            float innerR = outerR * 0.82f;

            // Soft golden radial glow behind emblem
            p.fillColor = new Color32(255, 228, 92, 48);
            p.BeginPath();
            p.Arc(c, outerR * 1.25f, 0f, 360f);
            p.ClosePath();
            p.Fill();

            // Drop shadow
            p.fillColor = new Color32(60, 10, 2, 125);
            p.BeginPath();
            p.Arc(c + new Vector2(0f, 12f), outerR + 4f, 0f, 360f);
            p.ClosePath();
            p.Fill();

            // Outer bright blue rim
            p.fillColor = new Color32(22, 124, 240, 255);
            p.BeginPath();
            p.Arc(c, outerR, 0f, 360f);
            p.ClosePath();
            p.Fill();

            // Rim gloss highlight
            p.strokeColor = new Color32(168, 224, 255, 195);
            p.lineWidth = 4f;
            p.BeginPath();
            p.Arc(c, outerR - 3f, 0f, 360f);
            p.ClosePath();
            p.Stroke();

            // Inner dark base circle
            p.fillColor = new Color32(18, 28, 51, 255);
            p.BeginPath();
            p.Arc(c, innerR, 0f, 360f);
            p.ClosePath();
            p.Fill();

            // Checkered white tiles inside disc
            p.fillColor = new Color32(248, 250, 252, 255);
            float cell = innerR * 0.34f;
            int grid = 6;
            for (int gy = -grid; gy < grid; gy++)
            {
                for (int gx = -grid; gx < grid; gx++)
                {
                    if (((gx + gy) & 1) != 0) continue;
                    float x0 = c.x + gx * cell;
                    float y0 = c.y + gy * cell;
                    float x1 = x0 + cell;
                    float y1 = y0 + cell;
                    Vector2 mid = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
                    if (Vector2.Distance(mid, c) + cell * 0.44f > innerR) continue;
                    p.BeginPath();
                    p.MoveTo(new Vector2(x0, y0));
                    p.LineTo(new Vector2(x1, y0));
                    p.LineTo(new Vector2(x1, y1));
                    p.LineTo(new Vector2(x0, y1));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // Inner bevel ring
            p.strokeColor = new Color32(10, 48, 128, 255);
            p.lineWidth = 5f;
            p.BeginPath();
            p.Arc(c, innerR, 0f, 360f);
            p.ClosePath();
            p.Stroke();
        });
    }

    /// <summary>
    /// Paints integrated subtle confetti specks on the Title Screen (not corner stickers).
    /// </summary>
    public static void AttachConfettiLayer(VisualElement host, int count = 16)
    {
        AttachPaintedLayer(host, "arcade-confetti-layer", ctx =>
        {
            var rect = ctx.visualElement.contentRect;
            if (rect.width < 40f || rect.height < 40f) return;

            var p = ctx.painter2D;
            Color32[] palette =
            {
                new Color32(255, 224, 59, 145),
                new Color32(255, 255, 255, 115),
                new Color32(123, 224, 255, 130)
            };

            for (int i = 0; i < count; i++)
            {
                float fx = ((i * 79 + 13) % 92 + 4) / 100f;
                float fy = ((i * 43 + 11) % 82 + 8) / 100f;
                // Keep center clean around trophy/logo
                if (fx > 0.30f && fx < 0.70f && fy > 0.20f && fy < 0.78f) continue;

                float x = rect.width * fx;
                float y = rect.height * fy;
                float angle = (i * 37) * Mathf.Deg2Rad;
                float w = 16f + (i % 3) * 5f;
                float h = 8f + (i % 2) * 3f;
                Vector2 dx = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * w * 0.5f;
                Vector2 dy = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * h * 0.5f;

                p.fillColor = palette[i % palette.Length];
                p.BeginPath();
                p.MoveTo(new Vector2(x, y) - dx - dy);
                p.LineTo(new Vector2(x, y) + dx - dy);
                p.LineTo(new Vector2(x, y) + dx + dy);
                p.LineTo(new Vector2(x, y) - dx + dy);
                p.ClosePath();
                p.Fill();
            }
        });
    }

    /// <summary>
    /// Paints a crisp checkered circular turntable disc under the transparent kart preview.
    /// </summary>
    public static VisualElement AttachTurntableDisc(VisualElement host, Color rimColor)
    {
        return AttachTurntableDisc(host, () => rimColor);
    }

    public static VisualElement AttachTurntableDisc(VisualElement host, Func<Color> rimColorProvider)
    {
        return AttachPaintedLayer(host, "arcade-turntable-disc", ctx =>
        {
            var rect = ctx.visualElement.contentRect;
            if (rect.width < 20f || rect.height < 10f) return;

            var p = ctx.painter2D;
            float rx = rect.width * 0.47f;
            float ry = rect.height * 0.42f;
            Vector2 c = rect.center;

            // Soft stage shadow
            p.fillColor = new Color(0.02f, 0.08f, 0.25f, 0.42f);
            DrawEllipse(p, c + new Vector2(0f, 8f), rx + 6f, ry + 3f);
            p.Fill();

            // Outer cosmetic rim
            p.fillColor = rimColorProvider != null ? rimColorProvider() : Color.white;
            DrawEllipse(p, c, rx, ry);
            p.Fill();

            // Inner dark royal blue disc
            p.fillColor = new Color32(11, 57, 130, 255);
            DrawEllipse(p, c, rx * 0.91f, ry * 0.80f);
            p.Fill();

            // Radial checker wedges
            p.fillColor = new Color32(248, 250, 252, 240);
            int slices = 12;
            for (int i = 0; i < slices; i += 2)
            {
                float a0 = (i / (float)slices) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)slices) * Mathf.PI * 2f;
                p.BeginPath();
                p.MoveTo(c);
                p.LineTo(c + new Vector2(Mathf.Cos(a0) * rx * 0.89f, Mathf.Sin(a0) * ry * 0.78f));
                p.LineTo(c + new Vector2(Mathf.Cos(a1) * rx * 0.89f, Mathf.Sin(a1) * ry * 0.78f));
                p.ClosePath();
                p.Fill();
            }

            // Center hub
            p.fillColor = new Color32(11, 57, 130, 255);
            DrawEllipse(p, c, rx * 0.30f, ry * 0.26f);
            p.Fill();
        });
    }

    private static void DrawEllipse(Painter2D p, Vector2 center, float rx, float ry)
    {
        const int segs = 32;
        p.BeginPath();
        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            Vector2 pt = center + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
            if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
        }
        p.ClosePath();
    }
}

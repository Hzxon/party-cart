using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight procedural radial speed-lines overlay around the screen periphery.
/// Completely non-blocking (raycastTarget = false) and hides outside active racing.
/// </summary>
[DisallowMultipleComponent]
public sealed class PartyCartSpeedOverlay : MonoBehaviour
{
    private Canvas overlayCanvas;
    private RawImage streakImage;
    private RectTransform streakRect;
    private Texture2D streakTexture;
    private float pulsePhase;

    private void Awake()
    {
        BuildOverlay();
        SetIntensity(0f, Color.white);
    }

    private void BuildOverlay()
    {
        var canvasGo = new GameObject("PartyCart Speed Lines Canvas");
        canvasGo.transform.SetParent(transform, false);

        overlayCanvas = canvasGo.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 5;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var imageGo = new GameObject("Radial Speed Streaks");
        imageGo.transform.SetParent(canvasGo.transform, false);

        streakRect = imageGo.AddComponent<RectTransform>();
        streakRect.anchorMin = Vector2.zero;
        streakRect.anchorMax = Vector2.one;
        streakRect.offsetMin = new Vector2(-140f, -140f);
        streakRect.offsetMax = new Vector2(140f, 140f);

        streakImage = imageGo.AddComponent<RawImage>();
        streakImage.raycastTarget = false;
        streakTexture = GenerateRadialStreakTexture(256);
        streakImage.texture = streakTexture;
        streakImage.color = new Color(1f, 1f, 1f, 0f);
    }

    public void SetIntensity(float intensity01, Color tint)
    {
        if (overlayCanvas == null || streakImage == null) return;

        float clamped = Mathf.Clamp01(intensity01);
        bool visible = clamped > 0.01f;
        if (overlayCanvas.enabled != visible)
            overlayCanvas.enabled = visible;

        if (!visible) return;

        pulsePhase += Time.deltaTime * Mathf.Lerp(18f, 34f, clamped);
        float flicker = 0.86f + 0.14f * Mathf.Sin(pulsePhase);
        float scale = Mathf.Lerp(1.12f, 0.98f, clamped) + 0.025f * Mathf.Cos(pulsePhase * 1.37f);
        float angleJitter = Mathf.Sin(pulsePhase * 0.73f) * (1.2f + clamped * 2.1f);

        streakRect.localScale = new Vector3(scale, scale, 1f);
        streakRect.localRotation = Quaternion.Euler(0f, 0f, angleJitter);

        tint.a = clamped * 0.46f * flicker;
        streakImage.color = tint;
    }

    private static Texture2D GenerateRadialStreakTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PartyCartRadialSpeedLines",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        Color32[] pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;

        // Deterministic angular pattern so streaks look crisp without runtime allocations
        const int spokeCount = 64;
        float[] spokeStrength = new float[spokeCount];
        float[] spokeInner = new float[spokeCount];
        for (int i = 0; i < spokeCount; i++)
        {
            float h1 = Mathf.Abs(Mathf.Sin((i + 1) * 12.9898f) * 43758.5453f) % 1f;
            float h2 = Mathf.Abs(Mathf.Sin((i + 7) * 78.233f) * 24634.6345f) % 1f;
            spokeStrength[i] = h1 > 0.34f ? Mathf.Lerp(0.35f, 1f, h1) : 0f;
            spokeInner[i] = Mathf.Lerp(0.46f, 0.74f, h2);
        }

        for (int y = 0; y < size; y++)
        {
            float dy = (y - half) / half;
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r < 0.42f)
                {
                    pixels[y * size + x] = new Color32(255, 255, 255, 0);
                    continue;
                }

                float angle = Mathf.Atan2(dy, dx);
                if (angle < 0f) angle += Mathf.PI * 2f;
                float sector = angle / (Mathf.PI * 2f) * spokeCount;
                int idx = Mathf.FloorToInt(sector) % spokeCount;
                float frac = sector - Mathf.Floor(sector);

                // Sharp spike profile inside each spoke
                float angularMask = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(frac - 0.5f) * 3.1f), 2.2f);
                float radialFade = Mathf.InverseLerp(spokeInner[idx], 1.15f, r);
                float alpha = spokeStrength[idx] * angularMask * radialFade;

                byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private void OnDestroy()
    {
        if (streakTexture != null)
        {
            Destroy(streakTexture);
            streakTexture = null;
        }
    }
}

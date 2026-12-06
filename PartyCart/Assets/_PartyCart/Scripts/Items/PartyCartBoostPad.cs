using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glowing chevron floor Boost Pad strip (Mario Kart / CTR style) that gives any racer
/// driving over it a burst of Turbo speed without consuming their held item.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public sealed class PartyCartBoostPad : MonoBehaviour
{
    [SerializeField] private float boostDuration = 1.75f;
    [SerializeField] private float padCooldown = 1.0f;

    private static Texture2D sharedPadTexture;
    private static Material sharedPadMaterial;
    private static Mesh sharedPadMesh;
    private static int lastUvUpdateFrame = -1;

    private readonly Dictionary<PartyCartRacerInventory, float> lastTriggerTimes =
        new Dictionary<PartyCartRacerInventory, float>();

    private void Awake()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
        if (box.size.sqrMagnitude < 0.1f)
            box.size = new Vector3(4.6f, 2.2f, 7.2f);
        box.center = new Vector3(0f, 0.8f, 0f);

        EnsureVisual();
    }

    public void EnsureVisual()
    {
        if (transform.Find("BoostPadChevronQuad") != null) return;

        EnsureSharedAssets();

        var quad = new GameObject("BoostPadChevronQuad");
        quad.transform.SetParent(transform, false);
        quad.transform.localPosition = new Vector3(0f, 0.045f, 0f);
        quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        quad.transform.localScale = new Vector3(4.6f, 7.2f, 1f);
        quad.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePadMesh();

        var mr = quad.AddComponent<MeshRenderer>();
        mr.sharedMaterial = sharedPadMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static Mesh GetOrCreatePadMesh()
    {
        if (sharedPadMesh != null) return sharedPadMesh;
        var mesh = new Mesh { name = "PartyCartBoostPadMesh", hideFlags = HideFlags.DontSave };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        sharedPadMesh = mesh;
        return sharedPadMesh;
    }

    public static void StepSharedAnimation()
    {
        if (sharedPadMaterial == null || lastUvUpdateFrame == Time.frameCount) return;
        lastUvUpdateFrame = Time.frameCount;
        float scroll = -Mathf.Repeat(Time.time * 1.85f, 1f);
        if (sharedPadMaterial.HasProperty("_BaseMap"))
            sharedPadMaterial.SetTextureOffset("_BaseMap", new Vector2(0f, scroll));
        else
            sharedPadMaterial.mainTextureOffset = new Vector2(0f, scroll);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!RaceCountdownController.RaceStarted || PartyCartGameOverlay.IsGamePaused) return;
        var inventory = other.GetComponentInParent<PartyCartRacerInventory>();
        if (inventory == null) return;

        if (lastTriggerTimes.TryGetValue(inventory, out float prevTime) && Time.time - prevTime < padCooldown)
            return;

        lastTriggerTimes[inventory] = Time.time;
        inventory.TriggerPadBoost(boostDuration);
    }

    private static void EnsureSharedAssets()
    {
        if (sharedPadTexture == null)
        {
            const int w = 128;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PartyCartBoostPadTex",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            Color32 darkPlate = new Color32(14, 24, 42, 235);
            Color32 sideRail = new Color32(255, 212, 46, 255);
            Color32 cyanEdge = new Color32(56, 224, 255, 255);
            Color32 orangeCore = new Color32(255, 132, 24, 255);
            Color32 whiteHot = new Color32(255, 248, 175, 255);

            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                // Repeat 3 forward-pointing chevrons vertically so UV scrolling flows smoothly
                float v = (y % (h / 3f)) / (h / 3f);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1);
                    if (u < 0.06f || u > 0.94f)
                    {
                        pixels[y * w + x] = sideRail;
                        continue;
                    }

                    float centerDist = Mathf.Abs(u - 0.5f) * 2f; // 0 at center, 1 at edge
                    // Forward arrow shape (^ pointing toward +V)
                    float chevronY = v - (1f - centerDist) * 0.45f;
                    float wrapped = chevronY - Mathf.Floor(chevronY);

                    if (centerDist < 0.86f && wrapped > 0.18f && wrapped < 0.62f)
                    {
                        if (wrapped > 0.30f && wrapped < 0.50f)
                            pixels[y * w + x] = whiteHot;
                        else if (wrapped > 0.24f && wrapped < 0.56f)
                            pixels[y * w + x] = orangeCore;
                        else
                            pixels[y * w + x] = cyanEdge;
                    }
                    else
                    {
                        pixels[y * w + x] = darkPlate;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            sharedPadTexture = tex;
        }

        if (sharedPadMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            var mat = new Material(shader)
            {
                name = "PartyCartBoostPadMat",
                hideFlags = HideFlags.DontSave
            };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", sharedPadTexture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", sharedPadTexture);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            sharedPadMaterial = mat;
        }
    }
}

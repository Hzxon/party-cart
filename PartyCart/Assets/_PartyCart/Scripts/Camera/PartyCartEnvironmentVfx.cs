using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Polishes scene-specific lighting, atmospheric fog, and lightweight camera-anchored
/// parallax speed particles on Map2 (Frost Valley) and Map3 (Medieval Keep) so driving
/// and boosting feel just as vivid and fast as Sakura Forest (Map1).
/// </summary>
[DisallowMultipleComponent]
public sealed class PartyCartEnvironmentVfx : MonoBehaviour
{
    public static PartyCartEnvironmentVfx Instance { get; private set; }

    private Transform cameraTransform;
    private ParticleSystem ambientParticles;
    private ParticleSystemRenderer ambientRenderer;
    private Material ambientMat;
    private Texture2D ambientTex;
    private Rigidbody playerBody;
    private bool isWinter;
    private bool isMedieval;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ConfigureForActiveScene();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (ambientMat != null) Destroy(ambientMat);
        if (ambientTex != null) Destroy(ambientTex);
    }

    public void BindCameraAndPlayer(Camera cam, Rigidbody body)
    {
        cameraTransform = cam != null ? cam.transform : null;
        playerBody = body;
    }

    private void ConfigureForActiveScene()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        isWinter = string.Equals(sceneName, "Map2", System.StringComparison.OrdinalIgnoreCase);
        isMedieval = string.Equals(sceneName, "Map3", System.StringComparison.OrdinalIgnoreCase);
        if (!isWinter && !isMedieval)
        {
            enabled = false;
            return;
        }

        var cam = Camera.main ?? FindAnyObjectByType<Camera>();
        if (cam != null) cameraTransform = cam.transform;
        var driver = FindAnyObjectByType<FungsiGerak>();
        if (driver != null) playerBody = driver.GetComponent<Rigidbody>();

        PolishLightingAndFog();
        BuildAmbientSpeedParticles();
    }

    private void PolishLightingAndFog()
    {
        var sun = FindDirectionalLight();
        if (isWinter)
        {
            if (sun != null)
            {
                sun.color = new Color(0.92f, 0.96f, 1.0f, 1f);
                sun.intensity = Mathf.Max(sun.intensity, 1.55f);
            }
            RenderSettings.ambientIntensity = Mathf.Max(RenderSettings.ambientIntensity, 1.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.87f, 0.97f, 1f);
            RenderSettings.fogDensity = 0.0017f;
        }
        else if (isMedieval)
        {
            if (sun != null)
            {
                sun.color = new Color(1.0f, 0.96f, 0.86f, 1f);
                sun.intensity = Mathf.Max(sun.intensity, 1.5f);
            }
            RenderSettings.ambientIntensity = Mathf.Max(RenderSettings.ambientIntensity, 1.15f);
        }
    }

    private static Light FindDirectionalLight()
    {
        if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            return RenderSettings.sun;

        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (l != null && l.type == LightType.Directional) return l;
        }
        return null;
    }

    private void BuildAmbientSpeedParticles()
    {
        ambientTex = isWinter ? CreateSnowflakeTexture(64) : CreateLeafTexture(64);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Sprites/Default");
        if (shader == null) return;

        ambientMat = new Material(shader)
        {
            name = isWinter ? "WinterSnowParticlesMat" : "MedievalLeavesParticlesMat",
            hideFlags = HideFlags.DontSave
        };
        if (ambientMat.HasProperty("_BaseMap")) ambientMat.SetTexture("_BaseMap", ambientTex);
        if (ambientMat.HasProperty("_MainTex")) ambientMat.SetTexture("_MainTex", ambientTex);
        if (ambientMat.HasProperty("_BaseColor")) ambientMat.SetColor("_BaseColor", Color.white);
        if (ambientMat.HasProperty("_Surface")) ambientMat.SetFloat("_Surface", 1f);
        if (ambientMat.HasProperty("_SrcBlend")) ambientMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (ambientMat.HasProperty("_DstBlend")) ambientMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (ambientMat.HasProperty("_ZWrite")) ambientMat.SetFloat("_ZWrite", 0f);
        ambientMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        ambientMat.renderQueue = 3000;

        var go = new GameObject(isWinter ? "Winter Falling Snow VFX" : "Medieval Falling Leaves VFX");
        go.transform.SetParent(transform, false);
        ambientParticles = go.AddComponent<ParticleSystem>();
        ambientParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ambientParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        if (isWinter)
        {
            main.maxParticles = 185;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.08f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 1.0f, 1.0f, 0.95f),
                new Color(0.84f, 0.94f, 1.0f, 0.72f));
        }
        else
        {
            main.maxParticles = 130;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.0f, 5.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.52f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.1f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.05f;

            var leafGrad = new Gradient();
            leafGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.95f, 0.72f, 0.18f), 0.00f), // Golden Oak
                    new GradientColorKey(new Color(0.88f, 0.44f, 0.14f), 0.34f), // Autumn Amber
                    new GradientColorKey(new Color(0.76f, 0.22f, 0.16f), 0.68f), // Crimson Russet
                    new GradientColorKey(new Color(0.56f, 0.70f, 0.24f), 1.00f)  // Sunlit Woodland Green
                },
                new[] { new GradientAlphaKey(0.96f, 0f), new GradientAlphaKey(0.96f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(leafGrad) { mode = ParticleSystemGradientMode.RandomColor };
        }

        var emission = ambientParticles.emission;
        emission.rateOverTime = isWinter ? 76f : 44f;

        var shape = ambientParticles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = isWinter ? new Vector3(34f, 7f, 34f) : new Vector3(32f, 6.5f, 32f);

        var vel = ambientParticles.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = isWinter ? new ParticleSystem.MinMaxCurve(-2.4f, -0.8f) : new ParticleSystem.MinMaxCurve(0.6f, 2.0f);
        vel.y = isWinter ? new ParticleSystem.MinMaxCurve(-4.0f, -2.4f) : new ParticleSystem.MinMaxCurve(-2.5f, -1.4f);
        vel.z = isWinter ? new ParticleSystem.MinMaxCurve(-1.4f, 0.4f) : new ParticleSystem.MinMaxCurve(-0.8f, 1.1f);

        var noise = ambientParticles.noise;
        noise.enabled = true;
        noise.separateAxes = false;
        noise.strength = isWinter ? 1.15f : 1.75f;
        noise.frequency = isWinter ? 0.48f : 0.36f;
        noise.scrollSpeed = isWinter ? 0.45f : 0.32f;
        noise.quality = ParticleSystemNoiseQuality.Medium;

        var rot = ambientParticles.rotationOverLifetime;
        rot.enabled = true;
        if (isWinter)
        {
            rot.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
        }
        else
        {
            rot.separateAxes = true;
            rot.x = new ParticleSystem.MinMaxCurve(-2.6f, 2.6f);
            rot.y = new ParticleSystem.MinMaxCurve(-2.8f, 2.8f);
            rot.z = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
        }

        var col = ambientParticles.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.14f), new GradientAlphaKey(1f, 0.80f), new GradientAlphaKey(0f, 1f) }
        );
        col.color = grad;

        ambientRenderer = ambientParticles.GetComponent<ParticleSystemRenderer>();
        ambientRenderer.sharedMaterial = ambientMat;
        ambientRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        ambientRenderer.shadowCastingMode = ShadowCastingMode.Off;
        ambientRenderer.receiveShadows = false;
        ambientRenderer.lightProbeUsage = LightProbeUsage.Off;

        ambientParticles.Play();
    }

    private void LateUpdate()
    {
        if (ambientParticles == null || cameraTransform == null) return;
        // Anchor emission canopy above and ahead of camera so snow/leaves fall naturally across the entire viewport.
        float forwardLead = isWinter ? 16f : 15f;
        float heightAbove = isWinter ? 8.5f : 7.5f;
        if (playerBody != null)
        {
            float speed = playerBody.linearVelocity.magnitude;
            forwardLead += Mathf.Clamp(speed * 0.25f, 0f, 9f);
        }
        ambientParticles.transform.position = cameraTransform.position + cameraTransform.forward * forwardLead + Vector3.up * heightAbove;
    }

    private static Texture2D CreateSnowflakeTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PartyCartSnowflakeTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        float half = (size - 1) * 0.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx);

                // Soft snowy core + subtle 6-point ice crystal star
                float softGlow = Mathf.Clamp01(1f - r);
                softGlow = softGlow * softGlow;

                float spoke = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 3f)), 10f) * Mathf.Clamp01(1f - r / 0.92f);
                float core = Mathf.Clamp01(1f - r / 0.48f);
                float a = Mathf.Clamp01(softGlow * 0.65f + spoke * 0.55f + core * 0.45f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }

    private static Texture2D CreateLeafTexture(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PartyCartFallingLeafTex",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size; // 0 = stem bottom, 1 = leaf tip
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float cx = u - 0.5f;

                // Leaf blade from v=0.18 to v=0.95 with tapered organic width
                float t = Mathf.Clamp01((v - 0.18f) / 0.77f);
                float maxHalfW = Mathf.Sin(Mathf.Pow(t, 0.78f) * Mathf.PI) * 0.34f;
                // Slight natural curve along center spine
                float spineX = Mathf.Sin(t * Mathf.PI) * 0.03f;
                float distFromSpine = Mathf.Abs(cx - spineX);

                float bladeAlpha = (v >= 0.18f && v <= 0.95f)
                    ? Mathf.Clamp01((maxHalfW - distFromSpine) / 0.035f)
                    : 0f;

                // Thin stem from v=0.05 to v=0.22
                float stemAlpha = (v >= 0.05f && v <= 0.22f)
                    ? Mathf.Clamp01((0.028f - Mathf.Abs(cx)) / 0.015f)
                    : 0f;

                float alpha = Mathf.Max(bladeAlpha, stemAlpha);
                if (alpha <= 0.01f)
                {
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                // Subtle leaf shading: slightly brighter highlight on one side, darker central vein
                float vein = Mathf.Clamp01(1f - distFromSpine / 0.025f) * 0.16f;
                float sideShade = cx > spineX ? 1.0f : 0.86f;
                float lum = Mathf.Clamp01(sideShade - vein);
                byte cVal = (byte)Mathf.RoundToInt(lum * 255f);
                pixels[y * size + x] = new Color32(cVal, cVal, cVal, (byte)Mathf.RoundToInt(alpha * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return tex;
    }
}

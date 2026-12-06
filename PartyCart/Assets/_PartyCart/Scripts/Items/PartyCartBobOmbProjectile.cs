using System.Collections;
using CartoonFX;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Thrown 3D Homing Rocket projectile (preserving PartyCartBobOmbProjectile API) with sleek custom
/// procedural missile meshes, Vefects Fire Trail, thruster sparks, ground telegraph ring,
/// hover-skimming track pursuit toward opponents ahead (90% hit, 10% chase-then-miss),
/// and layered Cartoon FX Remaster explosion + proximity feedback.
/// </summary>
public sealed class PartyCartBobOmbProjectile : MonoBehaviour
{
    public const float FuseSeconds = 2.65f;
    public const float BlastRadius = 5.4f;
    public const float TriggerRadius = 2.65f;
    public const float OwnerGraceSeconds = 0.28f;

    private const float RocketRadius = 0.28f;
    private const float HoverHeight = 0.95f;
    private const float MinRocketSpeed = 46f;
    private const float MissTriggerDist = 17.5f;
    private const float MissLateralOffset = 7.2f;
    private const int TelegraphSegments = 36;

    private PartyCartRacerInventory owner;
    private RaceProgressTracker ownerTracker;
    private RaceProgressTracker lockedTarget;
    private Vector3 velocity;
    private float targetSpeed;
    private float elapsed;
    private bool detonated;
    private bool willMiss;
    private float missSide;
    private bool missPassedTarget;
    private float postMissTimer;

    private Transform visualRoot;
    private Transform spinPivot;
    private GameObject fireTrailInstance;
    private ParticleSystem fuseSparks;
    private ParticleSystem bounceDust;
    private Transform dropShadow;
    private LineRenderer telegraphRing;

    private Material pulseMaterial;
    private Material shadowMaterial;
    private Material telegraphMaterial;
    private Color baseBombColor = new Color(0.86f, 0.16f, 0.14f);

    private static readonly System.Collections.Generic.List<PartyCartBobOmbProjectile> activeRockets =
        new System.Collections.Generic.List<PartyCartBobOmbProjectile>();
    public static System.Collections.Generic.IReadOnlyList<PartyCartBobOmbProjectile> ActiveRockets => activeRockets;

    public PartyCartRacerInventory Owner => owner;
    public RaceProgressTracker LockedTarget => lockedTarget;
    public Vector3 Velocity => velocity;
    public bool IsActiveThreat => !detonated;

    private static GameObject cachedMainPrefab;
    private static GameObject cachedCorePrefab;
    private static GameObject cachedBoomTextPrefab;
    private static GameObject cachedFallbackFirePrefab;
    private static Material cachedSparkMat;
    private static bool explosionAssetsLoaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetExplosionAssetCache()
    {
        cachedMainPrefab = null;
        cachedCorePrefab = null;
        cachedBoomTextPrefab = null;
        cachedFallbackFirePrefab = null;
        cachedSparkMat = null;
        explosionAssetsLoaded = false;
        sharedBodyMat = null;
        sharedCapMat = null;
        sharedFinMat = null;
        sharedDropShadowMesh = null;
        sharedRocketBodyMesh = null;
        sharedRocketNoseMesh = null;
        sharedRocketFinsMesh = null;
        activeRockets.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureExplosionAssetsCached()
    {
        if (explosionAssetsLoaded) return;
        explosionAssetsLoaded = true;
        cachedMainPrefab = Resources.Load<GameObject>("PartyCart/VFX/CFXR_Bomb_Explosion_Main");
        cachedCorePrefab = Resources.Load<GameObject>("PartyCart/VFX/CFXR_Bomb_Explosion_Core");
        cachedBoomTextPrefab = Resources.Load<GameObject>("PartyCart/VFX/CFXR_Bomb_BoomText");
        cachedFallbackFirePrefab = cachedMainPrefab == null && cachedCorePrefab == null
            ? Resources.Load<GameObject>("PartyCart/CFXR_Fire")
            : null;
        cachedSparkMat = Resources.Load<Material>("PartyCart/DriftSpark");
    }

    private static readonly RaycastHit[] GroundHits = new RaycastHit[12];
    private static readonly Collider[] HitColliders = new Collider[32];
    private static GameObject cachedFireTrailPrefab;
    private static Material sharedBodyMat;
    private static Material sharedCapMat;
    private static Material sharedFinMat;
    private static Mesh sharedDropShadowMesh;
    private static Mesh sharedRocketBodyMesh;
    private static Mesh sharedRocketNoseMesh;
    private static Mesh sharedRocketFinsMesh;

    public bool HasTelegraphRing => telegraphRing != null;
    public bool HasFuseSparks => fuseSparks != null;
    public bool HasDropShadow => dropShadow != null;

    public static PartyCartBobOmbProjectile Throw(PartyCartRacerInventory thrower, Vector3 origin, Quaternion rotation, Vector3 inheritedVelocity)
    {
        var go = new GameObject("PartyCart Homing Rocket Projectile");
        Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

        Vector3 spawnPos = origin + forward * 2.5f + Vector3.up * HoverHeight;
        go.transform.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(forward, Vector3.up));

        var rocket = go.AddComponent<PartyCartBobOmbProjectile>();
        rocket.owner = thrower;
        rocket.ownerTracker = thrower != null ? thrower.GetComponent<RaceProgressTracker>() : null;
        float forwardSpeed = Mathf.Max(0f, Vector3.Dot(inheritedVelocity, forward));
        rocket.targetSpeed = Mathf.Max(forwardSpeed + 24f, MinRocketSpeed);
        rocket.velocity = forward * rocket.targetSpeed;
        rocket.willMiss = Random.value < 0.10f; // 90% accurate chase hit, 10% chase-then-miss
        rocket.missSide = Random.value < 0.5f ? -1f : 1f;
        rocket.lockedTarget = rocket.FindTargetAhead(spawnPos, forward);
        rocket.BuildVisual();
        activeRockets.Add(rocket);
        return rocket;
    }

    private void BuildVisual()
    {
        EnsureSharedMaterials();

        visualRoot = new GameObject("RocketVisual").transform;
        visualRoot.SetParent(transform, false);

        spinPivot = new GameObject("RocketSpinPivot").transform;
        spinPivot.SetParent(visualRoot, false);

        pulseMaterial = new Material(sharedBodyMat);

        CreateRocketPart("RocketBody", GetOrCreateRocketBodyMesh(), pulseMaterial, spinPivot);
        CreateRocketPart("RocketNose", GetOrCreateRocketNoseMesh(), sharedCapMat, spinPivot);
        CreateRocketPart("RocketFins", GetOrCreateRocketFinsMesh(), sharedFinMat, spinPivot);

        BuildFuseSparks();
        if (fuseSparks != null)
        {
            fuseSparks.transform.localPosition = new Vector3(0f, 0f, -0.88f);
            fuseSparks.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
        BuildBounceDust();
        BuildGroundTelegraph();

        // Attach retuned Vefects Fire Trail (VFX_Trail_Fire) to rear thruster nozzle
        if (cachedFireTrailPrefab == null)
        {
            cachedFireTrailPrefab = Resources.Load<GameObject>("PartyCart/VFX_Trail_Fire");
        }

        if (cachedFireTrailPrefab != null)
        {
            fireTrailInstance = Instantiate(cachedFireTrailPrefab, transform, false);
            fireTrailInstance.name = "VFX_Trail_Fire";
            fireTrailInstance.transform.localPosition = new Vector3(0f, 0f, -0.78f);
            fireTrailInstance.transform.localRotation = Quaternion.identity;
            fireTrailInstance.transform.localScale = Vector3.one * 0.92f;

            foreach (var src in fireTrailInstance.GetComponentsInChildren<AudioSource>(true))
            {
                src.volume = 0.36f;
                src.spatialBlend = 0.85f;
                src.minDistance = 3f;
                src.maxDistance = 28f;
                if (src.GetComponent<PartyCartAudioBus>() == null)
                {
                    var bus = src.gameObject.AddComponent<PartyCartAudioBus>();
                    bus.SetChannel(PartyCartAudioBus.Channel.Effects);
                }
            }

            foreach (var ps in fireTrailInstance.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Play(true);
            }
        }
    }

    private static void CreateRocketPart(string partName, Mesh mesh, Material mat, Transform parent)
    {
        var part = new GameObject(partName);
        part.transform.SetParent(parent, false);
        var mf = part.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = part.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    private static Mesh GetOrCreateRocketBodyMesh()
    {
        if (sharedRocketBodyMesh != null) return sharedRocketBodyMesh;
        float[] zSlices = { -0.76f, -0.58f, -0.25f, 0.10f, 0.28f };
        float[] radii = { 0.17f, 0.24f, 0.27f, 0.24f, 0.20f };
        sharedRocketBodyMesh = BuildLatheMesh("RocketBodyMesh", zSlices, radii, 16, true, false);
        return sharedRocketBodyMesh;
    }

    private static Mesh GetOrCreateRocketNoseMesh()
    {
        if (sharedRocketNoseMesh != null) return sharedRocketNoseMesh;
        float[] zSlices = { 0.28f, 0.48f, 0.68f, 0.86f, 0.96f };
        float[] radii = { 0.205f, 0.17f, 0.11f, 0.045f, 0.004f };
        sharedRocketNoseMesh = BuildLatheMesh("RocketNoseMesh", zSlices, radii, 16, false, true);
        return sharedRocketNoseMesh;
    }

    private static Mesh GetOrCreateRocketFinsMesh()
    {
        if (sharedRocketFinsMesh != null) return sharedRocketFinsMesh;
        var verts = new System.Collections.Generic.List<Vector3>();
        var norms = new System.Collections.Generic.List<Vector3>();
        var tris = new System.Collections.Generic.List<int>();

        // 4 diagonal X-fins at tail
        float[] anglesDeg = { 45f, 135f, 225f, 315f };
        for (int f = 0; f < anglesDeg.Length; f++)
        {
            Quaternion rot = Quaternion.Euler(0f, 0f, anglesDeg[f]);
            float halfT = 0.022f;
            Vector3 p0 = rot * new Vector3(0.18f, 0f, -0.26f); // root front
            Vector3 p1 = rot * new Vector3(0.45f, 0f, -0.66f); // tip back
            Vector3 p2 = rot * new Vector3(0.45f, 0f, -0.82f); // tip rear
            Vector3 p3 = rot * new Vector3(0.16f, 0f, -0.78f); // root rear
            Vector3 up = rot * new Vector3(0f, halfT, 0f);
            AddQuad(verts, norms, tris, p0 + up, p1 + up, p2 + up, p3 + up);
            AddQuad(verts, norms, tris, p3 - up, p2 - up, p1 - up, p0 - up);
            AddQuad(verts, norms, tris, p0 - up, p1 - up, p1 + up, p0 + up);
            AddQuad(verts, norms, tris, p1 - up, p2 - up, p2 + up, p1 + up);
            AddQuad(verts, norms, tris, p2 - up, p3 - up, p3 + up, p2 + up);
        }

        // Tail nozzle collar
        float[] nozzleZ = { -0.88f, -0.76f };
        float[] nozzleR = { 0.21f, 0.18f };
        var collar = BuildLatheMesh("NozzleTmp", nozzleZ, nozzleR, 14, true, true);
        int baseIdx = verts.Count;
        verts.AddRange(collar.vertices);
        norms.AddRange(collar.normals);
        int[] collarTris = collar.triangles;
        for (int i = 0; i < collarTris.Length; i++) tris.Add(baseIdx + collarTris[i]);
        DestroyImmediate(collar);

        var mesh = new Mesh { name = "RocketFinsMesh" };
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        sharedRocketFinsMesh = mesh;
        return sharedRocketFinsMesh;
    }

    private static void AddQuad(
        System.Collections.Generic.List<Vector3> verts,
        System.Collections.Generic.List<Vector3> norms,
        System.Collections.Generic.List<int> tris,
        Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 n = Vector3.Cross(b - a, c - a).normalized;
        int idx = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
        tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
        tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
    }

    private static Mesh BuildLatheMesh(string meshName, float[] zSlices, float[] radii, int radialSegs, bool capStart, bool capEnd)
    {
        int rings = zSlices.Length;
        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();

        for (int r = 0; r < rings; r++)
        {
            float v = r / (float)(rings - 1);
            for (int s = 0; s <= radialSegs; s++)
            {
                float u = s / (float)radialSegs;
                float rad = u * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(rad) * radii[r], Mathf.Sin(rad) * radii[r], zSlices[r]));
                uvs.Add(new Vector2(u, v));
            }
        }

        int stride = radialSegs + 1;
        for (int r = 0; r < rings - 1; r++)
        {
            for (int s = 0; s < radialSegs; s++)
            {
                int i0 = r * stride + s;
                int i1 = i0 + 1;
                int i2 = (r + 1) * stride + s;
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i1); tris.Add(i2);
                tris.Add(i1); tris.Add(i3); tris.Add(i2);
            }
        }

        if (capStart)
        {
            int center = verts.Count;
            verts.Add(new Vector3(0f, 0f, zSlices[0]));
            uvs.Add(new Vector2(0.5f, 0f));
            for (int s = 0; s < radialSegs; s++)
            {
                tris.Add(center); tris.Add(s + 1); tris.Add(s);
            }
        }

        if (capEnd)
        {
            int center = verts.Count;
            int lastRingStart = (rings - 1) * stride;
            verts.Add(new Vector3(0f, 0f, zSlices[rings - 1]));
            uvs.Add(new Vector2(0.5f, 1f));
            for (int s = 0; s < radialSegs; s++)
            {
                tris.Add(center); tris.Add(lastRingStart + s); tris.Add(lastRingStart + s + 1);
            }
        }

        var mesh = new Mesh { name = meshName };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void BuildFuseSparks()
    {
        var sparkMat = Resources.Load<Material>("PartyCart/DriftSpark");
        if (sparkMat == null) return;

        var go = new GameObject("Fuse Sparks");
        go.transform.SetParent(spinPivot, false);
        go.transform.localPosition = new Vector3(0f, 0.54f, -0.05f);
        go.transform.localRotation = Quaternion.Euler(-75f, 0f, 0f);

        fuseSparks = go.AddComponent<ParticleSystem>();
        fuseSparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = fuseSparks.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.14f);
        main.gravityModifier = 0.8f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(2.4f, 1.9f, 0.45f, 1f),
            new Color(2.2f, 0.75f, 0.15f, 1f));
        main.maxParticles = 32;

        var emission = fuseSparks.emission;
        emission.rateOverTime = 42f;

        var shape = fuseSparks.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.04f;

        var size = fuseSparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var col = fuseSparks.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.95f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var r = fuseSparks.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = sparkMat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.06f;
        r.lengthScale = 1.8f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        fuseSparks.Play();
    }

    private void BuildBounceDust()
    {
        Material smokeMat = LoadCfxrSmokeMaterial() ?? Resources.Load<Material>("PartyCart/DriftSmoke");
        if (smokeMat == null) return;

        var go = new GameObject("Bounce Dust");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;

        bounceDust = go.AddComponent<ParticleSystem>();
        bounceDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = bounceDust.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.7f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.92f, 0.90f, 0.85f, 0.72f);
        main.maxParticles = 24;

        var emission = bounceDust.emission;
        emission.rateOverTime = 0f;

        var shape = bounceDust.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.32f;
        shape.rotation = new Vector3(90f, 0f, 0f);

        var texSheet = bounceDust.textureSheetAnimation;
        texSheet.enabled = true;
        texSheet.numTilesX = 2;
        texSheet.numTilesY = 2;
        texSheet.animation = ParticleSystemAnimationType.WholeSheet;
        texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);

        var size = bounceDust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.65f, 1f, 1.65f));

        var col = bounceDust.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 1f) },
            new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var r = bounceDust.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = smokeMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private void BuildGroundTelegraph()
    {
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Sprites/Default");
        if (unlitShader == null) return;

        // Custom soft radial disc mesh for drop shadow (zero Unity primitives)
        var shadowGo = new GameObject("BobOmb Drop Shadow");
        shadowGo.transform.SetParent(transform, false);
        shadowGo.transform.localScale = new Vector3(1.1f, 1f, 1.1f);

        var shadowFilter = shadowGo.AddComponent<MeshFilter>();
        shadowFilter.sharedMesh = GetOrCreateDropShadowMesh();

        shadowMaterial = new Material(unlitShader) { name = "BobOmb Drop Shadow Runtime" };
        ConfigureTransparentUnlit(shadowMaterial, new Color(0.03f, 0.05f, 0.08f, 0.62f), false);
        var puffTex = Resources.Load<Texture2D>("PartyCart/DriftPuff");
        if (puffTex != null && shadowMaterial.HasProperty("_BaseMap"))
        {
            shadowMaterial.SetTexture("_BaseMap", puffTex);
        }
        var shadowRenderer = shadowGo.AddComponent<MeshRenderer>();
        shadowRenderer.sharedMaterial = shadowMaterial;
        shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        shadowRenderer.receiveShadows = false;
        dropShadow = shadowGo.transform;

        // Ground blast telegraph ring
        var ringGo = new GameObject("BobOmb Telegraph Ring");
        ringGo.transform.SetParent(transform, false);
        telegraphRing = ringGo.AddComponent<LineRenderer>();
        telegraphRing.useWorldSpace = true;
        telegraphRing.loop = true;
        telegraphRing.positionCount = TelegraphSegments;
        telegraphRing.widthMultiplier = 0.22f;
        telegraphRing.numCornerVertices = 2;
        telegraphRing.shadowCastingMode = ShadowCastingMode.Off;
        telegraphRing.receiveShadows = false;
        telegraphRing.sortingOrder = 6;

        telegraphMaterial = new Material(unlitShader) { name = "BobOmb Telegraph Runtime" };
        ConfigureTransparentUnlit(telegraphMaterial, new Color(1.8f, 0.35f, 0.12f, 0.72f), true);
        telegraphRing.sharedMaterial = telegraphMaterial;

        UpdateGroundTelegraph(0f);
    }

    private static void ConfigureTransparentUnlit(Material mat, Color color, bool additive)
    {
        if (mat == null) return;
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
    }

    private static Mesh GetOrCreateDropShadowMesh()
    {
        if (sharedDropShadowMesh != null) return sharedDropShadowMesh;

        const int segments = 24;
        var mesh = new Mesh { name = "BobOmb Drop Shadow Disc" };
        var verts = new Vector3[segments + 1];
        var normals = new Vector3[segments + 1];
        var uvs = new Vector2[segments + 1];
        var tris = new int[segments * 3];

        verts[0] = Vector3.zero;
        normals[0] = Vector3.up;
        uvs[0] = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            verts[i + 1] = new Vector3(cos * 0.55f, 0f, sin * 0.55f);
            normals[i + 1] = Vector3.up;
            uvs[i + 1] = new Vector2(0.5f + cos * 0.48f, 0.5f + sin * 0.48f);

            int next = (i + 1) % segments + 1;
            tris[i * 3] = 0;
            tris[i * 3 + 1] = next;
            tris[i * 3 + 2] = i + 1;
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        sharedDropShadowMesh = mesh;
        return sharedDropShadowMesh;
    }

    private static void EnsureSharedMaterials()
    {
        if (sharedBodyMat != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        sharedBodyMat = new Material(lit) { name = "Rocket Body Runtime" };
        SetLitColor(sharedBodyMat, new Color(0.86f, 0.16f, 0.14f), 0.45f, 0.72f);

        sharedCapMat = new Material(lit) { name = "Rocket Nose Runtime" };
        SetLitColor(sharedCapMat, new Color(0.98f, 0.84f, 0.30f), 0.6f, 0.78f);

        sharedFinMat = new Material(lit) { name = "Rocket Fins Runtime" };
        SetLitColor(sharedFinMat, new Color(0.14f, 0.17f, 0.22f), 0.75f, 0.65f);
    }

    private static void SetLitColor(Material mat, Color color, float metallic, float smoothness)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
    }

    private void Update()
    {
        if (detonated || PartyCartGameOverlay.IsGamePaused) return;

        float dt = Time.deltaTime;
        elapsed += dt;
        float urgency = Mathf.Clamp01(elapsed / FuseSeconds);
        float pulseWave = 0.5f + 0.5f * Mathf.Sin(elapsed * Mathf.Lerp(14f, 38f, urgency));

        // 1. HDR lock-on pulse & subtle thruster breath
        if (visualRoot != null)
        {
            float throb = 1f + pulseWave * Mathf.Lerp(0.03f, 0.10f, urgency);
            visualRoot.localScale = new Vector3(throb, throb, 1f + pulseWave * 0.05f);
        }

        if (pulseMaterial != null)
        {
            Color warnColor = new Color(1.0f, 0.42f, 0.14f);
            Color current = Color.Lerp(baseBombColor, warnColor, pulseWave * Mathf.Lerp(0.32f, 0.95f, urgency));
            if (pulseMaterial.HasProperty("_BaseColor")) pulseMaterial.SetColor("_BaseColor", current);
            if (pulseMaterial.HasProperty("_Color")) pulseMaterial.SetColor("_Color", current);
            if (pulseMaterial.HasProperty("_EmissionColor"))
            {
                pulseMaterial.EnableKeyword("_EMISSION");
                Color hdrGlow = new Color(2.6f, 0.52f, 0.10f) * (pulseWave * Mathf.Lerp(0.45f, 1.45f, urgency));
                pulseMaterial.SetColor("_EmissionColor", hdrGlow);
            }
        }

        // 2. Homing guidance toward racer ahead (90% hit, 10% chase-then-miss wide)
        ApplyHomingGuidance(dt);

        // 3. Hover-skimming flight over road surface
        Vector3 prevPos = transform.position;
        Vector3 nextPos = prevPos + velocity * dt;

        int hits = Physics.RaycastNonAlloc(nextPos + Vector3.up * 3.0f, Vector3.down, GroundHits, 14f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        float desiredY = nextPos.y;
        bool foundGround = false;
        for (int i = 0; i < hits; i++)
        {
            var hit = GroundHits[i];
            if (hit.collider == null || hit.collider.GetComponentInParent<RaceProgressTracker>() != null) continue;
            if (hit.normal.y > 0.45f && hit.distance < bestDist)
            {
                bestDist = hit.distance;
                desiredY = hit.point.y + HoverHeight;
                foundGround = true;
            }
        }

        if (foundGround)
        {
            nextPos.y = Mathf.Lerp(nextPos.y, desiredY, Mathf.Clamp01(dt * 14f));
        }

        transform.position = nextPos;
        if (velocity.sqrMagnitude > 0.25f)
        {
            transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        }

        // 4. Sleek aerodynamic missile roll around forward nose axis
        if (spinPivot != null)
        {
            spinPivot.Rotate(Vector3.forward, 480f * dt, Space.Self);
        }

        UpdateGroundTelegraph(urgency);

        // 5. Miss completion check after streaking cleanly past locked target
        if (willMiss && lockedTarget != null && !lockedTarget.HasFinished)
        {
            Vector3 flatFwd = Vector3.ProjectOnPlane(velocity, Vector3.up).normalized;
            Vector3 toTarget = Vector3.ProjectOnPlane(lockedTarget.transform.position - nextPos, Vector3.up);
            if (!missPassedTarget && Vector3.Dot(flatFwd, toTarget) < -0.15f && toTarget.magnitude > BlastRadius + 2.0f)
            {
                missPassedTarget = true;
            }
            if (missPassedTarget)
            {
                postMissTimer += dt;
                if (postMissTimer >= 0.28f)
                {
                    Detonate();
                    return;
                }
            }
        }

        // 6. Direct racer proximity trigger
        if (HasHitAnyRacer(nextPos))
        {
            Detonate();
            return;
        }

        if (elapsed >= FuseSeconds)
        {
            Detonate();
        }
    }

    private void EmitBounceDust(Vector3 worldPoint)
    {
        if (bounceDust == null) return;
        bounceDust.transform.position = worldPoint;
        bounceDust.Emit(8);
    }

    private void UpdateGroundTelegraph(float urgency)
    {
        Vector3 groundPos = transform.position - Vector3.up * RocketRadius;
        Vector3 groundNormal = Vector3.up;
        float heightAboveGround = 0f;

        int hits = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.4f, Vector3.down, GroundHits, 14f, ~0, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        for (int i = 0; i < hits; i++)
        {
            var hit = GroundHits[i];
            if (hit.collider == null || hit.collider.GetComponentInParent<RaceProgressTracker>() != null) continue;
            if (hit.normal.y > 0.45f && hit.distance < bestDist)
            {
                bestDist = hit.distance;
                groundPos = hit.point;
                groundNormal = hit.normal;
                heightAboveGround = Mathf.Max(0f, transform.position.y - hit.point.y - RocketRadius);
            }
        }

        if (dropShadow != null)
        {
            dropShadow.position = groundPos + groundNormal * 0.025f;
            dropShadow.rotation = Quaternion.FromToRotation(Vector3.up, groundNormal);
            float shadowScale = Mathf.Lerp(1.05f, 0.55f, Mathf.Clamp01(heightAboveGround / 3.5f));
            dropShadow.localScale = new Vector3(shadowScale, 0.01f, shadowScale);
        }

        if (telegraphRing != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * Mathf.Lerp(9f, 26f, urgency));
            float radius = Mathf.Lerp(TriggerRadius, BlastRadius, 0.35f + 0.65f * urgency) + pulse * 0.25f;
            Color ringColor = Color.Lerp(new Color(1.4f, 0.55f, 0.12f, 0.52f), new Color(2.4f, 0.22f, 0.08f, 0.88f), urgency);
            telegraphRing.startColor = ringColor;
            telegraphRing.endColor = ringColor;
            telegraphRing.widthMultiplier = Mathf.Lerp(0.16f, 0.30f, urgency);

            Quaternion basis = Quaternion.FromToRotation(Vector3.up, groundNormal);
            Vector3 center = groundPos + groundNormal * 0.05f;
            for (int i = 0; i < TelegraphSegments; i++)
            {
                float angle = (i / (float)TelegraphSegments) * Mathf.PI * 2f;
                Vector3 localOffset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                telegraphRing.SetPosition(i, center + basis * localOffset);
            }
        }
    }

    private RaceProgressTracker FindTargetAhead(Vector3 fromPos, Vector3 flatForward)
    {
        if (RaceManager.Instance == null) return null;

        float ownerProgress = ownerTracker != null ? ownerTracker.GetProgress() : -9999f;
        RaceProgressTracker bestAheadByProgress = null;
        float bestProgressScore = float.MaxValue;

        RaceProgressTracker bestInFrontCone = null;
        float bestConeScore = float.MaxValue;

        var racers = RaceManager.Instance.Racers;
        for (int i = 0; i < racers.Count; i++)
        {
            var r = racers[i];
            if (r == null || r.HasFinished) continue;
            if (owner != null && r.gameObject == owner.gameObject) continue;

            Vector3 toTarget = Vector3.ProjectOnPlane(r.transform.position - fromPos, Vector3.up);
            float dist = toTarget.magnitude;
            if (dist < 0.5f || dist > 90f) continue;

            float dot = Vector3.Dot(flatForward, toTarget / dist);
            float score = dist - dot * 12f;

            if (ownerTracker != null && r.GetProgress() > ownerProgress - 0.04f && dot > -0.25f)
            {
                if (score < bestProgressScore)
                {
                    bestProgressScore = score;
                    bestAheadByProgress = r;
                }
            }
            else if (dot > 0.35f && dist <= 70f && score < bestConeScore)
            {
                bestConeScore = score;
                bestInFrontCone = r;
            }
        }

        return bestAheadByProgress != null ? bestAheadByProgress : bestInFrontCone;
    }

    private void ApplyHomingGuidance(float dt)
    {
        if (RaceManager.Instance == null || missPassedTarget) return;

        Vector3 flatVel = Vector3.ProjectOnPlane(velocity, Vector3.up);
        float flatSpeed = flatVel.magnitude;
        if (flatSpeed < 2f) return;

        Vector3 forward = flatVel / flatSpeed;
        if (lockedTarget == null || lockedTarget.HasFinished)
        {
            lockedTarget = FindTargetAhead(transform.position, forward);
            if (lockedTarget == null) return;
        }

        Vector3 toTarget = lockedTarget.transform.position - transform.position;
        Vector3 flatToTarget = Vector3.ProjectOnPlane(toTarget, Vector3.up);
        float dist = flatToTarget.magnitude;
        if (dist < 0.25f) return;

        Vector3 aimPoint = lockedTarget.transform.position;
        float turnRateRad = dist < 20f ? 7.2f : 5.2f;

        if (willMiss)
        {
            // Chase target honestly at medium/long range, then curve wide right before impact (~10% miss)
            if (dist <= MissTriggerDist)
            {
                Vector3 toTargetDir = flatToTarget / dist;
                Vector3 right = Vector3.Cross(Vector3.up, toTargetDir).normalized;
                aimPoint = lockedTarget.transform.position + right * (missSide * MissLateralOffset) + toTargetDir * 5.5f;
                turnRateRad = 7.8f;
            }
        }
        else
        {
            // Lead target slightly based on relative travel time for accurate 90% homing lock
            var targetBody = lockedTarget.GetComponent<Rigidbody>();
            if (targetBody != null)
            {
                float leadTime = Mathf.Min(0.24f, dist / Mathf.Max(targetSpeed, 1f));
                aimPoint += Vector3.ProjectOnPlane(targetBody.linearVelocity, Vector3.up) * leadTime;
            }
        }

        Vector3 desiredDir = Vector3.ProjectOnPlane(aimPoint - transform.position, Vector3.up);
        if (desiredDir.sqrMagnitude < 0.001f) return;
        desiredDir.Normalize();

        Vector3 steeredDir = Vector3.RotateTowards(forward, desiredDir, turnRateRad * dt, 0f).normalized;
        float speed = Mathf.Max(targetSpeed, flatSpeed);
        velocity = new Vector3(steeredDir.x * speed, 0f, steeredDir.z * speed);
    }

    private bool HasHitAnyRacer(Vector3 pos)
    {
        if (RaceManager.Instance != null)
        {
            var racers = RaceManager.Instance.Racers;
            for (int i = 0; i < racers.Count; i++)
            {
                var tracker = racers[i];
                if (tracker == null || tracker.HasFinished) continue;
                var inv = tracker.GetComponent<PartyCartRacerInventory>();
                if (inv == null) continue;
                if (inv == owner && elapsed < OwnerGraceSeconds) continue;
                if (willMiss && tracker == lockedTarget) continue;

                Vector3 delta = tracker.transform.position - pos;
                float horizDistSq = delta.x * delta.x + delta.z * delta.z;
                if (horizDistSq <= TriggerRadius * TriggerRadius && Mathf.Abs(delta.y) <= 2.4f)
                {
                    return true;
                }
            }
        }

        int count = Physics.OverlapSphereNonAlloc(pos, TriggerRadius, HitColliders, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            var col = HitColliders[i];
            if (col == null) continue;
            var racer = col.GetComponentInParent<PartyCartRacerInventory>();
            if (racer == null) continue;
            if (racer == owner && elapsed < OwnerGraceSeconds) continue;
            if (willMiss && lockedTarget != null && racer.GetComponent<RaceProgressTracker>() == lockedTarget) continue;
            return true;
        }

        return false;
    }

    public void Detonate()
    {
        if (detonated) return;
        detonated = true;

        Vector3 blastPos = transform.position;

        if (fireTrailInstance != null)
        {
            fireTrailInstance.transform.SetParent(null, true);
            foreach (var src in fireTrailInstance.GetComponentsInChildren<AudioSource>(true))
            {
                src.Stop();
            }
            foreach (var ps in fireTrailInstance.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            Destroy(fireTrailInstance, 0.95f);
            fireTrailInstance = null;
        }

        int directHits = 0;
        if (RaceManager.Instance != null)
        {
            var racers = RaceManager.Instance.Racers;
            for (int i = 0; i < racers.Count; i++)
            {
                var tracker = racers[i];
                if (tracker == null || tracker.HasFinished) continue;
                var inv = tracker.GetComponent<PartyCartRacerInventory>();
                if (inv == null) continue;
                if (inv == owner && elapsed < OwnerGraceSeconds) continue;
                if (willMiss && tracker == lockedTarget) continue;

                float distSq = (tracker.transform.position - blastPos).sqrMagnitude;
                if (distSq <= BlastRadius * BlastRadius)
                {
                    if (inv.ApplyBombHit(owner)) directHits++;
                }
            }
        }
        else
        {
            int count = Physics.OverlapSphereNonAlloc(blastPos, BlastRadius, HitColliders, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var inv = HitColliders[i] != null ? HitColliders[i].GetComponentInParent<PartyCartRacerInventory>() : null;
                if (inv != null && !(inv == owner && elapsed < OwnerGraceSeconds) && !(willMiss && lockedTarget != null && inv.GetComponent<RaceProgressTracker>() == lockedTarget))
                {
                    if (inv.ApplyBombHit(owner)) directHits++;
                }
            }
        }

        SpawnExplosionVfx(blastPos, directHits > 0);
        PartyCartBombAudio.PlayExplosion(blastPos, directHits > 0);
        PartyCartRaceCameraEffects.Instance?.AddProximityExplosionFeedback(blastPos, BlastRadius);
        Destroy(gameObject);
    }

    public static void SpawnExplosionVfx(Vector3 position, bool directHit = false)
    {
        CFXR_Effect.GlobalDisableCameraShake = true;
        EnsureExplosionAssetsCached();

        var host = new GameObject("BobOmb Explosion VFX");
        host.transform.position = position;

        var mainPrefab = cachedMainPrefab;
        var corePrefab = cachedCorePrefab;
        var boomTextPrefab = directHit ? cachedBoomTextPrefab : null;

        if (mainPrefab != null)
        {
            var mainVfx = Instantiate(mainPrefab, position, Quaternion.identity, host.transform);
            mainVfx.transform.localScale = Vector3.one * 1.35f;
            PrepareCfxrBurst(mainVfx);
        }
        if (corePrefab != null)
        {
            var coreVfx = Instantiate(corePrefab, position, Quaternion.identity, host.transform);
            coreVfx.transform.localScale = Vector3.one * 1.05f;
            PrepareCfxrBurst(coreVfx);
        }
        if (boomTextPrefab != null)
        {
            var boomVfx = Instantiate(boomTextPrefab, position + Vector3.up * 1.85f, Quaternion.identity, host.transform);
            boomVfx.transform.localScale = Vector3.one * 1.15f;
            PrepareCfxrBurst(boomVfx);
        }

        // Fallback if one-shot CFXR prefabs are not present
        if (mainPrefab == null && corePrefab == null)
        {
            var fallbackFire = cachedFallbackFirePrefab;
            if (fallbackFire != null)
            {
                var f = Instantiate(fallbackFire, position, Quaternion.identity, host.transform);
                f.transform.localScale = Vector3.one * 1.6f;
                PrepareCfxrBurst(f);
            }
        }

        SpawnBlastSparks(host.transform);
        host.AddComponent<ShockwaveRingEffect>().Initialize(position, BlastRadius);

        Destroy(host, 2.8f);
    }

    private static void PrepareCfxrBurst(GameObject root)
    {
        if (root == null) return;
        foreach (var fx in root.GetComponentsInChildren<CFXR_Effect>(true))
        {
            fx.clearBehavior = CFXR_Effect.ClearBehavior.None;
            if (fx.cameraShake != null) fx.cameraShake.enabled = false;
        }
        foreach (var l in root.GetComponentsInChildren<Light>(true))
        {
            if (l != null) l.enabled = false;
        }
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Play(true);
        }
    }

    private static void SpawnBlastSparks(Transform parent)
    {
        EnsureExplosionAssetsCached();
        var sparkMat = cachedSparkMat;
        if (sparkMat == null) return;

        var burstGo = new GameObject("Blast Sparks");
        burstGo.transform.SetParent(parent, false);
        var ps = burstGo.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.65f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.58f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 18f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.gravityModifier = 1.8f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(2.4f, 1.85f, 0.45f, 1f),
            new Color(2.2f, 0.72f, 0.14f, 1f));
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 42) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;

        var limitVel = ps.limitVelocityOverLifetime;
        limitVel.enabled = true;
        limitVel.dampen = 0.18f;
        limitVel.limit = 10f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.92f, 0.45f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.65f),
                new GradientColorKey(new Color(0.7f, 0.15f, 0.04f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = grad;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = sparkMat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.08f;
        r.lengthScale = 2.0f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
    }

    private static Material LoadCfxrSmokeMaterial()
    {
        var smokePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Smoke");
        if (smokePrefab == null) return null;
        var psr = smokePrefab.GetComponentInChildren<ParticleSystemRenderer>(true);
        return psr != null ? psr.sharedMaterial : null;
    }

    private void OnDestroy()
    {
        activeRockets.Remove(this);
        if (pulseMaterial != null) Destroy(pulseMaterial);
        if (shadowMaterial != null) Destroy(shadowMaterial);
        if (telegraphMaterial != null) Destroy(telegraphMaterial);
    }

    private sealed class ShockwaveRingEffect : MonoBehaviour
    {
        private LineRenderer ring;
        private Material ringMat;
        private Vector3 center;
        private float maxRadius;
        private float timer;
        private const float Duration = 0.36f;
        private const int Segments = 40;

        public void Initialize(Vector3 worldPos, float radius)
        {
            maxRadius = radius;
            center = worldPos;
            if (Physics.Raycast(worldPos + Vector3.up * 0.6f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                center = hit.point + hit.normal * 0.08f;
            }

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            if (unlitShader == null) return;

            var go = new GameObject("Blast Shockwave Ring");
            go.transform.SetParent(transform, false);
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = Segments;
            ring.numCornerVertices = 2;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.sortingOrder = 12;

            ringMat = new Material(unlitShader) { name = "Bomb Shockwave Runtime" };
            ConfigureTransparentUnlit(ringMat, new Color(2.4f, 1.45f, 0.35f, 0.95f), true);
            ring.sharedMaterial = ringMat;
            StartCoroutine(AnimateRing());
        }

        private IEnumerator AnimateRing()
        {
            while (timer < Duration && ring != null)
            {
                timer += Time.deltaTime;
                float t = Mathf.Clamp01(timer / Duration);
                float eased = 1f - Mathf.Pow(1f - t, 3f);
                float r = Mathf.Lerp(0.6f, maxRadius, eased);
                float alpha = Mathf.Pow(1f - t, 1.6f);

                Color c = Color.Lerp(new Color(2.4f, 1.6f, 0.45f, alpha), new Color(1.8f, 0.45f, 0.1f, alpha), t);
                ring.startColor = c;
                ring.endColor = c;
                ring.widthMultiplier = Mathf.Lerp(0.7f, 0.06f, t);

                for (int i = 0; i < Segments; i++)
                {
                    float angle = (i / (float)Segments) * Mathf.PI * 2f;
                    ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
                }
                yield return null;
            }
        }

        private void OnDestroy()
        {
            if (ringMat != null) Destroy(ringMat);
        }
    }
}

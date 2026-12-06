using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Drift and Mini-Boost visual effects.
/// Features genuine Cartoon FX Remaster (CFXR) prefabs for exhaust smoke and roaring blazing fire.
/// Fixed:
/// 1. Prevents CFXR_Effect from auto-destroying after first use (ClearBehavior.None).
/// 2. Enables 2x2 TextureSheetAnimation on smoke so particles render as fluffy cartoon cloud puffs instead of plain circles.
/// 3. Ensures persistent, reliable emission for every drift and boost cycle.
/// </summary>
public sealed class PartyCartDriftEffects : MonoBehaviour
{
    [Header("Cartoon FX Remaster Prefabs")]
    [Tooltip("Prefab Cartoon FX Smoke (default: CFXR_Smoke / CFXR Smoke Source 3D).")]
    [SerializeField] private GameObject customSmokePrefab;
    [Tooltip("Prefab Cartoon FX Fire (default: CFXR_Fire / CFXR Fire Breath).")]
    [SerializeField] private GameObject customFirePrefab;

    private FungsiGerak driver;
    private PartyCartPlayerRecovery recovery;
    private PartyCartRacerInventory inventory;
    private PotHeadWheelAnimator wheels;

    // Instantiated CFXR instances at dual exhausts
    private GameObject cfxrSmokeLeft, cfxrSmokeRight;
    private GameObject cfxrFireLeft, cfxrFireRight;
    private ParticleSystem[] cfxrSmokeSystemsL, cfxrSmokeSystemsR;
    private ParticleSystem[] cfxrFireSystemsL, cfxrFireSystemsR;

    // Wheel and ground effects
    private ParticleSystem tireSmokeLeft, tireSmokeRight;
    private ParticleSystem driftSparksLeft, driftSparksRight;
    private ParticleSystem boostEmbers;

    // Fallback built-in exhaust systems
    private ParticleSystem fallbackSmokeLeft, fallbackSmokeRight;
    private ParticleSystem fallbackFireLeft, fallbackFireRight;

    private Vector3 lastPosition;
    private int lastReset;
    private PartyCartTrailOption activeTrail;

    // Colors
    private static readonly Color TireDustColor = new Color(0.92f, 0.94f, 0.98f, 0.55f);
    private static readonly Color SparkCharging = new Color(0.2f, 0.85f, 1f, 1f); // Bright Cyan
    private static readonly Color SparkReady = new Color(1f, 0.95f, 0.2f, 1f);    // Bright Gold
    private static readonly Color FallbackSmokeColor = new Color(0.68f, 0.72f, 0.78f, 0.75f);

    private void Awake()
    {
#if UNITY_EDITOR
        AutoFindCFXRPrefabs();
#endif
    }

#if UNITY_EDITOR
    public void AutoFindCFXRPrefabs()
    {
        if (customSmokePrefab == null)
        {
            customSmokePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Smoke");
            if (customSmokePrefab == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("CFXR Smoke Source 3D t:Prefab");
                if (guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    customSmokePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }
        }
        if (customFirePrefab == null)
        {
            customFirePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Fire");
            if (customFirePrefab == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets("CFXR Fire Breath t:Prefab");
                if (guids.Length == 0) guids = UnityEditor.AssetDatabase.FindAssets("CFXR Fire t:Prefab");
                if (guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]);
                    customFirePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
            }
        }
    }
#endif

    private void Start()
    {
        driver = GetComponent<FungsiGerak>();
        recovery = GetComponent<PartyCartPlayerRecovery>();
        inventory = GetComponent<PartyCartRacerInventory>();
        wheels = GetComponentInChildren<PotHeadWheelAnimator>();

        var sparkMat = Resources.Load<Material>("PartyCart/DriftSpark");
        var smokeMat = LoadCfxrSmokeMaterial() ?? Resources.Load<Material>("PartyCart/DriftSmoke") ?? sparkMat;
        var flameMat = Resources.Load<Material>("PartyCart/DriftFlame") ?? sparkMat;

        if (driver == null || wheels == null || sparkMat == null)
        {
            enabled = false;
            return;
        }

        Vector3 leftWheel = WheelPoint(wheels.RearLeftWheel);
        Vector3 rightWheel = WheelPoint(wheels.RearRightWheel);
        Vector3 rearCenter = (leftWheel + rightWheel) * 0.5f;

        // Position exhaust points cleanly behind the rear bumper & exhaust outlets on all 3 karts
        Vector3 leftExhaust = new Vector3(-0.22f, -0.32f, rearCenter.z - 0.44f);
        Vector3 rightExhaust = new Vector3(0.22f, -0.32f, rearCenter.z - 0.44f);

        // 1. Wheel Ground Dust
        tireSmokeLeft = CreateTireSmoke("Tire Smoke Left", leftWheel, smokeMat);
        tireSmokeRight = CreateTireSmoke("Tire Smoke Right", rightWheel, smokeMat);

        // 2. High-Visibility Drift Sparks (Cyan while charging -> Gold when Ready)
        driftSparksLeft = CreateDriftSparks("Drift Sparks Left", leftWheel + Vector3.up * 0.1f, sparkMat);
        driftSparksRight = CreateDriftSparks("Drift Sparks Right", rightWheel + Vector3.up * 0.1f, sparkMat);

        // 3. Boost Embers
        boostEmbers = CreateEmbers("Boost Embers", rearCenter + Vector3.up * 0.25f, sparkMat);

        // 4. Load CFXR Prefabs from Resources if not assigned
        if (customSmokePrefab == null) customSmokePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Smoke");
        if (customFirePrefab == null) customFirePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Fire");

        // Spawn CFXR Smoke at dual exhausts
        if (customSmokePrefab != null)
        {
            cfxrSmokeLeft = SetupCfxrInstance(customSmokePrefab, "CFXR_Smoke_Left", leftExhaust, Quaternion.Euler(0, 180, 0), Vector3.one * 0.8f, true, out cfxrSmokeSystemsL);
            cfxrSmokeRight = SetupCfxrInstance(customSmokePrefab, "CFXR_Smoke_Right", rightExhaust, Quaternion.Euler(0, 180, 0), Vector3.one * 0.8f, true, out cfxrSmokeSystemsR);
        }
        else
        {
            fallbackSmokeLeft = CreateFallbackSmoke("Fallback Smoke Left", leftExhaust, smokeMat);
            fallbackSmokeRight = CreateFallbackSmoke("Fallback Smoke Right", rightExhaust, smokeMat);
        }

        // Spawn CFXR Blazing Fire at dual exhausts
        if (customFirePrefab != null)
        {
            cfxrFireLeft = SetupCfxrInstance(customFirePrefab, "CFXR_Fire_Left", leftExhaust, Quaternion.Euler(0, 180, 0), Vector3.one * 0.75f, false, out cfxrFireSystemsL);
            cfxrFireRight = SetupCfxrInstance(customFirePrefab, "CFXR_Fire_Right", rightExhaust, Quaternion.Euler(0, 180, 0), Vector3.one * 0.75f, false, out cfxrFireSystemsR);
        }
        else
        {
            fallbackFireLeft = CreateFallbackFire("Fallback Fire Left", leftExhaust, flameMat);
            fallbackFireRight = CreateFallbackFire("Fallback Fire Right", rightExhaust, flameMat);
        }

        string charId = PartyCartCharacterVehicleApplier.GetSelectedCharacterOption()?.id ?? PartyCartCharacterVehicleApplier.IdPotHead;
        activeTrail = PartyCartCosmetics.GetTrail(PartyCartEconomy.GetEquippedTrailId(charId));

        lastPosition = transform.position;
        lastReset = recovery != null ? recovery.ResetCount : 0;
    }

    private GameObject SetupCfxrInstance(GameObject prefab, string name, Vector3 pos, Quaternion rot, Vector3 scale, bool isSmoke, out ParticleSystem[] systems)
    {
        var go = Instantiate(prefab, transform);
        go.name = name;
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;

        // CRITICAL FIX: Destroy the auto-cleanup script component on the clone so it never destroys the kart's effect GameObjects!
        var behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] != null && behaviours[i].GetType().Name.StartsWith("CFXR_"))
            {
                Destroy(behaviours[i]);
            }
        }
        // Disable embedded CFXR dynamic point lights to prevent per-pixel fragment spikes during boost.
        var lights = go.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null) lights[i].enabled = false;
        }

        systems = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            var ps = systems[i];
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            if (isSmoke)
            {
                // CRITICAL FIX: Enable 2x2 TextureSheetAnimation so particles render as fluffy cartoon cloud puffs
                var texSheet = ps.textureSheetAnimation;
                texSheet.enabled = true;
                texSheet.numTilesX = 2;
                texSheet.numTilesY = 2;
                texSheet.animation = ParticleSystemAnimationType.WholeSheet;
                texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);

                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);

                var emission = ps.emission;
                emission.rateOverTime = 30f;
            }

            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.sortingOrder = 10;
            }

            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        go.SetActive(false);
        return go;
    }

    private Vector3 WheelPoint(Transform wheel)
    {
        if (wheel != null)
        {
            Vector3 pt = transform.InverseTransformPoint(wheel.position);
            pt.y = Mathf.Max(pt.y - 0.12f, -0.62f);
            return pt;
        }
        return new Vector3(0, -0.5f, -1.1f);
    }

    private ParticleSystem CreateTireSmoke(string label, Vector3 position, Material mat)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 50;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.72f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.0f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = TireDustColor;

        var emission = ps.emission;
        emission.rateOverTime = 28f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.16f;

        if (mat != null && mat.name.Contains("smoke cloud"))
        {
            var texSheet = ps.textureSheetAnimation;
            texSheet.enabled = true;
            texSheet.numTilesX = 2;
            texSheet.numTilesY = 2;
            texSheet.animation = ParticleSystemAnimationType.WholeSheet;
            texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);
        }

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.6f, 1, 2.0f));

        var color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        color.color = grad;

        SetupRenderer(ps, mat);
        return ps;
    }

    private ParticleSystem CreateDriftSparks(string label, Vector3 position, Material mat)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.36f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.21f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
        main.gravityModifier = 0.85f;
        main.startColor = SparkCharging;

        var emission = ps.emission;
        emission.rateOverTime = 38f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.08f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1.15f, 1, 0.1f));

        var color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) }
        );
        color.color = grad;

        SetupRenderer(ps, mat, true, 0.08f, 1.9f);
        return ps;
    }

    private ParticleSystem CreateEmbers(string label, Vector3 position, Material mat)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 50;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8f, 16f);
        main.startColor = SparkReady;

        var emission = ps.emission;
        emission.rateOverTime = 40f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.06f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.92f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        color.color = grad;

        SetupRenderer(ps, mat, true, 0.06f, 2.2f);
        return ps;
    }

    private ParticleSystem CreateFallbackSmoke(string label, Vector3 position, Material mat)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.0f);
        main.startColor = FallbackSmokeColor;

        var emission = ps.emission;
        emission.rateOverTime = 40f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 15f;
        shape.radius = 0.08f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.5f, 1, 2.5f));

        SetupRenderer(ps, mat);
        return ps;
    }

    private ParticleSystem CreateFallbackFire(string label, Vector3 position, Material mat)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 80;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(8.0f, 14.0f);

        var emission = ps.emission;
        emission.rateOverTime = 65f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.05f;

        SetupRenderer(ps, mat);
        return ps;
    }

    private static Material LoadCfxrSmokeMaterial()
    {
        var smokePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Smoke");
        if (smokePrefab == null) return null;
        var psr = smokePrefab.GetComponentInChildren<ParticleSystemRenderer>(true);
        return psr != null ? psr.sharedMaterial : null;
    }

    private static void SetupRenderer(ParticleSystem ps, Material mat, bool stretched = false, float velocityScale = 0.06f, float lengthScale = 1.8f)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = 10;
        if (stretched)
        {
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = velocityScale;
            r.lengthScale = lengthScale;
        }
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void LateUpdate()
    {
        if (driver == null) return;

        int reset = recovery != null ? recovery.ResetCount : lastReset;
        bool teleported = (transform.position - lastPosition).sqrMagnitude > 25f || reset != lastReset;
        lastPosition = transform.position;
        lastReset = reset;

        if (teleported || !driver.enabled || !RaceCountdownController.RaceStarted)
        {
            StopAll(true);
            return;
        }

        if (PartyCartGameOverlay.IsGamePaused) return;

        if (inventory == null) inventory = GetComponent<PartyCartRacerInventory>();
        bool drifting = driver.Drift != null && driver.Drift.IsDrifting;
        bool boosting = (driver.Drift != null && driver.Drift.IsBoosting) || (inventory != null && inventory.IsTurboBoosting);
        bool ready = driver.Drift != null && driver.Drift.Ready;

        bool useCustomTrail = activeTrail != null && !activeTrail.IsDefault;

        // 1. Wheel Ground Dust & Drift Sparks
        SetEmission(tireSmokeLeft, drifting);
        SetEmission(tireSmokeRight, drifting);
        SetEmission(driftSparksLeft, drifting && !boosting);
        SetEmission(driftSparksRight, drifting && !boosting);
        if (drifting && !boosting)
        {
            Color sparkColor = useCustomTrail
                ? (ready ? activeTrail.EvaluateSecondary(Time.time) : activeTrail.EvaluatePrimary(Time.time))
                : (ready ? SparkReady : SparkCharging);
            if (driftSparksLeft != null) { var mainL = driftSparksLeft.main; mainL.startColor = sparkColor; }
            if (driftSparksRight != null) { var mainR = driftSparksRight.main; mainR.startColor = sparkColor; }
        }

        // 2. CFXR Exhaust Smoke (During Drift)
        bool smokeActive = drifting && !boosting;
        SetCfxrActive(cfxrSmokeLeft, cfxrSmokeSystemsL, smokeActive);
        SetCfxrActive(cfxrSmokeRight, cfxrSmokeSystemsR, smokeActive);
        if (cfxrSmokeLeft == null)
        {
            SetEmission(fallbackSmokeLeft, smokeActive);
            SetEmission(fallbackSmokeRight, smokeActive);
        }

        // 3. CFXR Blazing Fire (During Boost)
        if (boosting && useCustomTrail)
        {
            Color fireCol = activeTrail.EvaluatePrimary(Time.time);
            Color fireSec = activeTrail.EvaluateSecondary(Time.time);
            TintParticleSystems(cfxrFireSystemsL, fireCol, fireSec);
            TintParticleSystems(cfxrFireSystemsR, fireCol, fireSec);
            if (fallbackFireLeft != null) { var m = fallbackFireLeft.main; m.startColor = fireCol; }
            if (fallbackFireRight != null) { var m = fallbackFireRight.main; m.startColor = fireCol; }
            if (boostEmbers != null) { var m = boostEmbers.main; m.startColor = new ParticleSystem.MinMaxGradient(fireCol, fireSec); }
        }
        SetCfxrActive(cfxrFireLeft, cfxrFireSystemsL, boosting);
        SetCfxrActive(cfxrFireRight, cfxrFireSystemsR, boosting);
        if (cfxrFireLeft == null)
        {
            SetEmission(fallbackFireLeft, boosting);
            SetEmission(fallbackFireRight, boosting);
        }
        SetEmission(boostEmbers, boosting);
    }

    private static void TintParticleSystems(ParticleSystem[] systems, Color primary, Color secondary)
    {
        if (systems == null) return;
        for (int i = 0; i < systems.Length; i++)
        {
            var ps = systems[i];
            if (ps == null) continue;
            var m = ps.main;
            if (ps.name.IndexOf("Smoke", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                m.startColor = Color.Lerp(new Color(0.45f, 0.48f, 0.55f, 0.50f), primary, 0.22f);
                continue;
            }

            m.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);
            var colMod = ps.colorOverLifetime;
            if (colMod.enabled)
            {
                Gradient grad = new Gradient();
                grad.SetKeys(
                    new[]
                    {
                        new GradientColorKey(Color.Lerp(secondary, Color.white, 0.35f), 0f),
                        new GradientColorKey(primary, 0.45f),
                        new GradientColorKey(primary * 0.72f, 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.85f, 0.55f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colMod.color = grad;
            }
        }
    }

    private static void SetCfxrActive(GameObject root, ParticleSystem[] systems, bool active)
    {
        if (root == null) return;
        if (active)
        {
            if (!root.activeSelf) root.SetActive(true);
            if (systems != null)
            {
                for (int i = 0; i < systems.Length; i++)
                {
                    if (systems[i] != null && !systems[i].isEmitting)
                        systems[i].Play(true);
                }
            }
        }
        else
        {
            if (systems != null)
            {
                for (int i = 0; i < systems.Length; i++)
                {
                    if (systems[i] != null && systems[i].isEmitting)
                        systems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }
    }

    private static void SetEmission(ParticleSystem ps, bool active)
    {
        if (ps == null) return;
        if (active)
        {
            if (!ps.isEmitting) ps.Play();
        }
        else
        {
            if (ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void StopAll(bool clear)
    {
        var stopMode = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
        StopPs(tireSmokeLeft, stopMode);
        StopPs(tireSmokeRight, stopMode);
        StopPs(driftSparksLeft, stopMode);
        StopPs(driftSparksRight, stopMode);
        StopPs(boostEmbers, stopMode);

        StopPs(fallbackSmokeLeft, stopMode);
        StopPs(fallbackSmokeRight, stopMode);
        StopPs(fallbackFireLeft, stopMode);
        StopPs(fallbackFireRight, stopMode);

        StopCfxrDirect(cfxrSmokeLeft, cfxrSmokeSystemsL, clear);
        StopCfxrDirect(cfxrSmokeRight, cfxrSmokeSystemsR, clear);
        StopCfxrDirect(cfxrFireLeft, cfxrFireSystemsL, clear);
        StopCfxrDirect(cfxrFireRight, cfxrFireSystemsR, clear);
    }

    private static void StopCfxrDirect(GameObject root, ParticleSystem[] systems, bool clear)
    {
        if (root == null) return;
        if (systems != null)
        {
            var stopMode = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null) systems[i].Stop(true, stopMode);
            }
        }
        if (clear) root.SetActive(false);
    }

    private static void StopPs(ParticleSystem ps, ParticleSystemStopBehavior mode)
    {
        if (ps != null && ps.isPlaying) ps.Stop(true, mode);
    }

    private void OnDisable()
    {
        StopAll(true);
    }
}

using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Lightweight, distance-culled VFX & chassis lean for AI karts (CarController)
/// so AI rivals visually match the player kart without flooding mobile/PC budgets.
/// </summary>
[DefaultExecutionOrder(85)]
[DisallowMultipleComponent]
public sealed class PartyCartAIKartVfx : MonoBehaviour
{
    private const float MaxVfxDistance = 48f;
    private const float MaxVfxDistanceSqr = MaxVfxDistance * MaxVfxDistance;

    private CarController car;
    private Rigidbody body;
    private PartyCartRacerInventory inventory;
    private Transform visualRoot;
    private Quaternion baseVisualRot = Quaternion.identity;

    private ParticleSystem tireSmokeLeft;
    private ParticleSystem tireSmokeRight;
    private GameObject boostFireRoot;
    private ParticleSystem[] boostFireSystems;
    private TrailRenderer boostRibbonLeft;
    private TrailRenderer boostRibbonRight;

    private float currentRoll;
    private float currentPitch;
    private float prevSpeed;

    private static readonly Color BoostRibbonStart = new Color(1.0f, 0.62f, 0.14f, 0.72f);
    private static readonly Color BoostRibbonEnd = new Color(1.0f, 0.24f, 0.05f, 0f);

    private void Start()
    {
        car = GetComponent<CarController>();
        body = GetComponent<Rigidbody>();
        inventory = GetComponent<PartyCartRacerInventory>();

        if (car == null)
        {
            enabled = false;
            return;
        }

        visualRoot = transform.Find("PotHeadVisual");
        if (visualRoot != null)
        {
            baseVisualRot = visualRoot.localRotation;
        }

        BuildBudgetedVfx();
    }

    private void BuildBudgetedVfx()
    {
        Material smokeMat = LoadCfxrSmokeMaterial() ?? Resources.Load<Material>("PartyCart/DriftSmoke");
        Material sparkMat = Resources.Load<Material>("PartyCart/DriftSpark");

        Vector3 rearLeft = new Vector3(-0.52f, -0.52f, -0.78f);
        Vector3 rearRight = new Vector3(0.52f, -0.52f, -0.78f);

        if (car.rearLeft != null)
        {
            rearLeft = transform.InverseTransformPoint(car.rearLeft.transform.position);
            rearLeft.y -= 0.25f;
        }
        if (car.rearRight != null)
        {
            rearRight = transform.InverseTransformPoint(car.rearRight.transform.position);
            rearRight.y -= 0.25f;
        }

        if (smokeMat != null)
        {
            tireSmokeLeft = CreateCornerSmoke("AI Tire Smoke Left", rearLeft, smokeMat);
            tireSmokeRight = CreateCornerSmoke("AI Tire Smoke Right", rearRight, smokeMat);
        }

        var firePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Fire");
        if (firePrefab != null)
        {
            boostFireRoot = Instantiate(firePrefab, transform, false);
            boostFireRoot.name = "AI Boost Fire";
            boostFireRoot.transform.localPosition = new Vector3(0f, -0.28f, (rearLeft.z + rearRight.z) * 0.5f - 0.25f);
            boostFireRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            boostFireRoot.transform.localScale = Vector3.one * 0.65f;

            foreach (var fx in boostFireRoot.GetComponentsInChildren<CartoonFX.CFXR_Effect>(true))
            {
                Destroy(fx);
            }
            foreach (var l in boostFireRoot.GetComponentsInChildren<Light>(true))
            {
                l.enabled = false;
            }

            boostFireSystems = boostFireRoot.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < boostFireSystems.Length; i++)
            {
                var ps = boostFireSystems[i];
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.maxParticles = Mathf.Min(main.maxParticles, 28);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            boostFireRoot.SetActive(false);
        }

        if (sparkMat != null)
        {
            boostRibbonLeft = CreateRibbon("AI Boost Ribbon Left", new Vector3(-0.54f, 0.05f, -1.18f), sparkMat);
            boostRibbonRight = CreateRibbon("AI Boost Ribbon Right", new Vector3(0.54f, 0.05f, -1.18f), sparkMat);
        }
    }

    private ParticleSystem CreateCornerSmoke(string name, Vector3 localPos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.9f, 0.92f, 0.96f, 0.5f);

        var emission = ps.emission;
        emission.rateOverTime = 16f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.14f;

        if (mat.name.Contains("smoke cloud"))
        {
            var texSheet = ps.textureSheetAnimation;
            texSheet.enabled = true;
            texSheet.numTilesX = 2;
            texSheet.numTilesY = 2;
            texSheet.animation = ParticleSystemAnimationType.WholeSheet;
            texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);
        }

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.75f));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = 9;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        return ps;
    }

    private TrailRenderer CreateRibbon(string name, Vector3 localPos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;

        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = mat;
        tr.time = 0.22f;
        tr.minVertexDistance = 0.22f;
        tr.widthMultiplier = 0.12f;
        tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        tr.numCornerVertices = 3;
        tr.numCapVertices = 2;
        tr.startColor = BoostRibbonStart;
        tr.endColor = BoostRibbonEnd;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.emitting = false;
        tr.sortingOrder = 8;
        return tr;
    }

    private void LateUpdate()
    {
        if (car == null) return;

        if (!RaceCountdownController.RaceStarted || PartyCartGameOverlay.IsGamePaused)
        {
            StopEffects(false);
            return;
        }

        Camera cam = Camera.main;
        bool withinBudget = cam == null || (transform.position - cam.transform.position).sqrMagnitude <= MaxVfxDistanceSqr;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (inventory == null) inventory = GetComponent<PartyCartRacerInventory>();
        bool stunned = inventory != null && (inventory.IsStunned || inventory.IsVisualStunActive);
        float speed = body != null ? Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up).magnitude : car.GetSpeed();
        float accel = (speed - prevSpeed) / dt;
        prevSpeed = speed;

        if (!withinBudget)
        {
            StopEffects(false);
            return;
        }

        // 1. Light chassis roll & acceleration squat on AI visualRoot
        if (visualRoot != null && !stunned)
        {
            float steerNorm = Mathf.Clamp(car.CurrentSteerAngle / Mathf.Max(1f, car.maxSteeringAngle), -1f, 1f);
            float speedAuth = Mathf.Clamp01(speed / 5f);
            float targetRoll = -steerNorm * speedAuth * 4.2f;
            bool boostingNow = inventory != null && inventory.IsTurboBoosting;
            float targetPitch = boostingNow ? -4.8f : Mathf.Clamp(-accel * 0.25f, -2.4f, 2.4f);

            float blend = 1f - Mathf.Exp(-10f * dt);
            currentRoll = Mathf.Lerp(currentRoll, targetRoll, blend);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, blend);
            visualRoot.localRotation = baseVisualRot * Quaternion.Euler(currentPitch, 0f, currentRoll);
        }

        // 2. Cornering tire smoke
        bool grounded = (car.rearLeft != null && car.rearLeft.isGrounded) || (car.rearRight != null && car.rearRight.isGrounded);
        bool corneringHard = !stunned && grounded && speed > 10f && Mathf.Abs(car.CurrentSteerAngle) > 12f;
        SetEmission(tireSmokeLeft, corneringHard);
        SetEmission(tireSmokeRight, corneringHard);

        // 3. Turbo boost fire & ribbons
        bool boosting = !stunned && inventory != null && inventory.IsTurboBoosting;
        if (boostFireRoot != null)
        {
            if (boosting)
            {
                if (!boostFireRoot.activeSelf) boostFireRoot.SetActive(true);
                if (boostFireSystems != null)
                {
                    for (int i = 0; i < boostFireSystems.Length; i++)
                    {
                        if (boostFireSystems[i] != null && !boostFireSystems[i].isEmitting)
                            boostFireSystems[i].Play(true);
                    }
                }
            }
            else if (boostFireSystems != null)
            {
                for (int i = 0; i < boostFireSystems.Length; i++)
                {
                    if (boostFireSystems[i] != null && boostFireSystems[i].isEmitting)
                        boostFireSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        if (boostRibbonLeft != null) boostRibbonLeft.emitting = boosting;
        if (boostRibbonRight != null) boostRibbonRight.emitting = boosting;
    }

    private void StopEffects(bool clear)
    {
        var mode = clear ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting;
        if (tireSmokeLeft != null && tireSmokeLeft.isEmitting) tireSmokeLeft.Stop(true, mode);
        if (tireSmokeRight != null && tireSmokeRight.isEmitting) tireSmokeRight.Stop(true, mode);
        if (boostFireSystems != null)
        {
            for (int i = 0; i < boostFireSystems.Length; i++)
            {
                if (boostFireSystems[i] != null && boostFireSystems[i].isEmitting)
                    boostFireSystems[i].Stop(true, mode);
            }
        }
        if (clear && boostFireRoot != null) boostFireRoot.SetActive(false);
        if (boostRibbonLeft != null)
        {
            boostRibbonLeft.emitting = false;
            if (clear) boostRibbonLeft.Clear();
        }
        if (boostRibbonRight != null)
        {
            boostRibbonRight.emitting = false;
            if (clear) boostRibbonRight.Clear();
        }
    }

    private static void SetEmission(ParticleSystem ps, bool active)
    {
        if (ps == null) return;
        if (active)
        {
            if (!ps.isEmitting) ps.Play();
        }
        else if (ps.isEmitting)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private static Material LoadCfxrSmokeMaterial()
    {
        var smokePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Smoke");
        if (smokePrefab == null) return null;
        var psr = smokePrefab.GetComponentInChildren<ParticleSystemRenderer>(true);
        return psr != null ? psr.sharedMaterial : null;
    }

    private void OnDisable()
    {
        StopEffects(true);
        if (visualRoot != null) visualRoot.localRotation = baseVisualRot;
    }
}

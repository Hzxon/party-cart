using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Adds responsive arcade kart body dynamics (acceleration squat, boost wheelie,
/// cornering body roll, drift hop & tail-kick yaw, landing squash, engine rumble)
/// plus 3D drift skid trails, boost speed ribbons, and boost ignition bursts.
/// </summary>
[DefaultExecutionOrder(85)]
[DisallowMultipleComponent]
public sealed class PartyCartKartVisualJuice : MonoBehaviour
{
    private const float HopDuration = 0.19f;
    private const float SquashDuration = 0.22f;

    private FungsiGerak driver;
    private Rigidbody body;
    private PartyCartRacerInventory inventory;
    private PartyCartPlayerRecovery recovery;
    private PotHeadWheelAnimator wheels;

    private Transform visualRoot;
    private Vector3 baseVisualPos;
    private Quaternion baseVisualRot = Quaternion.identity;
    private bool hasVisualRoot;

    // Suspension & motion state
    private float currentPitch;
    private float currentRoll;
    private float currentYaw;
    private float boostSurge;
    private float hopTimer;
    private float squashTimer;
    private float collisionJoltPitch;
    private float collisionJoltRoll;
    private bool wasDrifting;
    private bool wasBoosting;
    private bool wasGrounded = true;
    private float airTime;

    // 3D Trail & burst VFX
    private TrailRenderer driftTrailLeft;
    private TrailRenderer driftTrailRight;
    private TrailRenderer boostRibbonLeft;
    private TrailRenderer boostRibbonRight;
    private ParticleSystem boostBurstParticles;
    private ParticleSystem driveWakeLeft;
    private ParticleSystem driveWakeRight;
    private PartyCartTrailOption activeTrail;

    private Vector3 lastPosition;
    private int lastResetCount;
    private readonly RaycastHit[] groundHits = new RaycastHit[8];
    private BoxCollider bodyCollider;

    private static readonly Color CyanCharging = new Color(0.18f, 0.88f, 1.0f, 0.85f);
    private static readonly Color GoldReady = new Color(1.0f, 0.84f, 0.15f, 0.95f);
    private static readonly Color BoostRibbonStart = new Color(1.0f, 0.65f, 0.15f, 0.82f);
    private static readonly Color BoostRibbonEnd = new Color(1.0f, 0.25f, 0.05f, 0f);
    private static readonly Color TopSpeedRibbonStart = new Color(0.75f, 0.94f, 1.0f, 0.36f);
    private static readonly Color TopSpeedRibbonEnd = new Color(0.75f, 0.94f, 1.0f, 0f);

    private void Start()
    {
        driver = GetComponent<FungsiGerak>();
        body = GetComponent<Rigidbody>();
        bodyCollider = GetComponent<BoxCollider>();
        inventory = GetComponent<PartyCartRacerInventory>();
        recovery = GetComponent<PartyCartPlayerRecovery>();
        wheels = GetComponentInChildren<PotHeadWheelAnimator>();

        if (driver == null)
        {
            enabled = false;
            return;
        }

        visualRoot = transform.Find("PotHeadVisual");
        if (visualRoot != null)
        {
            baseVisualPos = visualRoot.localPosition;
            baseVisualRot = visualRoot.localRotation;
            hasVisualRoot = true;
        }

        BuildTrailsAndBursts();

        string charId = PartyCartCharacterVehicleApplier.GetSelectedCharacterOption()?.id ?? PartyCartCharacterVehicleApplier.IdPotHead;
        activeTrail = PartyCartCosmetics.GetTrail(PartyCartEconomy.GetEquippedTrailId(charId));

        lastPosition = transform.position;
        lastResetCount = recovery != null ? recovery.ResetCount : 0;
    }

    private void BuildTrailsAndBursts()
    {
        Material trailMat = Resources.Load<Material>("PartyCart/DriftSpark");
        if (trailMat == null)
        {
            Shader fallback = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (fallback != null) trailMat = new Material(fallback);
        }
        if (trailMat == null) return;

        Vector3 rearLeft = LocalWheelGroundPoint(wheels != null ? wheels.RearLeftWheel : null, new Vector3(-0.52f, -0.58f, -0.65f));
        Vector3 rearRight = LocalWheelGroundPoint(wheels != null ? wheels.RearRightWheel : null, new Vector3(0.52f, -0.58f, -0.65f));

        driftTrailLeft = CreateTrail("Drift Trail Left", rearLeft, 0.24f, 0.34f, trailMat, true);
        driftTrailRight = CreateTrail("Drift Trail Right", rearRight, 0.24f, 0.34f, trailMat, true);

        boostRibbonLeft = CreateTrail("Boost Ribbon Left", new Vector3(-0.56f, 0.06f, -1.25f), 0.16f, 0.28f, trailMat, false);
        boostRibbonRight = CreateTrail("Boost Ribbon Right", new Vector3(0.56f, 0.06f, -1.25f), 0.16f, 0.28f, trailMat, false);

        boostBurstParticles = CreateBoostBurst("Boost Ignition Burst", new Vector3(0f, -0.1f, -1.2f), trailMat);

        Material wakeMat = Resources.Load<Material>("PartyCart/DriftSmoke") ?? trailMat;
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        Color wakeTint = string.Equals(sceneName, "Map2", System.StringComparison.OrdinalIgnoreCase)
            ? new Color(0.88f, 0.96f, 1.0f, 0.48f)
            : new Color(0.90f, 0.85f, 0.72f, 0.40f);
        driveWakeLeft = CreateDriveWake("Drive Wake Left", rearLeft, wakeMat, wakeTint);
        driveWakeRight = CreateDriveWake("Drive Wake Right", rearRight, wakeMat, wakeTint);
    }

    private ParticleSystem CreateDriveWake(string label, Vector3 localPos, Material mat, Color tint)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos + new Vector3(0f, 0.04f, -0.15f);
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.42f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startColor = tint;

        var emission = ps.emission;
        emission.rateOverTime = 22f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 22f;
        shape.radius = 0.12f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 0.1f));

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = 6;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        return ps;
    }

    private Vector3 LocalWheelGroundPoint(Transform wheel, Vector3 fallback)
    {
        if (wheel == null) return fallback;
        Vector3 pt = transform.InverseTransformPoint(wheel.position);
        pt.y = Mathf.Max(pt.y - 0.28f, -0.72f);
        return pt;
    }

    private TrailRenderer CreateTrail(string trailName, Vector3 localPos, float startWidth, float lifetime, Material mat, bool groundAligned)
    {
        var go = new GameObject(trailName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        if (groundAligned)
        {
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        var tr = go.AddComponent<TrailRenderer>();
        tr.sharedMaterial = mat;
        tr.time = lifetime;
        tr.minVertexDistance = 0.18f;
        tr.widthMultiplier = startWidth;
        var curve = new AnimationCurve();
        if (groundAligned)
        {
            curve.AddKey(0f, 1f);
            curve.AddKey(0.6f, 0.45f);
            curve.AddKey(1f, 0f);
            tr.alignment = LineAlignment.TransformZ;
            tr.numCapVertices = 3;
        }
        else
        {
            curve.AddKey(0f, 1f);
            curve.AddKey(1f, 0f);
            tr.numCapVertices = 2;
        }
        tr.widthCurve = curve;
        tr.numCornerVertices = 4;
        tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.receiveShadows = false;
        tr.emitting = false;
        tr.sortingOrder = 8;
        return tr;
    }

    private ParticleSystem CreateBoostBurst(string label, Vector3 localPos, Material mat)
    {
        var go = new GameObject(label);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.25f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 32;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(9f, 18f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.25f, 1f), new Color(1f, 0.38f, 0.1f, 1f));

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 36f;
        shape.radius = 0.25f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1.2f, 1f, 0f));

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.07f;
        r.lengthScale = 1.8f;
        r.sortingOrder = 11;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!RaceCountdownController.RaceStarted || PartyCartGameOverlay.IsGamePaused) return;
        float impact = collision.relativeVelocity.magnitude;
        if (impact < 3.5f) return;

        float strength = Mathf.Clamp01((impact - 3.5f) / 18f);
        Vector3 localHit = transform.InverseTransformDirection(collision.GetContact(0).normal);
        collisionJoltRoll = Mathf.Clamp(collisionJoltRoll + localHit.x * strength * 7.5f, -9f, 9f);
        collisionJoltPitch = Mathf.Clamp(collisionJoltPitch + localHit.z * strength * 5.5f, -6f, 6f);
        if (PartyCartRaceCameraEffects.Instance != null)
        {
            PartyCartRaceCameraEffects.Instance.AddTrauma(strength * 0.42f);
            if (strength > 0.45f) PartyCartRaceCameraEffects.Instance.AddImpactFlash(strength * 0.45f);
        }
    }

    private void LateUpdate()
    {
        if (driver == null) return;

        int resetCount = recovery != null ? recovery.ResetCount : lastResetCount;
        bool teleported = (transform.position - lastPosition).sqrMagnitude > 25f || resetCount != lastResetCount;
        lastPosition = transform.position;
        lastResetCount = resetCount;

        if (teleported)
        {
            ClearTrails();
            currentPitch = currentRoll = currentYaw = 0f;
            collisionJoltPitch = collisionJoltRoll = 0f;
            hopTimer = squashTimer = boostSurge = 0f;
        }

        if (PartyCartGameOverlay.IsGamePaused) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (inventory == null) inventory = GetComponent<PartyCartRacerInventory>();

        bool raceActive = RaceCountdownController.RaceStarted && driver.enabled;
        bool stunned = inventory != null && inventory.IsStunned;
        bool drifting = raceActive && !stunned && driver.Drift != null && driver.Drift.IsDrifting;
        bool driftReady = drifting && driver.Drift.Ready;
        bool boosting = raceActive && !stunned && ((driver.Drift != null && driver.Drift.IsBoosting) || (inventory != null && inventory.IsTurboBoosting));

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        float forwardSpeed = body != null ? Vector3.Dot(body.linearVelocity, forward) : 0f;
        float maxSpeed = Mathf.Max(1f, driver.speed);
        float speed01 = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / maxSpeed);

        float throttle = raceActive && !stunned ? Input.GetAxis("Vertical") : 0f;
        float steering = raceActive && !stunned ? Input.GetAxis("Horizontal") : 0f;
        if (drifting) steering = driver.Drift.Steering(steering);

        bool grounded = CheckGrounded();
        if (!grounded)
        {
            airTime += dt;
        }
        else
        {
            if (!wasGrounded && airTime > 0.14f)
            {
                squashTimer = SquashDuration;
            }
            airTime = 0f;
        }
        wasGrounded = grounded;

        if (drifting && !wasDrifting)
        {
            hopTimer = HopDuration;
        }
        wasDrifting = drifting;

        bool emitWake = raceActive && !teleported && grounded && (speed01 >= 0.36f || boosting);
        SetWakeEmitting(driveWakeLeft, emitWake);
        SetWakeEmitting(driveWakeRight, emitWake);

        UpdateTrails(raceActive && !teleported, grounded, drifting, driftReady, boosting, speed01);

        if (boosting && !wasBoosting)
        {
            boostSurge = 1f;
            if (boostBurstParticles != null) boostBurstParticles.Emit(24);
        }
        wasBoosting = boosting;

        UpdateChassisSuspension(dt, raceActive, stunned, drifting, boosting, throttle, steering, forwardSpeed, speed01);
    }

    private void UpdateChassisSuspension(
        float dt,
        bool raceActive,
        bool stunned,
        bool drifting,
        bool boosting,
        float throttle,
        float steering,
        float forwardSpeed,
        float speed01)
    {
        if (!hasVisualRoot || visualRoot == null) return;

        // Yield position/rotation/scale cleanly while Bob-Omb stun hop & landing squash run in PartyCartRacerInventory.
        if (stunned || (inventory != null && inventory.IsVisualStunActive))
        {
            currentPitch = currentRoll = currentYaw = 0f;
            return;
        }

        boostSurge = Mathf.MoveTowards(boostSurge, 0f, dt * 3.2f);
        hopTimer = Mathf.Max(0f, hopTimer - dt);
        squashTimer = Mathf.Max(0f, squashTimer - dt);
        collisionJoltPitch = Mathf.MoveTowards(collisionJoltPitch, 0f, dt * 26f);
        collisionJoltRoll = Mathf.MoveTowards(collisionJoltRoll, 0f, dt * 32f);

        float targetPitch = 0f;
        float targetRoll = 0f;
        float targetYaw = 0f;

        if (raceActive)
        {
            // Squat / wheelie on acceleration & boost, nose-dive on braking
            if (boosting)
                targetPitch = -5.2f - boostSurge * 3.8f;
            else if (throttle > 0.1f)
                targetPitch = -2.4f * throttle * (1f - speed01 * 0.35f);
            else if (throttle < -0.1f || (forwardSpeed > 2f && throttle < 0f))
                targetPitch = 3.2f;

            // Body roll leaning into turns and deeper during drift
            float steerAuthority = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 4f);
            targetRoll = -steering * steerAuthority * (drifting ? 5.2f : 3.6f);

            // Tail-out yaw angle while drifting so slides look dynamic rather than rigid
            if (drifting && driver.Drift != null)
            {
                targetYaw = driver.Drift.Direction * 9.5f + steering * 2.5f;
            }
        }

        float blend = 1f - Mathf.Exp(-12f * dt);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, blend);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, blend);
        currentYaw = Mathf.Lerp(currentYaw, targetYaw, 1f - Mathf.Exp(-10f * dt));

        // Vertical motion: drift hop + landing squash + engine tremor
        float hopOffset = hopTimer > 0f ? Mathf.Sin((1f - hopTimer / HopDuration) * Mathf.PI) * 0.18f : 0f;
        float squashOffset = squashTimer > 0f ? -Mathf.Sin((1f - squashTimer / SquashDuration) * Mathf.PI) * 0.08f : 0f;

        bool revvingPreStart = !RaceCountdownController.RaceStarted && Input.GetAxisRaw("Vertical") > 0.1f;
        float vibeAmp = boosting ? 0.012f : revvingPreStart ? 0.010f : (speed01 > 0.15f ? 0.006f : 0.003f);
        float vibeFreq = boosting ? 54f : revvingPreStart ? 46f : 28f;
        float engineVibe = Mathf.Sin(Time.time * vibeFreq) * vibeAmp;

        visualRoot.localPosition = baseVisualPos + new Vector3(0f, hopOffset + squashOffset + engineVibe, 0f);
        visualRoot.localRotation = baseVisualRot * Quaternion.Euler(
            currentPitch + collisionJoltPitch,
            currentYaw,
            currentRoll + collisionJoltRoll
        );
    }

    private void UpdateTrails(bool active, bool grounded, bool drifting, bool driftReady, bool boosting, float speed01)
    {
        bool useCustomTrail = activeTrail != null && !activeTrail.IsDefault;
        Color primary = useCustomTrail ? activeTrail.EvaluatePrimary(Time.time) : BoostRibbonStart;
        Color secondary = useCustomTrail ? activeTrail.EvaluateSecondary(Time.time) : GoldReady;

        bool emitSkids = active && grounded && drifting && !boosting;
        Color skidStart = useCustomTrail
            ? (driftReady ? new Color(secondary.r, secondary.g, secondary.b, 0.95f) : new Color(primary.r, primary.g, primary.b, 0.88f))
            : (driftReady ? GoldReady : CyanCharging);
        Color skidEnd = new Color(skidStart.r, skidStart.g, skidStart.b, 0f);

        UpdateTrailColors(driftTrailLeft, emitSkids, skidStart, skidEnd);
        UpdateTrailColors(driftTrailRight, emitSkids, skidStart, skidEnd);

        bool emitRibbons = active && (boosting || speed01 >= 0.88f);
        Color ribbonStart = useCustomTrail
            ? (boosting ? new Color(primary.r, primary.g, primary.b, 0.88f) : new Color(secondary.r, secondary.g, secondary.b, 0.42f))
            : (boosting ? BoostRibbonStart : TopSpeedRibbonStart);
        Color ribbonEnd = useCustomTrail
            ? new Color(secondary.r, secondary.g, secondary.b, 0f)
            : (boosting ? BoostRibbonEnd : TopSpeedRibbonEnd);
        float ribbonWidth = boosting ? 0.22f : 0.13f;
        if (boostRibbonLeft != null) boostRibbonLeft.widthMultiplier = ribbonWidth;
        if (boostRibbonRight != null) boostRibbonRight.widthMultiplier = ribbonWidth;

        UpdateTrailColors(boostRibbonLeft, emitRibbons, ribbonStart, ribbonEnd);
        UpdateTrailColors(boostRibbonRight, emitRibbons, ribbonStart, ribbonEnd);

        if (useCustomTrail && boostBurstParticles != null)
        {
            var burstMain = boostBurstParticles.main;
            burstMain.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);
        }
    }

    private static void SetWakeEmitting(ParticleSystem ps, bool active)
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

    private static void UpdateTrailColors(TrailRenderer tr, bool emit, Color start, Color end)
    {
        if (tr == null) return;
        tr.emitting = emit;
        if (emit)
        {
            tr.startColor = start;
            tr.endColor = end;
        }
    }

    private void ClearTrails()
    {
        driftTrailLeft?.Clear();
        driftTrailRight?.Clear();
        boostRibbonLeft?.Clear();
        boostRibbonRight?.Clear();
        if (driveWakeLeft != null) driveWakeLeft.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (driveWakeRight != null) driveWakeRight.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private bool CheckGrounded()
    {
        if (bodyCollider == null || body == null) return true;
        Bounds bounds = bodyCollider.bounds;
        int count = Physics.RaycastNonAlloc(bounds.center, Vector3.down, groundHits, bounds.extents.y + 0.25f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (groundHits[i].collider.attachedRigidbody != body && Vector3.Dot(groundHits[i].normal, Vector3.up) > 0.55f)
                return true;
        }
        return false;
    }

    private void OnDisable()
    {
        ClearTrails();
        if (hasVisualRoot && visualRoot != null)
        {
            visualRoot.localPosition = baseVisualPos;
            visualRoot.localRotation = baseVisualRot;
        }
    }
}

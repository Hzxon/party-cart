using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Manages item box roulette, held power-ups, activation, active buffs (Turbo Boost & Shield),
/// and bomb hit stun for both Player and AI racers.
/// </summary>
[DisallowMultipleComponent, RequireComponent(typeof(RaceProgressTracker))]
public sealed class PartyCartRacerInventory : MonoBehaviour
{
    public PartyCartItemType HeldItem { get; private set; }
    public PartyCartItemType DisplayedRouletteItem { get; private set; }
    public bool IsRolling { get; private set; }
    public float RollProgress01 => IsRolling ? Mathf.Clamp01(1f - rollRemaining / PartyCartItemDatabase.RouletteDuration) : 0f;
    public bool HasItemReady => !IsRolling && HeldItem != PartyCartItemType.None;

    public float TurboRemaining { get; private set; }
    public bool IsTurboBoosting => TurboRemaining > 0f;
    public float Turbo01 => Mathf.Clamp01(TurboRemaining / PartyCartItemDatabase.TurboDuration);

    public float ShieldRemaining { get; private set; }
    public bool HasActiveShield => ShieldRemaining > 0f;
    public float Shield01 => Mathf.Clamp01(ShieldRemaining / PartyCartItemDatabase.ShieldDuration);

    public float StunRemaining { get; private set; }
    public bool IsStunned => StunRemaining > 0f;
    public bool IsVisualStunActive => IsStunned || stunRecoveryTimer > 0f;
    public float Stun01 => Mathf.Clamp01(StunRemaining / PartyCartItemDatabase.BombStunDuration);

    public string StatusMessage { get; private set; }
    public int ItemsCollected { get; private set; }
    public int ItemsUsed { get; private set; }
    public int ShieldsBroken { get; private set; }
    public int BombHitsDealt { get; private set; }

    public float SpeedMultiplier => IsStunned ? 0.12f : (IsTurboBoosting ? PartyCartItemDatabase.TurboSpeedMultiplier : 1f);
    public float AccelMultiplier => IsStunned ? 0.25f : (IsTurboBoosting ? PartyCartItemDatabase.TurboAccelMultiplier : 1f);

    public event Action<PartyCartItemType> ItemRolled;
    public event Action<PartyCartItemType> ItemActivated;

    private RaceProgressTracker tracker;
    private Rigidbody body;
    private FungsiGerak playerDriver;
    private AIController aiDriver;
    private CarController aiCar;
    private Transform visualRoot;
    private Vector3 baseVisualPosition;
    private Quaternion baseVisualRotation = Quaternion.identity;
    private Vector3 baseVisualScale = Vector3.one;
    private Quaternion stunTargetForwardRotation = Quaternion.identity;
    private Quaternion stunRecoveryStartRot = Quaternion.identity;
    private Vector3 stunEntryVelocity;
    private float stunElapsed;
    private float stunRecoveryTimer;
    private float shieldPopTimer;
    private bool wasVisualStunActive;

    private PartyCartItemType pendingItem;
    private float rollRemaining;
    private float aiUseDelay;
    private float aiItemHoldTimer;
    private float statusUntil;

    // 3D Shield visual objects
    private GameObject shieldVisualRoot;
    private Transform shieldOrbitRing;
    private bool shieldBoundsFitted;
    private ParticleSystem stunSmokeParticles;

    public bool IsPlayer => playerDriver != null || (tracker != null && tracker.playerLapManager != null);

    private bool CanControlRacer =>
        RaceCountdownController.RaceStarted &&
        !PartyCartGameOverlay.IsGamePaused &&
        tracker != null &&
        !tracker.HasFinished &&
        body != null &&
        !body.isKinematic;

    private void Awake()
    {
        tracker = GetComponent<RaceProgressTracker>();
        body = GetComponent<Rigidbody>();
        playerDriver = GetComponent<FungsiGerak>();
        aiDriver = GetComponent<AIController>();
        aiCar = GetComponent<CarController>();

        visualRoot = transform.Find("PotHeadVisual");
        if (visualRoot == null)
        {
            var firstMesh = GetComponentInChildren<MeshRenderer>();
            if (firstMesh != null && firstMesh.transform != transform)
            {
                Transform candidate = firstMesh.transform;
                while (candidate.parent != null && candidate.parent != transform)
                    candidate = candidate.parent;
                visualRoot = candidate;
            }
        }
        if (visualRoot != null)
        {
            baseVisualPosition = visualRoot.localPosition;
            baseVisualRotation = visualRoot.localRotation;
            baseVisualScale = visualRoot.localScale;
        }
        stunTargetForwardRotation = transform.rotation;

        BuildShieldAndStunVisuals();
    }

    private void BuildShieldAndStunVisuals()
    {
        shieldVisualRoot = new GameObject("PartyCart Shield Dome");
        shieldVisualRoot.transform.SetParent(transform, false);
        shieldVisualRoot.transform.localPosition = new Vector3(0f, 0.45f, 0f);

        GameObject hexSphere;
        var hexPrefab = Resources.Load<GameObject>("PartyCart/PF_Shield_Sphere");
        if (hexPrefab != null)
        {
            hexSphere = Instantiate(hexPrefab, shieldVisualRoot.transform, false);
            hexSphere.name = "PF_Shield_Sphere";
        }
        else
        {
            hexSphere = new GameObject("PF_Shield_Sphere");
            hexSphere.transform.SetParent(shieldVisualRoot.transform, false);
        }

        foreach (var col in hexSphere.GetComponentsInChildren<Collider>(true))
        {
            Destroy(col);
        }
        foreach (var r in hexSphere.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        hexSphere.transform.localPosition = Vector3.zero;
        hexSphere.transform.localRotation = Quaternion.identity;
        hexSphere.transform.localScale = new Vector3(5.25f, 4.55f, 5.25f);
        shieldOrbitRing = hexSphere.transform;

        shieldVisualRoot.SetActive(false);

        var sparkMat = Resources.Load<Material>("PartyCart/DriftSpark");
        // Stun daze smoke emitter (2x2 fluffy CFXR smoke puffs with fade, rotation & noise)
        Material cfxrSmokeMat = LoadCfxrSmokeMaterial() ?? Resources.Load<Material>("PartyCart/DriftSmoke") ?? sparkMat;
        if (cfxrSmokeMat != null)
        {
            var stunGo = new GameObject("Bomb Stun Smoke");
            stunGo.transform.SetParent(transform, false);
            stunGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            stunSmokeParticles = stunGo.AddComponent<ParticleSystem>();
            stunSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stunSmokeParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.28f, 0.28f, 0.32f, 0.85f);
            main.maxParticles = 36;

            var emission = stunSmokeParticles.emission;
            emission.rateOverTime = 24f;

            var shape = stunSmokeParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.38f;

            if (cfxrSmokeMat.name.Contains("smoke cloud"))
            {
                var texSheet = stunSmokeParticles.textureSheetAnimation;
                texSheet.enabled = true;
                texSheet.numTilesX = 2;
                texSheet.numTilesY = 2;
                texSheet.animation = ParticleSystemAnimationType.WholeSheet;
                texSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);
            }

            var size = stunSmokeParticles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.65f));

            var rot = stunSmokeParticles.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);

            var noise = stunSmokeParticles.noise;
            noise.enabled = true;
            noise.strength = 0.65f;
            noise.frequency = 1.4f;

            var col = stunSmokeParticles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.32f, 0.32f, 0.36f), 0f), new GradientColorKey(new Color(0.22f, 0.22f, 0.25f), 1f) },
                new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0.65f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var r = stunSmokeParticles.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = cfxrSmokeMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    private void Update()
    {
        if (Time.unscaledTime > statusUntil)
        {
            StatusMessage = null;
        }

        if (!CanControlRacer)
        {
            UpdateVisualStates(0f);
            return;
        }

        float dt = Time.deltaTime;
        StepTimers(dt);

        if (IsPlayer)
        {
            if (HasItemReady && !IsStunned &&
                (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift)))
            {
                TryUseItem();
            }
        }
        else if (aiDriver != null && HasItemReady && !IsStunned)
        {
            aiItemHoldTimer += dt;
            aiUseDelay -= dt;
            if (aiUseDelay <= 0f && ShouldAIUseItemNow())
            {
                TryUseItem();
            }
        }

        UpdateVisualStates(dt);
    }

    private void FixedUpdate()
    {
        if (!CanControlRacer) return;

        if (IsStunned && body != null && !body.isKinematic)
        {
            stunElapsed += Time.fixedDeltaTime;
            float decelT = Mathf.Clamp01(stunElapsed / 0.12f);
            float eased = 1f - (1f - decelT) * (1f - decelT);
            Vector3 desiredHoriz = Vector3.Lerp(stunEntryVelocity, stunEntryVelocity * 0.12f, eased);
            body.linearVelocity = new Vector3(desiredHoriz.x, body.linearVelocity.y, desiredHoriz.z);

            body.angularVelocity = Vector3.zero;
            Quaternion nextRot = Quaternion.RotateTowards(body.rotation, stunTargetForwardRotation, 360f * Time.fixedDeltaTime);
            body.MoveRotation(nextRot);
            transform.rotation = nextRot;
            return;
        }

        // Give AI karts a direct physical surge during Turbo Boost so WheelColliders accelerate crisply
        if (!IsPlayer && IsTurboBoosting && body != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float currentSpeed = Vector3.Dot(body.linearVelocity, forward);
            if (currentSpeed < 24f)
            {
                body.AddForce(forward * 14f, ForceMode.Acceleration);
            }
        }
    }

    public void StepTimers(float dt)
    {
        if (dt <= 0f) return;

        if (TurboRemaining > 0f)
        {
            TurboRemaining = Mathf.Max(0f, TurboRemaining - dt);
        }

        if (ShieldRemaining > 0f)
        {
            ShieldRemaining = Mathf.Max(0f, ShieldRemaining - dt);
        }

        if (StunRemaining > 0f)
        {
            StunRemaining = Mathf.Max(0f, StunRemaining - dt);
            if (StunRemaining <= 0f)
            {
                if (body != null && !body.isKinematic)
                {
                    body.angularVelocity = Vector3.zero;
                    body.rotation = stunTargetForwardRotation;
                }
                transform.rotation = stunTargetForwardRotation;
                stunRecoveryTimer = 0.18f;
                stunRecoveryStartRot = visualRoot != null ? visualRoot.localRotation : baseVisualRotation;
            }
        }

        if (stunRecoveryTimer > 0f)
        {
            stunRecoveryTimer = Mathf.Max(0f, stunRecoveryTimer - dt);
        }

        if (shieldPopTimer > 0f)
        {
            shieldPopTimer = Mathf.Max(0f, shieldPopTimer - dt);
        }

        if (IsRolling)
        {
            rollRemaining -= dt;
            int cycleIndex = Mathf.FloorToInt((PartyCartItemDatabase.RouletteDuration - Mathf.Max(0f, rollRemaining)) * 13f);
            var all = PartyCartItemDatabase.AllItems;
            DisplayedRouletteItem = all[((cycleIndex % all.Length) + all.Length) % all.Length];

            if (rollRemaining <= 0f)
            {
                IsRolling = false;
                rollRemaining = 0f;
                HeldItem = pendingItem;
                DisplayedRouletteItem = HeldItem;
                pendingItem = PartyCartItemType.None;
                float diffDelayMult = PartyCartEconomy.Difficulty == PartyCartDifficulty.Rookie ? 1.45f
                    : PartyCartEconomy.Difficulty == PartyCartDifficulty.Master ? 0.6f : 1.0f;
                aiUseDelay = UnityEngine.Random.Range(0.4f, 1.0f) * diffDelayMult;
                aiItemHoldTimer = 0f;
                SetStatus("GOT " + PartyCartItemDatabase.GetDisplayName(HeldItem) + "!", 1.4f);
                ItemRolled?.Invoke(HeldItem);
            }
        }
    }

    private void FitShieldToVehicleBounds()
    {
        shieldBoundsFitted = true;
        if (shieldVisualRoot == null || shieldOrbitRing == null) return;

        Transform searchRoot = visualRoot != null ? visualRoot : transform;
        var filters = searchRoot.GetComponentsInChildren<MeshFilter>(false);
        bool hasAny = false;
        Bounds localBounds = default;
        Matrix4x4 invRoot = transform.worldToLocalMatrix;

        for (int i = 0; i < filters.Length; i++)
        {
            var mf = filters[i];
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.transform.IsChildOf(shieldVisualRoot.transform)) continue;
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;

            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 toRoot = invRoot * mf.transform.localToWorldMatrix;
            Vector3 c = mb.center;
            Vector3 e = mb.extents;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = toRoot.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                        if (!hasAny)
                        {
                            localBounds = new Bounds(corner, Vector3.zero);
                            hasAny = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(corner);
                        }
                    }
                }
            }
        }

        if (!hasAny)
        {
            shieldVisualRoot.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            shieldOrbitRing.localScale = new Vector3(5.35f, 4.65f, 5.35f);
            return;
        }

        Vector3 ext = localBounds.extents;
        float horizCornerRadius = Mathf.Sqrt(ext.x * ext.x + ext.z * ext.z);
        float xzScale = Mathf.Clamp(Mathf.Max(5.25f, horizCornerRadius * 2.85f), 5.25f, 7.0f);
        float yScale = Mathf.Clamp(Mathf.Max(4.55f, Mathf.Max(ext.y * 2.85f, xzScale * 0.85f)), 4.55f, 6.0f);

        shieldVisualRoot.transform.localPosition = new Vector3(localBounds.center.x, localBounds.center.y + 0.08f, localBounds.center.z);
        shieldOrbitRing.localScale = new Vector3(xzScale, yScale, xzScale);
    }

    private void UpdateVisualStates(float dt)
    {
        if (shieldVisualRoot != null)
        {
            bool showShield = HasActiveShield && CanControlRacer;
            if (shieldVisualRoot.activeSelf != showShield)
            {
                shieldVisualRoot.SetActive(showShield);
            }
            if (showShield)
            {
                if (!shieldBoundsFitted)
                {
                    FitShieldToVehicleBounds();
                }
                if (shieldPopTimer > 0f)
                {
                    float t = 1f - Mathf.Clamp01(shieldPopTimer / 0.22f);
                    float scale = t < 0.7f
                        ? Mathf.Lerp(0.25f, 1.12f, t / 0.7f)
                        : Mathf.Lerp(1.12f, 1f, (t - 0.7f) / 0.3f);
                    shieldVisualRoot.transform.localScale = Vector3.one * scale;
                }
                else
                {
                    shieldVisualRoot.transform.localScale = Vector3.one;
                }
                if (shieldOrbitRing != null)
                {
                    shieldOrbitRing.Rotate(0f, 28f * dt, 0f, Space.Self);
                }
            }
        }

        if (stunSmokeParticles != null)
        {
            if (IsStunned && CanControlRacer)
            {
                if (!stunSmokeParticles.isEmitting) stunSmokeParticles.Play();
            }
            else
            {
                if (stunSmokeParticles.isEmitting) stunSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (visualRoot != null)
        {
            if (IsStunned && CanControlRacer)
            {
                wasVisualStunActive = true;
                float progress = 1f - Mathf.Clamp01(StunRemaining / PartyCartItemDatabase.BombStunDuration);
                float hopY = Mathf.Sin(progress * Mathf.PI) * 1.05f;
                float eased = 1f - Mathf.Pow(1f - progress, 1.45f);
                float spinYaw = eased * 720f;
                float tiltRoll = Mathf.Sin(progress * Mathf.PI * 2f) * 16f * (1f - progress * 0.35f);
                float stretch = Mathf.Sin(progress * Mathf.PI) * 0.08f;

                visualRoot.localPosition = baseVisualPosition + new Vector3(0f, hopY, 0f);
                visualRoot.localRotation = baseVisualRotation * Quaternion.Euler(0f, spinYaw, tiltRoll);
                visualRoot.localScale = new Vector3(
                    baseVisualScale.x * (1f - stretch * 0.4f),
                    baseVisualScale.y * (1f + stretch),
                    baseVisualScale.z * (1f - stretch * 0.4f));
            }
            else if (stunRecoveryTimer > 0f && CanControlRacer)
            {
                wasVisualStunActive = true;
                float recT = 1f - Mathf.Clamp01(stunRecoveryTimer / 0.18f);
                float squash = Mathf.Sin(recT * Mathf.PI) * 0.22f;
                visualRoot.localPosition = baseVisualPosition + new Vector3(0f, -squash * 0.28f, 0f);
                visualRoot.localRotation = Quaternion.Slerp(stunRecoveryStartRot, baseVisualRotation, 1f - Mathf.Pow(1f - recT, 2f));
                visualRoot.localScale = new Vector3(
                    baseVisualScale.x * (1f + squash * 0.65f),
                    baseVisualScale.y * (1f - squash),
                    baseVisualScale.z * (1f + squash * 0.65f));
            }
            else if (wasVisualStunActive)
            {
                wasVisualStunActive = false;
                visualRoot.localPosition = baseVisualPosition;
                visualRoot.localRotation = baseVisualRotation;
                visualRoot.localScale = baseVisualScale;
            }
        }
    }

    private bool ShouldAIUseItemNow()
    {
        if (aiCar != null && Mathf.Abs(aiCar.CurrentSteerAngle) > 22f)
        {
            // Jangan gunakan item saat mobil sedang belok sangat tajam
            return false;
        }

        switch (HeldItem)
        {
            case PartyCartItemType.BobOmb:
                return ShouldAIFireBobOmb();

            case PartyCartItemType.TurboBoost:
                return ShouldAIUseTurboBoost();

            case PartyCartItemType.Shield:
                return ShouldAIUseShield();

            default:
                return false;
        }
    }

    private bool ShouldAIFireBobOmb()
    {
        bool isMaster = PartyCartEconomy.Difficulty == PartyCartDifficulty.Master;
        float maxRange = isMaster ? 72f : 60f;
        bool sawShieldedTargetAhead = false;

        // 1. Cek apakah ada lawan di depan dalam jangkauan tembak yang akurat
        if (RaceManager.Instance != null)
        {
            Vector3 myPos = transform.position;
            Vector3 forward = transform.forward;
            var racers = RaceManager.Instance.Racers;
            for (int i = 0; i < racers.Count; i++)
            {
                var other = racers[i];
                if (other == null || other == tracker || other.HasFinished) continue;

                Vector3 toOther = other.transform.position - myPos;
                float forwardDist = Vector3.Dot(toOther, forward);
                bool inForwardCone = forwardDist > 5f && forwardDist < maxRange && Vector3.Angle(forward, toOther) < 55f;
                bool aheadByProgress = tracker != null && other.GetProgress() > tracker.GetProgress() && toOther.sqrMagnitude <= (maxRange + 5f) * (maxRange + 5f);

                if (inForwardCone || aheadByProgress)
                {
                    if (isMaster)
                    {
                        var otherInv = other.GetComponent<PartyCartRacerInventory>();
                        if (otherInv != null && otherInv.HasActiveShield && aiItemHoldTimer < 5.0f)
                        {
                            sawShieldedTargetAhead = true;
                            continue; // Master AI menahan roket sampai shield target habis!
                        }
                    }
                    return true;
                }
            }
        }

        if (isMaster && sawShieldedTargetAhead && aiItemHoldTimer < 5.5f)
            return false;

        // 2. Jika sudah memegang roket lebih dari batas tahan, jangan simpan terlalu lama
        if (aiItemHoldTimer > (isMaster ? 7.5f : 6.5f))
        {
            return true;
        }

        return false;
    }

    private bool ShouldAIUseTurboBoost()
    {
        bool isMaster = PartyCartEconomy.Difficulty == PartyCartDifficulty.Master;
        // Master AI merangkai Turbo tepat SETELAH boost pad habis (tidak tumpang tindih) dan hanya di trek lurus
        if (isMaster && IsTurboBoosting)
            return false;

        float maxSteer = isMaster ? 9f : 12f;
        if (aiCar != null && Mathf.Abs(aiCar.CurrentSteerAngle) > maxSteer)
            return false;

        return true;
    }

    private bool ShouldAIUseShield()
    {
        bool isMaster = PartyCartEconomy.Difficulty == PartyCartDifficulty.Master;

        // 1. Reaksi anti-roket instan (khusus Master & juga refleks dekat): blok roket homing yang mengarah ke kart ini!
        var rockets = PartyCartBobOmbProjectile.ActiveRockets;
        float threatRadius = isMaster ? 26f : 13f;
        for (int i = 0; i < rockets.Count; i++)
        {
            var r = rockets[i];
            if (r == null || !r.IsActiveThreat || r.Owner == this) continue;
            Vector3 toMe = transform.position - r.transform.position;
            float distSq = toMe.sqrMagnitude;
            if (distSq > threatRadius * threatRadius) continue;

            if (r.LockedTarget == tracker || Vector3.Dot(r.Velocity.normalized, toMe.normalized) > 0.45f)
            {
                return true;
            }
        }

        if (isMaster)
        {
            // Master AI menyimpan shield untuk ancaman nyata: hanya aktifkan saat duel dekat dengan musuh yg pegang roket, atau setelah 8.5 dtk
            if (aiItemHoldTimer > 8.5f) return true;

            if (RaceManager.Instance != null)
            {
                Vector3 myPos = transform.position;
                var racers = RaceManager.Instance.Racers;
                for (int i = 0; i < racers.Count; i++)
                {
                    var other = racers[i];
                    if (other == null || other == tracker || other.HasFinished) continue;
                    if (Vector3.Distance(myPos, other.transform.position) < 10f)
                    {
                        var otherInv = other.GetComponent<PartyCartRacerInventory>();
                        if (otherInv != null && otherInv.HeldItem == PartyCartItemType.BobOmb)
                            return true;
                    }
                }
            }
            return false;
        }

        // Rookie / Pro: aktifkan jika ada lawan dekat (14m) atau setelah 2.5 detik
        if (aiItemHoldTimer > 2.5f) return true;

        if (RaceManager.Instance != null)
        {
            Vector3 myPos = transform.position;
            var racers = RaceManager.Instance.Racers;
            for (int i = 0; i < racers.Count; i++)
            {
                var other = racers[i];
                if (other == null || other == tracker || other.HasFinished) continue;

                if (Vector3.Distance(myPos, other.transform.position) < 14f)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool TryCollectItemBox(PartyCartItemType? forcedItem = null)
    {
        if (!CanControlRacer || IsRolling || HeldItem != PartyCartItemType.None)
        {
            return false;
        }

        int rank = 1;
        int total = 4;
        if (RaceManager.Instance != null)
        {
            var ranking = RaceManager.Instance.GetRanking();
            total = Mathf.Max(1, ranking.Count);
            int idx = ranking.IndexOf(tracker);
            if (idx >= 0) rank = idx + 1;
        }

        pendingItem = forcedItem ?? PartyCartItemDatabase.RollItemForRank(rank, total, UnityEngine.Random.value);
        IsRolling = true;
        rollRemaining = PartyCartItemDatabase.RouletteDuration;
        DisplayedRouletteItem = PartyCartItemDatabase.AllItems[0];
        ItemsCollected++;
        return true;
    }

    public void GrantItemImmediate(PartyCartItemType item)
    {
        if (item == PartyCartItemType.None) return;
        IsRolling = false;
        rollRemaining = 0f;
        pendingItem = PartyCartItemType.None;
        HeldItem = item;
        DisplayedRouletteItem = item;
        aiUseDelay = 0.5f;
        aiItemHoldTimer = 0f;
        ItemRolled?.Invoke(item);
    }

    public bool TryUseItem()
    {
        if (!HasItemReady || !CanControlRacer || IsStunned)
        {
            return false;
        }

        PartyCartItemType item = HeldItem;
        HeldItem = PartyCartItemType.None;
        DisplayedRouletteItem = PartyCartItemType.None;
        ItemsUsed++;

        switch (item)
        {
            case PartyCartItemType.TurboBoost:
                ApplyTurboBoost(PartyCartItemDatabase.TurboDuration, "TURBO BOOST ACTIVE!");
                break;

            case PartyCartItemType.Shield:
                ShieldRemaining = PartyCartItemDatabase.ShieldDuration;
                shieldPopTimer = 0.22f;
                FitShieldToVehicleBounds();
                SpawnOneShotVfx("PartyCart/VFX/CFXR_Shield_Flash", transform.position + Vector3.up * 0.65f, 1.35f);
                SetStatus("KART SHIELD ACTIVE!", 1.5f);
                break;

            case PartyCartItemType.BobOmb:
                Vector3 vel = body != null ? body.linearVelocity : Vector3.zero;
                PartyCartBobOmbProjectile.Throw(this, transform.position, transform.rotation, vel);
                SetStatus("HOMING ROCKET LAUNCHED!", 1.4f);
                break;
        }

        ItemActivated?.Invoke(item);
        return true;
    }

    /// <summary>Triggers a floor Boost Pad surge without consuming any held item.</summary>
    public void TriggerPadBoost(float durationSeconds = 1.75f)
    {
        if (!CanControlRacer || IsStunned) return;
        ApplyTurboBoost(Mathf.Max(0.4f, durationSeconds), IsPlayer ? "BOOST PAD!" : null);
        if (IsPlayer) PartyCartUISfxManager.PlayPrimary();
    }

    private void ApplyTurboBoost(float durationSeconds, string statusText)
    {
        TurboRemaining = Mathf.Max(TurboRemaining, durationSeconds);
        if (body != null && !body.isKinematic)
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float currentSpeed = Vector3.Dot(body.linearVelocity, forward);
            float minBoostSpeed = playerDriver != null
                ? playerDriver.speed * PartyCartItemDatabase.TurboSpeedMultiplier * 0.9f
                : 20f;
            if (currentSpeed < minBoostSpeed)
            {
                body.AddForce(forward * Mathf.Max(3.5f, minBoostSpeed - currentSpeed), ForceMode.VelocityChange);
            }
        }
        if (!string.IsNullOrEmpty(statusText)) SetStatus(statusText, 1.4f);
    }

    public bool ApplyBombHit(PartyCartRacerInventory attacker)
    {
        if (tracker != null && tracker.HasFinished) return false;

        if (attacker != null && attacker != this)
        {
            attacker.BombHitsDealt++;
        }

        if (HasActiveShield)
        {
            ShieldRemaining = 0f;
            ShieldsBroken++;
            SpawnOneShotVfx("PartyCart/VFX/CFXR_Shield_Impact", transform.position + Vector3.up * 0.65f, 1.45f);
            SpawnOneShotVfx("PartyCart/VFX/CFXR_Shield_Flash", transform.position + Vector3.up * 0.65f, 1.4f);
            if (IsPlayer)
            {
                PartyCartRaceCameraEffects.Instance?.AddTrauma(0.32f);
            }
            SetStatus("SHIELD BLOCKED EXPLOSION!", 1.6f);
            return false;
        }

        TurboRemaining = 0f;
        playerDriver?.Drift?.CancelAll();
        stunTargetForwardRotation = GetTrackForwardRotation();
        StunRemaining = PartyCartItemDatabase.BombStunDuration;
        stunElapsed = 0f;
        stunRecoveryTimer = 0f;
        stunEntryVelocity = body != null && !body.isKinematic
            ? Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up)
            : Vector3.zero;

        if (body != null && !body.isKinematic)
        {
            body.angularVelocity = Vector3.zero;
        }

        SetStatus("TERKENA LEDAKAN ROKET!", 1.4f);
        return true;
    }

    private Quaternion GetTrackForwardRotation()
    {
        if (WaypointManager.Instance != null && WaypointManager.Instance.waypoints.Count >= 3 && tracker != null)
        {
            Waypoint wp0 = WaypointManager.Instance.GetWaypoint(tracker.currentWaypointIndex);
            Waypoint wp1 = WaypointManager.Instance.GetWaypoint((tracker.currentWaypointIndex + 1) % WaypointManager.Instance.waypoints.Count);
            if (wp0 != null && wp1 != null)
            {
                Vector3 dir = Vector3.ProjectOnPlane(wp1.transform.position - wp0.transform.position, Vector3.up);
                if (dir.sqrMagnitude > 0.001f)
                {
                    return Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }
        }
        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
        return Quaternion.LookRotation(flatForward.normalized, Vector3.up);
    }

    public void ClearAll(bool keepHeldItem = false)
    {
        TurboRemaining = 0f;
        ShieldRemaining = 0f;
        StunRemaining = 0f;
        stunRecoveryTimer = 0f;
        shieldPopTimer = 0f;
        wasVisualStunActive = false;
        if (visualRoot != null)
        {
            visualRoot.localPosition = baseVisualPosition;
            visualRoot.localRotation = baseVisualRotation;
            visualRoot.localScale = baseVisualScale;
        }
        if (!keepHeldItem)
        {
            IsRolling = false;
            rollRemaining = 0f;
            pendingItem = PartyCartItemType.None;
            HeldItem = PartyCartItemType.None;
            DisplayedRouletteItem = PartyCartItemType.None;
        }
        UpdateVisualStates(0f);
    }

    private static Material LoadCfxrSmokeMaterial()
    {
        var smokePrefab = Resources.Load<GameObject>("PartyCart/CFXR_Smoke");
        if (smokePrefab == null) return null;
        var psr = smokePrefab.GetComponentInChildren<ParticleSystemRenderer>(true);
        return psr != null ? psr.sharedMaterial : null;
    }

    private static void SpawnOneShotVfx(string resourcePath, Vector3 worldPos, float scale)
    {
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null) return;
        CartoonFX.CFXR_Effect.GlobalDisableCameraShake = true;
        var instance = Instantiate(prefab, worldPos, Quaternion.identity);
        instance.transform.localScale = Vector3.one * scale;
        foreach (var fx in instance.GetComponentsInChildren<CartoonFX.CFXR_Effect>(true))
        {
            fx.clearBehavior = CartoonFX.CFXR_Effect.ClearBehavior.None;
            if (fx.cameraShake != null) fx.cameraShake.enabled = false;
        }
        foreach (var ps in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Play(true);
        }
        Destroy(instance, 1.8f);
    }

    private void SetStatus(string message, float seconds)
    {
        StatusMessage = message;
        statusUntil = Time.unscaledTime + seconds;
    }

    private void OnDisable()
    {
        if (visualRoot != null)
        {
            visualRoot.localPosition = baseVisualPosition;
            visualRoot.localRotation = baseVisualRotation;
            visualRoot.localScale = baseVisualScale;
        }
        if (shieldVisualRoot != null) shieldVisualRoot.SetActive(false);
    }
}

using UnityEngine;

[RequireComponent(typeof(CarController))]
[RequireComponent(typeof(RaceProgressTracker))]
public class AIController : MonoBehaviour
{
    private CarController car;
    private RaceProgressTracker progress;
    private PartyCartRacerInventory inventory;
    private static readonly float[] MasterDodgeLaneMultipliers = { -1f, -0.66f, -0.33f, 0f, 0.33f, 0.66f, 1f };

    private enum AIState
    {
        Driving,
        Recovering
    }

    private AIState state = AIState.Driving;

    private Waypoint targetWaypoint;

    [Header("Driving")]
    public float baseTargetSpeed = 24f;
    public float speedVariance = 1.5f;
    public float lookAheadDistance = 9f;
    public float laneOffset;

    [Header("Smart Racing & Rubber Banding")]
    public bool enableRubberBanding = true;
    [Range(0f, 0.4f)]
    public float maxCatchUpBoost = 0.18f;
    [Range(0f, 0.3f)]
    public float maxLeadingSlowdown = 0.08f;

    [Header("Overtaking & Slipstream")]
    public float overtakeResponsiveness = 5.5f;
    public float draftingDistanceMin = 3f;
    public float draftingDistanceMax = 14f;
    public float draftingBoostSpeed = 1.5f;
    public bool IsDrafting { get; private set; }

    [Header("Steering")]
    public float steeringSensitivity = 1f;
    public float maxSteeringAtHighSpeed = 0.65f;

    [Header("Corner Speed")]
    public float corneringSlowdownAngle = 40f;
    public float minimumCornerSpeedFactor = 0.35f;

    [Header("Recovery")]
    public LayerMask obstacleMask;
    public float sensorDistance = 1.8f;
    public float sensorOffset = 0.45f;
    public float stuckSpeedThreshold = 1f;
    public float stuckTime = 0.7f;
    public float reverseDuration = 1.1f;
    public float reverseThrottle = -0.6f;

    private float personalTargetSpeed;
    private float stuckTimer;
    private float recoveryTimer;
    private float reverseSteering;

    private bool leftBlocked;
    private bool centerBlocked;
    private bool rightBlocked;
    private bool centerBlockedByRacer;
    private float avoidanceLane;
    private float committedLane;
    private float dodgeReactionChance = 0.72f;
    private float boostPadSeekChance = 0.78f;
    private float itemBoxSeekChance = 0.45f;
    private bool isMasterDifficulty;
    private float dodgeMaxLane = 2.35f;
    private float nextDodgeScanTime;
    private float dodgeCommitUntil;
    private float dodgeCooldownUntil;
    private float padSeekCooldownUntil;
    private float lastSteering;
    private readonly RaycastHit[] sensorHits = new RaycastHit[24];
    private readonly RaycastHit[] recoveryGroundHits = new RaycastHit[8];
    private readonly Collider[] recoveryOverlaps = new Collider[64];
    private BoxCollider chassis;
    private int recoveryAttempts;
    private int lastProgressIndex;
    public int RecoveryResets { get; private set; }

    void Awake()
    {
        car = GetComponent<CarController>();
        progress = GetComponent<RaceProgressTracker>();
        chassis = GetComponent<BoxCollider>();
        inventory = GetComponent<PartyCartRacerInventory>();
        avoidanceLane = laneOffset;
        committedLane = laneOffset;
        var extrude = FindAnyObjectByType<UnityEngine.Splines.SplineExtrude>();
        dodgeMaxLane = extrude != null && extrude.Radius > 14f ? 5.2f : 2.35f;
    }

    void Start()
    {
        ApplyDifficultyAndPersonality();
        // Keep default lane offset close to the road centerline so AI never hugs side fences on turns
        if (Mathf.Abs(laneOffset) > 0.65f)
        {
            laneOffset = Mathf.Clamp(laneOffset, -0.65f, 0.65f);
        }
        else if (Mathf.Abs(laneOffset) < 0.05f)
        {
            int hash = Mathf.Abs(gameObject.name.GetHashCode());
            float[] safeCenterOffsets = { -0.45f, 0f, 0.45f };
            laneOffset = safeCenterOffsets[hash % safeCenterOffsets.Length];
        }
        avoidanceLane = laneOffset;
        committedLane = laneOffset;
        var extrude = FindAnyObjectByType<UnityEngine.Splines.SplineExtrude>();
        dodgeMaxLane = extrude != null && extrude.Radius > 14f ? 5.2f : 2.35f;
    }

    private void ApplyDifficultyAndPersonality()
    {
        PartyCartDifficulty diff = PartyCartEconomy.Difficulty;
        isMasterDifficulty = diff == PartyCartDifficulty.Master;
        float tierBaseSpeed;
        float tierTorqueMult;
        float tierAccel;
        float tierGrip;
        float scalingWeight;
        switch (diff)
        {
            case PartyCartDifficulty.Rookie:
                tierBaseSpeed = 26.8f;
                tierTorqueMult = 1.0f;
                tierAccel = 8.5f;
                tierGrip = 11.5f;
                minimumCornerSpeedFactor = 0.56f;
                maxCatchUpBoost = 0.10f;
                maxLeadingSlowdown = 0.14f;
                overtakeResponsiveness = 5.5f;
                draftingBoostSpeed = 1.5f;
                dodgeReactionChance = 0.58f;
                boostPadSeekChance = 0.58f;
                itemBoxSeekChance = 0.35f;
                scalingWeight = 0.45f;
                break;
            case PartyCartDifficulty.Master:
                // Expert / Master AI: sharp apex racing lines, 7-lane obstacle threading, proactive item & boost hunting, and crisp overtaking.
                tierBaseSpeed = 35.0f;
                tierTorqueMult = 1.52f;
                tierAccel = 14.5f;
                tierGrip = 18.0f;
                minimumCornerSpeedFactor = 0.78f;
                maxCatchUpBoost = 0.22f;
                maxLeadingSlowdown = 0.04f;
                overtakeResponsiveness = 10.0f;
                draftingBoostSpeed = 2.6f;
                dodgeReactionChance = 0.96f;
                boostPadSeekChance = 0.96f;
                itemBoxSeekChance = 0.92f;
                scalingWeight = 0.22f;
                break;
            default: // Pro
                tierBaseSpeed = 30.2f;
                tierTorqueMult = 1.20f;
                tierAccel = 11.0f;
                tierGrip = 13.5f;
                minimumCornerSpeedFactor = 0.65f;
                maxCatchUpBoost = 0.15f;
                maxLeadingSlowdown = 0.10f;
                overtakeResponsiveness = 6.5f;
                draftingBoostSpeed = 1.8f;
                dodgeReactionChance = 0.72f;
                boostPadSeekChance = 0.78f;
                itemBoxSeekChance = 0.60f;
                scalingWeight = 0.35f;
                break;
        }

        maxSteeringAtHighSpeed = isMasterDifficulty ? 0.96f : 0.92f;

        // Adaptive scaling: Master stays fierce even against upgraded karts while still beatable by skilled maxed racers.
        var playerChoice = PartyCartCharacterVehicleApplier.GetSelectedCharacterOption();
        float playerAdv = PartyCartEconomy.GetPlayerSpeedAdvantageRatio(playerChoice);
        float adaptiveScale = Mathf.Clamp(1f + playerAdv * scalingWeight, 1f, 1.18f);

        // 3 distinct AI roles: The Rival (103%), The Contender (100%), Pack Rookie (96%)
        var allAIs = FindObjectsByType<AIController>(FindObjectsInactive.Exclude);
        System.Array.Sort(allAIs, (a, b) => string.CompareOrdinal(a.gameObject.name, b.gameObject.name));
        int myIndex = System.Array.IndexOf(allAIs, this);
        if (myIndex < 0) myIndex = Mathf.Abs(gameObject.name.GetHashCode());

        float[] roleMultipliers = isMasterDifficulty ? new[] { 1.04f, 1.01f, 0.98f } : new[] { 1.03f, 1.00f, 0.96f };
        float roleMult = roleMultipliers[myIndex % roleMultipliers.Length];

        float speedCap = isMasterDifficulty ? 38.0f : 36.2f;
        personalTargetSpeed = Mathf.Clamp(tierBaseSpeed * adaptiveScale * roleMult + Random.Range(-0.25f, 0.25f), 22f, speedCap);
        if (car != null)
        {
            car.maxMotorTorque = 1800f * tierTorqueMult * adaptiveScale * roleMult;
            car.arcadeAcceleration = tierAccel * adaptiveScale * roleMult;
            car.arcadeLateralGrip = tierGrip;
        }
    }

    void FixedUpdate()
    {
        if (WaypointManager.Instance == null || WaypointManager.Instance.waypoints.Count < 3 ||
            !RaceCountdownController.RaceStarted || progress.HasFinished)
        {
            car.Move(0f, 0f, 1f);
            return;
        }
        if (inventory == null) inventory = GetComponent<PartyCartRacerInventory>();
        if (inventory != null && inventory.IsStunned)
        {
            stuckTimer = 0f;
            car.Move(0f, 0f, 1f);
            return;
        }
        if (lastProgressIndex != progress.currentWaypointIndex)
        {
            lastProgressIndex = progress.currentWaypointIndex;
            recoveryAttempts = 0;
        }

        switch (state)
        {
            case AIState.Driving:
                targetWaypoint = GetLookAheadWaypoint();
                DetectObstacle();
                Drive();
                break;

            case AIState.Recovering:
                Recover();
                break;
        }
    }

    // =====================================================
    // LOOK AHEAD WAYPOINT
    // =====================================================

    Waypoint GetLookAheadWaypoint()
    {
        int index = progress.currentWaypointIndex;

        Vector3 lastPosition = transform.position;
        float travelled = 0f;

        Waypoint selected =
            WaypointManager.Instance.GetWaypoint(index);

        int visited = 0;
        // Keep look-ahead tight so AI follows the road curvature instead of cutting across fences
        float maxLookAhead = Mathf.Clamp(lookAheadDistance, 7f, 10.5f);
        while (travelled < maxLookAhead && visited++ < WaypointManager.Instance.waypoints.Count)
        {
            Waypoint wp =
                WaypointManager.Instance.GetWaypoint(index);

            if (wp == null) break;

            travelled += Vector3.Distance(
                lastPosition,
                wp.transform.position
            );

            lastPosition = wp.transform.position;
            selected = wp;

            index =
                (index + 1) %
                WaypointManager.Instance.waypoints.Count;
        }

        return selected;
    }

    // =====================================================
    // DRIVING
    // =====================================================

    void Drive()
    {
        if (targetWaypoint == null) return;

        Vector3 tangent = targetWaypoint.next != null
            ? targetWaypoint.next.transform.position - targetWaypoint.transform.position
            : transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, tangent.normalized);
        float preferred = ChooseLane(targetWaypoint.transform.position, side);

        float laneShiftSpeed = (centerBlocked && centerBlockedByRacer)
            ? overtakeResponsiveness * 1.35f
            : (isMasterDifficulty ? 9.5f : 5f);
        avoidanceLane = Mathf.MoveTowards(avoidanceLane, preferred, laneShiftSpeed * Time.fixedDeltaTime);
        Vector3 targetPosition = targetWaypoint.transform.position + side * avoidanceLane;
        Vector3 localTarget = transform.InverseTransformPoint(targetPosition);

        float angle =
            Mathf.Atan2(localTarget.x, localTarget.z) * Mathf.Rad2Deg;

        float distanceSquared = Mathf.Max(1f, localTarget.x * localTarget.x + localTarget.z * localTarget.z);
        float requestedAngle = Mathf.Atan2(2f * car.Wheelbase * localTarget.x, distanceSquared) * Mathf.Rad2Deg;
        float steering = Mathf.Clamp(requestedAngle / Mathf.Max(1f, car.GetSteeringLimit()) * steeringSensitivity, -1f, 1f);

        float speed = car.GetSpeed(); // m/s

        float steeringLimit =
            Mathf.Lerp(
                1f,
                maxSteeringAtHighSpeed,
                Mathf.Clamp01(speed / 22f)
            );

        steering *= steeringLimit;
        steering = Mathf.Clamp(steering, -1f, 1f);
        lastSteering = steering;

        float targetSpeed = CalculateTargetSpeed(angle, out bool isStraightSection);

        // Slipstream / drafting on straights and gentle curves
        if (isStraightSection && CheckDrafting(out float draftBonus))
        {
            targetSpeed += draftBonus;
            IsDrafting = true;
        }
        else
        {
            IsDrafting = false;
        }

        // If blocked in front: brake for walls/fences, or keep overtake momentum if passing a racer
        if (centerBlocked)
        {
            if (!centerBlockedByRacer || (leftBlocked && rightBlocked))
            {
                targetSpeed = Mathf.Min(targetSpeed, isMasterDifficulty ? 14f : 11f);
            }
            else
            {
                targetSpeed = Mathf.Min(targetSpeed, isMasterDifficulty ? 29f : 22f);
            }
        }

        float throttle = 0f;
        float brake = 0f;

        if (speed < targetSpeed)
        {
            throttle =
                Mathf.Clamp01((targetSpeed - speed) / 1.8f);
        }
        else
        {
            brake =
                Mathf.Clamp01((speed - targetSpeed) / 3.0f);
        }

        // ========= ANTI SLIDE & CORNER SAFETY =========
        float steeringAmount = Mathf.Abs(steering);

        // Keep strong corner exit power while CarController's arcadeLateralGrip holds the line
        throttle *= Mathf.Lerp(1f, 0.72f, steeringAmount);

        if (steeringAmount > 0.65f && speed > targetSpeed * 1.12f)
        {
            brake = Mathf.Max(brake, (steeringAmount - 0.5f) * 0.55f);
        }

        car.Move(steering, throttle, brake);
    }

    // =====================================================
    // TARGET SPEED & RUBBER BANDING
    // =====================================================

    float CalculateTargetSpeed(float steeringAngle, out bool isStraightSection)
    {
        isStraightSection = false;
        int current = progress.currentWaypointIndex;
        int total = WaypointManager.Instance.waypoints.Count;

        Waypoint wp0 = WaypointManager.Instance.GetWaypoint(current);
        Waypoint wp1 = WaypointManager.Instance.GetWaypoint((current + 1) % total);
        Waypoint wp2 = WaypointManager.Instance.GetWaypoint((current + 2) % total);

        if (wp0 == null || wp1 == null || wp2 == null)
            return personalTargetSpeed;

        Vector3 dir1 = (wp1.transform.position - wp0.transform.position).normalized;
        Vector3 dir2 = (wp2.transform.position - wp1.transform.position).normalized;
        float cornerAngle = Vector3.Angle(dir1, dir2);

        if (isMasterDifficulty)
        {
            // Look 1 corner further ahead so Expert AI anticipates hairpins smoothly before entering
            Waypoint wp3 = WaypointManager.Instance.GetWaypoint((current + 3) % total);
            if (wp3 != null)
            {
                Vector3 dir3 = (wp3.transform.position - wp2.transform.position).normalized;
                float nextCornerAngle = Vector3.Angle(dir2, dir3);
                cornerAngle = Mathf.Max(cornerAngle, nextCornerAngle * 0.85f);
            }
        }

        float factor = 1f;

        if (cornerAngle > 70f)
            factor = 0.62f;
        else if (cornerAngle > 50f)
            factor = 0.76f;
        else if (cornerAngle > 30f)
            factor = 0.88f;
        else if (cornerAngle > 15f)
            factor = 0.96f;

        factor = Mathf.Max(factor, minimumCornerSpeedFactor);

        float steeringFactor =
            Mathf.InverseLerp(20f, 55f, Mathf.Abs(steeringAngle));

        factor *= Mathf.Lerp(1f, 0.78f, steeringFactor);

        isStraightSection = cornerAngle < 32f && Mathf.Abs(steeringAngle) < 25f;

        float itemMultiplier = inventory != null ? inventory.SpeedMultiplier : 1f;
        float rubberBand = CalculateRubberBandFactor();
        if (cornerAngle > 55f)
        {
            rubberBand = Mathf.Min(rubberBand, 1.05f);
            itemMultiplier = Mathf.Min(itemMultiplier, 1.08f);
        }

        return personalTargetSpeed * factor * itemMultiplier * rubberBand;
    }

    private float CalculateRubberBandFactor()
    {
        if (!enableRubberBanding || RaceManager.Instance == null || !RaceCountdownController.RaceStarted)
            return 1f;

        float leaderProgress = RaceManager.Instance.GetLeaderProgress();
        float myProgress = progress.GetProgress();
        float progressDiff = leaderProgress - myProgress;

        if (progressDiff > 0.4f)
        {
            float catchUpT = Mathf.Clamp01(progressDiff / 5f);
            return Mathf.Lerp(1f, 1f + maxCatchUpBoost, catchUpT);
        }
        else if (progressDiff < -2.5f)
        {
            float leadT = Mathf.Clamp01((-progressDiff - 2.5f) / 7f);
            return Mathf.Lerp(1f, 1f - maxLeadingSlowdown, leadT);
        }

        return 1f;
    }

    private bool CheckDrafting(out float draftingBonus)
    {
        draftingBonus = 0f;
        if (RaceManager.Instance == null) return false;

        Vector3 myPos = transform.position;
        Vector3 myForward = transform.forward;
        var racers = RaceManager.Instance.Racers;

        for (int i = 0; i < racers.Count; i++)
        {
            var other = racers[i];
            if (other == null || other == progress || other.HasFinished) continue;

            Vector3 toOther = other.transform.position - myPos;
            float forwardDist = Vector3.Dot(toOther, myForward);
            if (forwardDist >= draftingDistanceMin && forwardDist <= draftingDistanceMax)
            {
                Vector3 lateral = toOther - myForward * forwardDist;
                if (lateral.magnitude < 1.7f)
                {
                    draftingBonus = draftingBoostSpeed;
                    return true;
                }
            }
        }
        return false;
    }

    // =====================================================
    // OBSTACLE DETECTION
    // =====================================================

    void DetectObstacle()
    {
        Vector3 origin =
            transform.position + transform.up * 0.2f + transform.forward * 1.5f;

        Vector3 leftOrigin =
            origin - transform.right * sensorOffset;

        Vector3 rightOrigin =
            origin + transform.right * sensorOffset;

        float range = Mathf.Max(sensorDistance, car.GetSpeed() * 0.65f);
        leftBlocked = ClearDistance(leftOrigin, transform.forward, range, out _) < range;
        centerBlocked = ClearDistance(origin, transform.forward, range, out centerBlockedByRacer) < range;
        rightBlocked = ClearDistance(rightOrigin, transform.forward, range, out _) < range;

        if (car.GetSpeed() > stuckSpeedThreshold || (inventory != null && inventory.IsStunned))
        {
            stuckTimer = 0f;
            return;
        }

        stuckTimer += Time.fixedDeltaTime;

        if (stuckTimer >= stuckTime)
        {
            StartRecovery();
        }
    }

    // =====================================================
    // RECOVERY
    // =====================================================

    void StartRecovery()
    {
        recoveryAttempts++;
        // Rejoin the last passed node only after repeated failed reverse manoeuvres.
        // This never advances waypoint or lap progress.
        if (recoveryAttempts >= 3 && (progress.currentWaypointIndex != 0 || progress.lapCount > 0) &&
            TryResetToClearWaypoint())
        {
            recoveryAttempts = 0;
            stuckTimer = 0f;
            lastSteering = 0f;
            state = AIState.Driving;
            RecoveryResets++;
            return;
        }
        state = AIState.Recovering;

        recoveryTimer = reverseDuration;
        stuckTimer = 0f;

        if (Mathf.Abs(lastSteering) > 0.05f)
            reverseSteering = -Mathf.Sign(lastSteering);
        else if (leftBlocked && !rightBlocked)
            reverseSteering = 1f;
        else if (rightBlocked && !leftBlocked)
            reverseSteering = -1f;
        else
            reverseSteering = Random.value > 0.5f ? 1f : -1f;
    }

    bool TryResetToClearWaypoint()
    {
        var manager = WaypointManager.Instance;
        if (manager == null || chassis == null) return false;

        // Only search already-passed nodes, so recovery never awards race progress.
        int backtrack = Mathf.Min(6, manager.waypoints.Count - 1);
        if (progress.lapCount == 0)
            backtrack = Mathf.Min(backtrack, progress.currentWaypointIndex);

        Vector3 scale = transform.lossyScale;
        Vector3 halfExtents = Vector3.Scale(chassis.size * 0.5f,
            new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))) +
            new Vector3(0.25f, 0.1f, 0.25f);

        Physics.SyncTransforms();
        for (int back = 1; back <= backtrack; back++)
        {
            var node = manager.GetWaypoint(progress.currentWaypointIndex - back);
            Vector3 forward = Vector3.ProjectOnPlane(node.next.transform.position - node.transform.position, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) continue;
            Quaternion rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            Vector3 right = rotation * Vector3.right;

            for (int lane = 0; lane < 3; lane++)
            {
                float offset = lane == 0 ? Mathf.Clamp(laneOffset, -1.5f, 1.5f) : lane == 1 ? -1.5f : 1.5f;
                Vector3 roadPoint = node.transform.position + right * offset;
                if (!TryGetRecoveryGround(roadPoint, out float groundY)) continue;
                Vector3 position = new Vector3(roadPoint.x, groundY + 1.2f, roadPoint.z);
                Vector3 center = position + rotation * Vector3.Scale(chassis.center, scale);
                int count = Physics.OverlapBoxNonAlloc(center, halfExtents, recoveryOverlaps,
                    rotation, ~0, QueryTriggerInteraction.Ignore);
                if (count == recoveryOverlaps.Length) continue;
                bool occupied = false;
                for (int i = 0; i < count; i++)
                {
                    if (recoveryOverlaps[i].attachedRigidbody == car.rb) continue;
                    occupied = true;
                    break;
                }
                if (occupied) continue;

                car.ResetAfterRecovery(position, rotation);
                inventory?.ClearAll(true);
                avoidanceLane = offset;
                return true;
            }
        }
        return false;
    }

    bool TryGetRecoveryGround(Vector3 roadPoint, out float groundY)
    {
        groundY = float.NegativeInfinity;
        int count = Physics.RaycastNonAlloc(roadPoint + Vector3.up * 2f, Vector3.down,
            recoveryGroundHits, 4f, ~0, QueryTriggerInteraction.Ignore);
        if (count == recoveryGroundHits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            var hit = recoveryGroundHits[i];
            if (hit.rigidbody != null || hit.normal.y < 0.75f || Mathf.Abs(hit.point.y - roadPoint.y) > 0.5f)
                continue;
            groundY = Mathf.Max(groundY, hit.point.y);
        }
        return !float.IsNegativeInfinity(groundY);
    }

    void Recover()
    {
        recoveryTimer -= Time.fixedDeltaTime;

        car.Move(
            reverseSteering,
            reverseThrottle,
            0f
        );

        Vector3 origin =
            transform.position + transform.up * 0.35f;

        bool blocked =
            Physics.Raycast(
                origin,
                transform.forward,
                sensorDistance,
                obstacleMask
            );

        if ((!blocked && recoveryTimer < reverseDuration - 0.45f) || recoveryTimer <= 0f)
        {
            state = AIState.Driving;
        }
    }

    // Score candidate lanes with difficulty-aware reaction limits:
    // Rookie/Pro retain playful imperfect dodging, while Master (Expert) scans 7 lanes early,
    // cuts inside corner apexes, and actively hunts both Boost Pads and Item Boxes.
    float ChooseLane(Vector3 center, Vector3 side)
    {
        if (Time.time < dodgeCommitUntil)
            return committedLane;

        if (Time.time < nextDodgeScanTime)
            return committedLane;

        nextDodgeScanTime = Time.time + (isMasterDifficulty ? 0.10f : 0.22f);

        Vector3 origin = transform.position + Vector3.up * 0.2f + transform.forward * 1.5f;
        float scan = isMasterDifficulty
            ? Mathf.Max(14f, car.GetSpeed() * 0.95f)
            : Mathf.Max(8f, car.GetSpeed() * 0.68f);

        float idealBaseLane = isMasterDifficulty ? ComputeApexPreferredLane(laneOffset) : laneOffset;
        Vector3 primaryPoint = center + side * idealBaseLane;
        primaryPoint.y = origin.y;
        float primaryClear = ClearHazardDistance(origin, (primaryPoint - origin).normalized, scan, out bool primaryObstacleHazard);
        if (primaryClear >= scan * 0.92f)
        {
            if (Time.time >= padSeekCooldownUntil && TryFindAheadBoostPadLane(origin, center, side, scan, out float padLane))
            {
                if (Random.value <= boostPadSeekChance)
                {
                    committedLane = padLane;
                    dodgeCommitUntil = Time.time + (isMasterDifficulty ? 0.45f : 0.70f);
                    padSeekCooldownUntil = Time.time + (isMasterDifficulty ? 0.45f : 1.15f);
                    return committedLane;
                }
                padSeekCooldownUntil = Time.time + 1.0f;
            }
            if (isMasterDifficulty && inventory != null && !inventory.HasItemReady && !inventory.IsRolling &&
                Time.time >= padSeekCooldownUntil && TryFindAheadItemBoxLane(origin, center, side, scan, out float boxLane))
            {
                if (Random.value <= itemBoxSeekChance)
                {
                    committedLane = boxLane;
                    dodgeCommitUntil = Time.time + 0.45f;
                    padSeekCooldownUntil = Time.time + 0.65f;
                    return committedLane;
                }
            }
            committedLane = idealBaseLane;
            return committedLane;
        }

        // Rookie/Pro: "agak pintar tapi bodoh"; Master (Expert): almost always reacts cleanly.
        if (primaryObstacleHazard && (Time.time < dodgeCooldownUntil || Random.value > dodgeReactionChance))
        {
            committedLane = idealBaseLane;
            dodgeCommitUntil = Time.time + (isMasterDifficulty ? 0.35f : 0.65f);
            dodgeCooldownUntil = Time.time + (isMasterDifficulty ? 0.45f : 1.2f);
            return committedLane;
        }

        float bestLane = idealBaseLane;
        float bestScore = float.NegativeInfinity;

        if (isMasterDifficulty)
        {
            // 7-lane fine scan so Expert AI threads cleanly through stacked crate gaps, cones, and slower rivals
            for (int i = 0; i < MasterDodgeLaneMultipliers.Length; i++)
            {
                float candidate = MasterDodgeLaneMultipliers[i] * dodgeMaxLane;
                Vector3 point = center + side * candidate;
                point.y = origin.y;
                Vector3 direction = (point - origin).normalized;
                float clear = ClearHazardDistance(origin, direction, scan, out _);
                float score = clear - Mathf.Abs(candidate - idealBaseLane) * 0.10f - Mathf.Abs(candidate - avoidanceLane) * 0.04f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestLane = candidate;
                }
            }
        }
        else
        {
            for (int i = 0; i < 4; i++)
            {
                float candidate = i == 0 ? laneOffset : i == 1 ? 0f : i == 2 ? -dodgeMaxLane : dodgeMaxLane;
                Vector3 point = center + side * candidate;
                point.y = origin.y;
                Vector3 direction = (point - origin).normalized;
                float clear = ClearHazardDistance(origin, direction, scan, out _);
                float score = clear - Mathf.Abs(candidate - laneOffset) * 0.14f - Mathf.Abs(candidate - avoidanceLane) * 0.05f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestLane = candidate;
                }
            }
        }

        committedLane = bestLane;
        if (Mathf.Abs(bestLane - idealBaseLane) > 0.25f)
        {
            dodgeCommitUntil = Time.time + (isMasterDifficulty ? 0.42f : 1.0f);
            if (primaryObstacleHazard)
                dodgeCooldownUntil = Time.time + (isMasterDifficulty ? Random.Range(0.35f, 0.70f) : Random.Range(2.2f, 3.2f));
        }
        return committedLane;
    }

    private float ComputeApexPreferredLane(float fallbackLane)
    {
        if (WaypointManager.Instance == null) return fallbackLane;
        int total = WaypointManager.Instance.waypoints.Count;
        if (total < 4) return fallbackLane;

        int current = progress.currentWaypointIndex;
        Waypoint wp0 = WaypointManager.Instance.GetWaypoint(current);
        Waypoint wp1 = WaypointManager.Instance.GetWaypoint((current + 1) % total);
        Waypoint wp2 = WaypointManager.Instance.GetWaypoint((current + 2) % total);
        if (wp0 == null || wp1 == null || wp2 == null) return fallbackLane;

        Vector3 d1 = Vector3.ProjectOnPlane(wp1.transform.position - wp0.transform.position, Vector3.up).normalized;
        Vector3 d2 = Vector3.ProjectOnPlane(wp2.transform.position - wp1.transform.position, Vector3.up).normalized;
        if (d1.sqrMagnitude < 0.001f || d2.sqrMagnitude < 0.001f) return fallbackLane;

        float turnAngle = Vector3.SignedAngle(d1, d2, Vector3.up);
        if (Mathf.Abs(turnAngle) < 16f) return fallbackLane;

        // Positive signed angle around +Y = right turn (+side), negative = left turn (-side)
        float apexStrength = Mathf.InverseLerp(16f, 55f, Mathf.Abs(turnAngle));
        float apexOffset = Mathf.Sign(turnAngle) * dodgeMaxLane * 0.55f * apexStrength;
        return Mathf.Clamp(apexOffset, -dodgeMaxLane * 0.7f, dodgeMaxLane * 0.7f);
    }

    bool TryFindAheadItemBoxLane(Vector3 origin, Vector3 roadCenter, Vector3 side, float scan, out float targetLane)
    {
        targetLane = laneOffset;
        var itemMgr = PartyCartItemTrackManager.Instance;
        if (itemMgr == null || itemMgr.ItemBoxes == null || itemMgr.ItemBoxes.Count == 0) return false;

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f) return false;

        float bestDist = float.MaxValue;
        float bestLane = laneOffset;
        bool found = false;

        var boxes = itemMgr.ItemBoxes;
        for (int i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            if (box == null || !box.gameObject.activeInHierarchy || !box.IsAvailable) continue;

            Vector3 toBox = Vector3.ProjectOnPlane(box.transform.position - transform.position, Vector3.up);
            float fwdDist = Vector3.Dot(toBox, forward);
            if (fwdDist < 4f || fwdDist > 32f) continue;

            float sideFromCenter = Vector3.Dot(box.transform.position - roadCenter, side);
            if (Mathf.Abs(sideFromCenter) > dodgeMaxLane + 1.4f) continue;

            float candidateLane = Mathf.Clamp(sideFromCenter, -dodgeMaxLane, dodgeMaxLane);
            Vector3 targetPt = roadCenter + side * candidateLane;
            targetPt.y = origin.y;
            float clear = ClearHazardDistance(origin, (targetPt - origin).normalized, Mathf.Min(scan, fwdDist * 0.88f), out _);
            if (clear < Mathf.Min(scan, fwdDist * 0.82f)) continue;

            if (fwdDist < bestDist)
            {
                bestDist = fwdDist;
                bestLane = candidateLane;
                found = true;
            }
        }

        targetLane = bestLane;
        return found;
    }

    float ClearHazardDistance(Vector3 origin, Vector3 direction, float range, out bool hitObstacleHazard)
    {
        hitObstacleHazard = false;
        int count = Physics.SphereCastNonAlloc(origin, 0.7f, direction, sensorHits, range, ~0, QueryTriggerInteraction.Collide);
        float nearest = range;
        for (int i = 0; i < count; i++)
        {
            var hit = sensorHits[i];
            if (hit.collider == null || hit.rigidbody == car.rb) continue;

            bool isMud = hit.collider.GetComponentInParent<MudSlip>() != null;
            if (hit.collider.isTrigger && !isMud) continue;

            bool isCone = !hit.collider.isTrigger && hit.collider.GetComponentInParent<ConeSlow>() != null;
            if (!isMud && !isCone && (obstacleMask.value & (1 << hit.collider.gameObject.layer)) == 0)
                continue;

            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                hitObstacleHazard = isMud || isCone;
            }
        }
        return nearest;
    }

    bool TryFindAheadBoostPadLane(Vector3 origin, Vector3 roadCenter, Vector3 side, float scan, out float targetLane)
    {
        targetLane = laneOffset;
        var padMgr = PartyCartBoostPadManager.Instance;
        if (padMgr == null || padMgr.Pads == null || padMgr.Pads.Count == 0) return false;

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.001f) return false;

        float bestDist = float.MaxValue;
        float bestLane = laneOffset;
        bool found = false;

        var pads = padMgr.Pads;
        for (int i = 0; i < pads.Count; i++)
        {
            var pad = pads[i];
            if (pad == null || !pad.gameObject.activeInHierarchy) continue;

            Vector3 toPad = Vector3.ProjectOnPlane(pad.transform.position - transform.position, Vector3.up);
            float fwdDist = Vector3.Dot(toPad, forward);
            if (fwdDist < 3.5f || fwdDist > 34f) continue;

            float padSideFromCenter = Vector3.Dot(pad.transform.position - roadCenter, side);
            if (Mathf.Abs(padSideFromCenter) > dodgeMaxLane + 1.6f) continue;

            float candidateLane = Mathf.Clamp(padSideFromCenter, -dodgeMaxLane, dodgeMaxLane);
            Vector3 targetPt = roadCenter + side * candidateLane;
            targetPt.y = origin.y;
            float clear = ClearHazardDistance(origin, (targetPt - origin).normalized, Mathf.Min(scan, fwdDist * 0.9f), out _);
            if (clear < Mathf.Min(scan, fwdDist * 0.85f)) continue;

            if (fwdDist < bestDist)
            {
                bestDist = fwdDist;
                bestLane = candidateLane;
                found = true;
            }
        }

        targetLane = bestLane;
        return found;
    }

    float ClearDistance(Vector3 origin, Vector3 direction, float range, out bool hitRacer)
    {
        hitRacer = false;
        int count = Physics.SphereCastNonAlloc(origin, 0.65f, direction, sensorHits, range, obstacleMask, QueryTriggerInteraction.Ignore);
        float nearest = range;
        for (int i = 0; i < count; i++)
        {
            if (sensorHits[i].rigidbody == car.rb) continue;
            if (sensorHits[i].distance < nearest)
            {
                nearest = sensorHits[i].distance;
                hitRacer = sensorHits[i].rigidbody != null && sensorHits[i].rigidbody.GetComponent<RaceProgressTracker>() != null;
            }
        }
        return nearest;
    }

    // =====================================================
    // DEBUG GIZMOS
    // =====================================================

    void OnDrawGizmos()
    {
        Vector3 origin =
            transform.position + transform.up * 0.35f;

        Vector3 leftOrigin =
            origin - transform.right * sensorOffset;

        Vector3 rightOrigin =
            origin + transform.right * sensorOffset;

        Gizmos.color = leftBlocked ? Color.red : Color.cyan;
        Gizmos.DrawLine(
            leftOrigin,
            leftOrigin + transform.forward * sensorDistance
        );

        Gizmos.color = centerBlocked ? Color.red : Color.cyan;
        Gizmos.DrawLine(
            origin,
            origin + transform.forward * sensorDistance
        );

        Gizmos.color = rightBlocked ? Color.red : Color.cyan;
        Gizmos.DrawLine(
            rightOrigin,
            rightOrigin + transform.forward * sensorDistance
        );

        if (targetWaypoint != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(targetWaypoint.transform.position, 0.25f);
            Gizmos.DrawLine(
                transform.position,
                targetWaypoint.transform.position
            );
        }

        if (state == AIState.Recovering)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, 1f);
        }
    }
}

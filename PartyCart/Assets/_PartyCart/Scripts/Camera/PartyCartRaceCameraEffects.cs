using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Polishes the race chase camera with speed-reactive FOV, cornering/drift bank & sway,
/// boost pullback, procedural collision/boost shake, and runtime URP post-processing feedback.
/// Leaves CameraFollow.TryGetFollowPose untouched so intro/finish cameras and checks stay exact.
/// </summary>
[DefaultExecutionOrder(95)]
[DisallowMultipleComponent]
public sealed class PartyCartRaceCameraEffects : MonoBehaviour
{
    public static PartyCartRaceCameraEffects Instance { get; private set; }

    private Camera raceCamera;
    private CameraFollow follow;
    private FungsiGerak driver;
    private Rigidbody driverBody;
    private PartyCartRacerInventory inventory;
    private LapManager lapManager;
    private PartyCartSpeedOverlay speedOverlay;

    private float baseFov = 55f;
    private float currentFovOffset;
    private float currentBankRoll;
    private float currentLateralSway;
    private float currentPullback;
    private float trauma;
    private float hitFlash;
    private bool wasStunned;
    private bool wasBoosting;

    // Runtime-cloned URP Volume profile (never mutates project asset files)
    private Volume sceneVolume;
    private VolumeProfile originalProfile;
    private VolumeProfile runtimeProfile;
    private MotionBlur motionBlur;
    private ChromaticAberration chromaticAberration;
    private LensDistortion lensDistortion;
    private Vignette vignette;
    private float baseVignetteIntensity = 0.2f;
    private Color baseVignetteColor = Color.black;

    private void Awake()
    {
        Instance = this;
        raceCamera = GetComponent<Camera>();
        follow = GetComponent<CameraFollow>();
        if (raceCamera != null) baseFov = raceCamera.fieldOfView;
        speedOverlay = gameObject.AddComponent<PartyCartSpeedOverlay>();
    }

    public void BindDriver(FungsiGerak playerDriver, LapManager laps)
    {
        if (driver != null)
        {
            driver.MiniBoostStarted -= OnMiniBoostStarted;
            driver.DriftCharged -= OnDriftCharged;
        }
        if (inventory != null)
        {
            inventory.ItemActivated -= OnItemActivated;
        }

        driver = playerDriver;
        driverBody = driver != null ? driver.GetComponent<Rigidbody>() : null;
        inventory = driver != null ? driver.GetComponent<PartyCartRacerInventory>() : null;
        lapManager = laps;

        if (driver != null)
        {
            driver.MiniBoostStarted += OnMiniBoostStarted;
            driver.DriftCharged += OnDriftCharged;
        }
        if (inventory != null)
        {
            inventory.ItemActivated += OnItemActivated;
        }

        EnsureRuntimeVolume();
    }

    public void AddTrauma(float amount)
    {
        trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount));
    }

    public void AddImpactFlash(float amount)
    {
        hitFlash = Mathf.Clamp01(hitFlash + Mathf.Max(0f, amount));
    }

    public void AddProximityExplosionFeedback(Vector3 blastWorldPos, float blastRadius)
    {
        Vector3 listenerPos = driver != null ? driver.transform.position : transform.position;
        float dist = Vector3.Distance(listenerPos, blastWorldPos);
        const float maxAudioVisualRange = 26f;
        if (dist >= maxAudioVisualRange) return;

        float falloff = Mathf.Clamp01(1f - dist / maxAudioVisualRange);
        AddTrauma(falloff * falloff * 0.58f);
        float flashRange = Mathf.Max(blastRadius * 2f, 12f);
        if (dist < flashRange)
        {
            float flashFalloff = Mathf.Clamp01(1f - dist / flashRange);
            AddImpactFlash(flashFalloff * 0.36f);
        }
    }

    private void OnMiniBoostStarted() => AddTrauma(0.32f);
    private void OnDriftCharged() => AddTrauma(0.14f);

    private void OnItemActivated(PartyCartItemType item)
    {
        if (item == PartyCartItemType.TurboBoost)
        {
            AddTrauma(0.45f);
        }
        else if (item == PartyCartItemType.BobOmb)
        {
            AddTrauma(0.18f);
        }
    }

    private void EnsureRuntimeVolume()
    {
        if (runtimeProfile != null) return;
        sceneVolume = FindAnyObjectByType<Volume>();
        if (sceneVolume == null || sceneVolume.sharedProfile == null) return;

        originalProfile = sceneVolume.sharedProfile;
        runtimeProfile = Instantiate(originalProfile);
        runtimeProfile.name = "Party Cart Race Volume (Runtime Only)";
        sceneVolume.sharedProfile = runtimeProfile;

        if (!runtimeProfile.TryGet(out motionBlur))
            motionBlur = runtimeProfile.Add<MotionBlur>(true);
        if (!runtimeProfile.TryGet(out chromaticAberration))
            chromaticAberration = runtimeProfile.Add<ChromaticAberration>(true);
        if (!runtimeProfile.TryGet(out lensDistortion))
            lensDistortion = runtimeProfile.Add<LensDistortion>(true);
        if (!runtimeProfile.TryGet(out vignette))
            vignette = runtimeProfile.Add<Vignette>(true);

        // Give Map2/Map3 crisp bloom glow matching Map1 so boost fire & chevrons pop vividly.
        string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if ((string.Equals(activeScene, "Map2", System.StringComparison.OrdinalIgnoreCase) ||
             string.Equals(activeScene, "Map3", System.StringComparison.OrdinalIgnoreCase)) &&
            runtimeProfile.TryGet(out Bloom bloom))
        {
            bloom.active = true;
            bloom.threshold.Override(0.90f);
            bloom.intensity.Override(0.45f);
        }

        baseVignetteIntensity = vignette.intensity.overrideState ? vignette.intensity.value : 0.2f;
        baseVignetteColor = vignette.color.overrideState ? vignette.color.value : Color.black;

        motionBlur.quality.Override(MotionBlurQuality.Medium);
        motionBlur.active = false;
        chromaticAberration.active = true;
        lensDistortion.active = true;
        vignette.active = true;
    }

    private void LateUpdate()
    {
        if (raceCamera == null) return;

        bool canAnimate = follow != null && follow.enabled && driver != null && driver.enabled &&
                          RaceCountdownController.RaceStarted && !PartyCartGameOverlay.IsGamePaused &&
                          (lapManager == null || !lapManager.RaceFinished);

        if (!canAnimate)
        {
            speedOverlay?.SetIntensity(0f, Color.white);
            ResetPostProcessing();
            if (follow != null && follow.enabled)
            {
                raceCamera.fieldOfView = Mathf.Lerp(raceCamera.fieldOfView, baseFov, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            }
            return;
        }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (inventory == null) inventory = driver.GetComponent<PartyCartRacerInventory>();

        bool stunned = inventory != null && inventory.IsStunned;
        if (stunned && !wasStunned)
        {
            AddTrauma(0.85f);
            AddImpactFlash(1f);
        }
        wasStunned = stunned;

        bool drifting = !stunned && driver.Drift != null && driver.Drift.IsDrifting;
        bool boosting = !stunned && ((driver.Drift != null && driver.Drift.IsBoosting) || (inventory != null && inventory.IsTurboBoosting));
        if (boosting && !wasBoosting)
        {
            AddTrauma(0.36f);
        }
        wasBoosting = boosting;

        Vector3 forward = Vector3.ProjectOnPlane(driver.transform.forward, Vector3.up).normalized;
        float forwardSpeed = driverBody != null ? Vector3.Dot(driverBody.linearVelocity, forward) : 0f;
        float speed01 = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / Mathf.Max(1f, driver.speed));
        float overSpeed01 = Mathf.Clamp01((Mathf.Abs(forwardSpeed) - driver.speed * 0.72f) / Mathf.Max(1f, driver.speed * 0.55f));

        float steering = !stunned ? Input.GetAxis("Horizontal") : 0f;
        if (drifting) steering = driver.Drift.Steering(steering);

        // 1. Speed & boost FOV surge
        float targetFovOffset = speed01 * 8.2f + (boosting ? 8.4f : 0f) + (drifting ? 1.8f : 0f) - (stunned ? 4.0f : 0f);
        currentFovOffset = Mathf.Lerp(currentFovOffset, targetFovOffset, 1f - Mathf.Exp(-(boosting ? 9.5f : 5.5f) * dt));
        raceCamera.fieldOfView = Mathf.Clamp(baseFov + currentFovOffset, 48f, 78f);

        // 2. Cornering camera bank & lateral sway + boost pullback
        float speedAuth = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 4f);
        float targetBank = -steering * speedAuth * (drifting ? 4.4f : 2.3f);
        float targetSway = -steering * speedAuth * (drifting ? 0.52f : 0.24f);
        float targetPullback = boosting ? -0.56f : (speed01 > 0.85f ? -0.18f : 0f);

        float swayBlend = 1f - Mathf.Exp(-7.5f * dt);
        currentBankRoll = Mathf.Lerp(currentBankRoll, targetBank, swayBlend);
        currentLateralSway = Mathf.Lerp(currentLateralSway, targetSway, swayBlend);
        currentPullback = Mathf.Lerp(currentPullback, targetPullback, 1f - Mathf.Exp(-6.5f * dt));

        // 3. Trauma & boost vibration (skip continuous idle rumble so steady driving stays smooth)
        trauma = Mathf.MoveTowards(trauma, 0f, dt * 1.9f);
        hitFlash = Mathf.MoveTowards(hitFlash, 0f, dt * 2.2f);
        float continuousRumble = boosting ? 0.22f : 0f;
        float shakePower = Mathf.Clamp01(trauma * trauma + continuousRumble * continuousRumble);

        float shakeX = 0f, shakeY = 0f, shakeRoll = 0f;
        if (shakePower > 0.001f)
        {
            float t = Time.time * 24f;
            shakeX = (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * 2f * shakePower * 0.24f;
            shakeY = (Mathf.PerlinNoise(3.7f, t) - 0.5f) * 2f * shakePower * 0.20f;
            shakeRoll = (Mathf.PerlinNoise(t * 0.9f, 9.1f) - 0.5f) * 2f * shakePower * 2.8f;
        }

        Vector3 localDelta = new Vector3(currentLateralSway + shakeX, shakeY + (boosting ? -0.12f : 0f), currentPullback);
        transform.position += transform.TransformVector(localDelta);
        transform.rotation *= Quaternion.Euler(0f, 0f, currentBankRoll + shakeRoll);

        // 4. Radial speed lines & URP post-processing
        float lines01 = boosting ? Mathf.Max(0.92f, overSpeed01) : Mathf.Clamp01((speed01 - 0.62f) / 0.38f) * 0.68f;
        if (stunned) lines01 = 0f;
        Color lineColor = boosting
            ? new Color(1.0f, 0.84f, 0.35f, 1f)
            : (drifting && driver.Drift.Ready ? new Color(1f, 0.9f, 0.45f, 1f) : new Color(0.75f, 0.94f, 1f, 1f));
        speedOverlay?.SetIntensity(lines01, lineColor);

        UpdatePostProcessing(overSpeed01, boosting, hitFlash);
    }

    private void UpdatePostProcessing(float overSpeed01, bool boosting, float flash)
    {
        if (runtimeProfile == null) return;

        if (motionBlur != null)
        {
            // Only activate MotionBlur during real boost bursts so URP skips the MotionVectors pass during normal driving.
            motionBlur.active = boosting;
            if (boosting) motionBlur.intensity.Override(0.42f);
        }
        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.Override(Mathf.Clamp01((boosting ? 0.24f : overSpeed01 * 0.08f) + flash * 0.45f));
        }
        if (lensDistortion != null)
        {
            lensDistortion.intensity.Override(boosting ? -0.12f : -overSpeed01 * 0.04f);
        }
        if (vignette != null)
        {
            float targetVig = baseVignetteIntensity + (boosting ? 0.14f : overSpeed01 * 0.06f) + flash * 0.24f;
            vignette.intensity.Override(Mathf.Clamp01(targetVig));
            vignette.color.Override(Color.Lerp(baseVignetteColor, new Color(0.85f, 0.12f, 0.08f, 1f), flash * 0.85f));
        }
    }

    private void ResetPostProcessing()
    {
        if (runtimeProfile == null) return;
        if (motionBlur != null)
        {
            motionBlur.intensity.Override(0f);
            motionBlur.active = false;
        }
        if (chromaticAberration != null) chromaticAberration.intensity.Override(0f);
        if (lensDistortion != null) lensDistortion.intensity.Override(0f);
        if (vignette != null)
        {
            vignette.intensity.Override(baseVignetteIntensity);
            vignette.color.Override(baseVignetteColor);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (driver != null)
        {
            driver.MiniBoostStarted -= OnMiniBoostStarted;
            driver.DriftCharged -= OnDriftCharged;
        }
        if (inventory != null)
        {
            inventory.ItemActivated -= OnItemActivated;
        }
        if (sceneVolume != null && originalProfile != null)
        {
            sceneVolume.sharedProfile = originalProfile;
        }
        if (runtimeProfile != null)
        {
            Destroy(runtimeProfile);
            runtimeProfile = null;
        }
    }
}

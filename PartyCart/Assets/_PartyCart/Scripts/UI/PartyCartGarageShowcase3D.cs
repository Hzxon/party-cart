using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Live 3D studio RenderTexture showcase for the Select Racer &amp; Garage Shop screen.
/// Renders the real 3D kart (Pot Head, Cardboard Mask, or Robber Car) with PartyCartRacer.shader
/// paint, upgrade evolutions (Lv4/5), 3D Toppers, Neon Underglow, and animated Trail boost plumes.
/// </summary>
public sealed class PartyCartGarageShowcase3D : IDisposable
{
    private const int TextureWidth = 1024;
    private const int TextureHeight = 820;
    private const float HeroDefaultYaw = -40f;
    private const float TrailInspectYaw = -138f;
    private const float AutoSpinDegPerSec = 15f;
    private const float StudioPitchDeg = 13f;

    private static readonly Vector3 RigOrigin = new Vector3(0f, -240f, 0f);
    private static readonly Color ClearBgColor = new Color(0.08f, 0.36f, 0.78f, 0f);

    private readonly PartyCartRaceCatalog catalog;
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly Material[] baseFenderMats = new Material[4];

    private GameObject studioRoot;
    private Transform turntablePivot;
    private Transform visualTransform;
    private Camera studioCamera;
    private RenderTexture renderTexture;

    private Mesh potHeadBodyMesh;
    private Material potHeadBodyMat;

    private float currentYaw = HeroDefaultYaw;
    private float targetSnapYaw = HeroDefaultYaw;
    private bool snappingYaw;
    private float dragVelocity;
    private float autoSpinResumeTime;
    private float currentCamDist = 4.15f;
    private float targetCamDist = 4.15f;
    private float currentTargetY = 0.13f;
    private float targetLookY = 0.13f;
    private bool hasFramedOnce;

    private string lastCharId;
    private string lastPaintId;
    private string lastTopperId;
    private string lastUnderglowId;
    private string lastTrailId;
    private int lastSpeedLvl = -1;
    private int lastHandlingLvl = -1;
    private int lastAccuracyLvl = -1;
    private bool lastTrailPlume;
    private bool lastInspectRear;
    private bool isActive;
    private bool disposed;

    public bool HasStudioAssets { get; private set; }
    public RenderTexture Texture => renderTexture;

    public PartyCartGarageShowcase3D(PartyCartRaceCatalog raceCatalog)
    {
        catalog = raceCatalog != null ? raceCatalog : Resources.Load<PartyCartRaceCatalog>("PartyCart/RaceCatalog");
        InitializeRig();
    }

    private void InitializeRig()
    {
        studioRoot = new GameObject("PartyCartGarageStudioRig")
        {
            hideFlags = HideFlags.DontSave
        };
        studioRoot.transform.position = RigOrigin;

        if (!PartyCartCharacterVehicleApplier.TryResolvePotHeadStudioAssets(
            catalog,
            out potHeadBodyMesh,
            out potHeadBodyMat,
            out _,
            out _,
            out _,
            out _,
            out Material[] resolvedFenders))
        {
            HasStudioAssets = false;
            studioRoot.SetActive(false);
            return;
        }

        if (resolvedFenders != null)
        {
            int n = Mathf.Min(4, resolvedFenders.Length);
            for (int i = 0; i < n; i++) baseFenderMats[i] = resolvedFenders[i];
        }

        turntablePivot = new GameObject("TurntablePivot").transform;
        turntablePivot.SetParent(studioRoot.transform, false);
        turntablePivot.localPosition = Vector3.zero;
        turntablePivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);

        GameObject visualGo = PartyCartCharacterVehicleApplier.CreateStudioVisualHierarchy(catalog, turntablePivot);
        if (visualGo == null)
        {
            HasStudioAssets = false;
            studioRoot.SetActive(false);
            return;
        }
        visualTransform = visualGo.transform;

        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            HasStudioAssets = false;
            studioRoot.SetActive(false);
            return;
        }

        renderTexture = new RenderTexture(TextureWidth, TextureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "PartyCartGarageShowcaseRT",
            antiAliasing = 4,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        if (!renderTexture.Create())
        {
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            renderTexture = null;
            HasStudioAssets = false;
            studioRoot.SetActive(false);
            return;
        }

        var camGo = new GameObject("StudioCamera");
        camGo.transform.SetParent(studioRoot.transform, false);
        studioCamera = camGo.AddComponent<Camera>();
        studioCamera.clearFlags = CameraClearFlags.SolidColor;
        studioCamera.backgroundColor = ClearBgColor;
        studioCamera.fieldOfView = 27f;
        studioCamera.nearClipPlane = 0.25f;
        studioCamera.farClipPlane = 25f;
        studioCamera.depth = -20f;
        studioCamera.allowHDR = false;
        studioCamera.allowMSAA = true;
        studioCamera.useOcclusionCulling = false;
        studioCamera.targetTexture = renderTexture;

        var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
        urpCam.renderPostProcessing = false;
        urpCam.requiresDepthOption = CameraOverrideOption.Off;
        urpCam.requiresColorOption = CameraOverrideOption.Off;
        urpCam.renderShadows = false;
        urpCam.stopNaN = false;

        // 3-point arcade studio directional rig (zero shadows, isolated lifecycle inside MainMenu only)
        CreateStudioLight("StudioKeyLight", new Vector3(-0.42f, -0.62f, -0.66f), new Color(1.00f, 0.97f, 0.92f), 1.32f);
        CreateStudioLight("StudioRimLight", new Vector3(0.62f, -0.36f, 0.68f), new Color(0.58f, 0.84f, 1.00f), 0.72f);
        CreateStudioLight("StudioBounceLight", new Vector3(0.22f, 0.30f, -0.92f), new Color(0.78f, 0.88f, 1.00f), 0.36f);

        var ticker = studioRoot.AddComponent<StudioTicker>();
        ticker.Owner = this;

        HasStudioAssets = true;
        UpdateCameraPose(1f);
        studioRoot.SetActive(false);
    }

    private void CreateStudioLight(string name, Vector3 travelDir, Color color, float intensity)
    {
        var go = new GameObject(name);
        go.transform.SetParent(studioRoot.transform, false);
        go.transform.rotation = Quaternion.LookRotation(travelDir.normalized, Vector3.up);
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = LightShadows.None;
    }

    public void SetActive(bool active)
    {
        if (disposed || studioRoot == null) return;
        bool target = active && HasStudioAssets;
        isActive = target;
        if (studioRoot.activeSelf != target)
            studioRoot.SetActive(target);
        if (studioCamera != null)
            studioCamera.enabled = target;
    }

    public void SetShowcaseState(
        PartyCartCharacterOption character,
        string paintId,
        string topperId,
        string underglowId,
        string trailId,
        bool showTrailPlume,
        bool inspectRearAngle)
    {
        if (disposed || !HasStudioAssets || character == null || visualTransform == null) return;

        string charId = character.id ?? PartyCartCharacterVehicleApplier.IdPotHead;
        int carType = ResolveCarType(charId);

        int speedLvl = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Speed);
        int handlingLvl = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Handling);
        int accuracyLvl = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Accuracy);

        bool charChanged = !string.Equals(lastCharId, charId, StringComparison.OrdinalIgnoreCase);
        bool inspectChanged = charChanged || lastInspectRear != inspectRearAngle;

        if (inspectChanged)
        {
            targetSnapYaw = inspectRearAngle ? TrailInspectYaw : HeroDefaultYaw;
            snappingYaw = true;
            dragVelocity = 0f;
            autoSpinResumeTime = Time.unscaledTime + (inspectRearAngle ? 999f : 1.3f);
            if (!hasFramedOnce)
            {
                currentYaw = targetSnapYaw;
                snappingYaw = false;
            }
        }

        // Frame camera so tires (Y=-0.57) ground cleanly on the turntable and tall heads/halos never clip top
        targetLookY = carType == 1 ? 0.37f : (carType == 2 ? 0.18f : 0.13f);
        targetCamDist = carType == 1 ? 5.10f : (carType == 2 ? 4.35f : 4.10f);
        if (!hasFramedOnce)
        {
            currentTargetY = targetLookY;
            currentCamDist = targetCamDist;
            hasFramedOnce = true;
            UpdateCameraPose(1f);
        }

        bool needsRebuild = charChanged
            || !string.Equals(lastPaintId, paintId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(lastTopperId, topperId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(lastUnderglowId, underglowId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(lastTrailId, trailId, StringComparison.OrdinalIgnoreCase)
            || lastSpeedLvl != speedLvl
            || lastHandlingLvl != handlingLvl
            || lastAccuracyLvl != accuracyLvl
            || lastTrailPlume != showTrailPlume;

        lastCharId = charId;
        lastPaintId = paintId;
        lastTopperId = topperId;
        lastUnderglowId = underglowId;
        lastTrailId = trailId;
        lastSpeedLvl = speedLvl;
        lastHandlingLvl = handlingLvl;
        lastAccuracyLvl = accuracyLvl;
        lastTrailPlume = showTrailPlume;
        lastInspectRear = inspectRearAngle;

        if (!needsRebuild) return;

        ClearTrackedMaterials();
        PartyCartCharacterVehicleApplier.ApplyCharacterToVisual(
            visualTransform,
            character,
            potHeadBodyMesh,
            potHeadBodyMat,
            baseFenderMats,
            paintId,
            topperId,
            underglowId,
            trailId,
            showTrailPlume,
            runtimeMaterials,
            true);
    }

    public void AddDragDelta(float deltaX)
    {
        if (!isActive || !HasStudioAssets) return;
        float step = -deltaX * 0.45f;
        currentYaw += step;
        dragVelocity = step / Mathf.Max(0.008f, Time.unscaledDeltaTime);
        snappingYaw = false;
        autoSpinResumeTime = Time.unscaledTime + 2.4f;
    }

    public void RenderNow()
    {
        if (disposed || !HasStudioAssets || studioCamera == null || studioRoot == null) return;
        if (!studioRoot.activeSelf) studioRoot.SetActive(true);
        UpdateTurntableAndCamera(0f);
        studioCamera.Render();
    }

    private void Tick(float dt)
    {
        if (disposed || !isActive || !HasStudioAssets) return;
        UpdateTurntableAndCamera(dt);
    }

    private void UpdateTurntableAndCamera(float dt)
    {
        if (turntablePivot == null) return;

        if (snappingYaw)
        {
            float blend = dt > 0f ? (1f - Mathf.Exp(-8.5f * dt)) : 1f;
            currentYaw = Mathf.LerpAngle(currentYaw, targetSnapYaw, blend);
            if (Mathf.Abs(Mathf.DeltaAngle(currentYaw, targetSnapYaw)) < 0.25f)
            {
                currentYaw = targetSnapYaw;
                snappingYaw = false;
            }
        }
        else if (Mathf.Abs(dragVelocity) > 0.5f)
        {
            currentYaw += dragVelocity * dt;
            dragVelocity = Mathf.Lerp(dragVelocity, 0f, 1f - Mathf.Exp(-7f * dt));
        }
        else if (Time.unscaledTime >= autoSpinResumeTime)
        {
            currentYaw += AutoSpinDegPerSec * dt;
        }

        turntablePivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
        UpdateCameraPose(dt > 0f ? (1f - Mathf.Exp(-10f * dt)) : 1f);
    }

    private void UpdateCameraPose(float blend)
    {
        if (studioCamera == null || studioRoot == null) return;
        currentTargetY = Mathf.Lerp(currentTargetY, targetLookY, blend);
        currentCamDist = Mathf.Lerp(currentCamDist, targetCamDist, blend);

        float rad = StudioPitchDeg * Mathf.Deg2Rad;
        Vector3 lookTarget = RigOrigin + new Vector3(0f, currentTargetY, 0f);
        Vector3 camPos = lookTarget + new Vector3(0f, Mathf.Sin(rad) * currentCamDist, Mathf.Cos(rad) * currentCamDist);
        studioCamera.transform.position = camPos;
        studioCamera.transform.LookAt(lookTarget, Vector3.up);
    }

    private static int ResolveCarType(string charId)
    {
        if (string.Equals(charId, PartyCartCharacterVehicleApplier.IdCardboardMask, StringComparison.OrdinalIgnoreCase))
            return 1;
        if (string.Equals(charId, PartyCartCharacterVehicleApplier.IdRobberCar, StringComparison.OrdinalIgnoreCase))
            return 2;
        return 0;
    }

    private void ClearTrackedMaterials()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(runtimeMaterials[i]);
                else UnityEngine.Object.DestroyImmediate(runtimeMaterials[i]);
            }
        }
        runtimeMaterials.Clear();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        isActive = false;

        ClearTrackedMaterials();

        if (studioRoot != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(studioRoot);
            else UnityEngine.Object.DestroyImmediate(studioRoot);
            studioRoot = null;
        }

        if (renderTexture != null)
        {
            renderTexture.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(renderTexture);
            else UnityEngine.Object.DestroyImmediate(renderTexture);
            renderTexture = null;
        }
    }

    private sealed class StudioTicker : MonoBehaviour
    {
        [NonSerialized] public PartyCartGarageShowcase3D Owner;

        private void Update()
        {
            Owner?.Tick(Time.unscaledDeltaTime);
        }
    }
}

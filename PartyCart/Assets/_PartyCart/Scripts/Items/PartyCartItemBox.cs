using CartoonFX;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Floating, rotating 3D Item Box on the race track.
/// Breaks on contact with any racer (Player or AI), triggers their item roulette,
/// and respawns after a short cooldown.
/// </summary>
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider))]
public sealed class PartyCartItemBox : MonoBehaviour
{
    [SerializeField] private float respawnSeconds = PartyCartItemDatabase.BoxRespawnSeconds;
    [SerializeField] private float bobAmplitude = 0.16f;
    [SerializeField] private float bobFrequency = 2.8f;
    [SerializeField] private float spinSpeed = 95f;

    public bool IsAvailable => respawnRemaining <= 0f;
    public float RespawnRemaining => respawnRemaining;
    public int PickupCount { get; private set; }

    private BoxCollider triggerCollider;
    private Transform visualPivot;
    private Transform innerCore;
    private ParticleSystem pickupBurst;
    private Vector3 baseLocalPos;
    private float phaseOffset;
    private float respawnRemaining;
    private float popInTimer;

    private static Material sharedGoldMaterial;
    private static Material sharedTealMaterial;
    private static Material sharedInkMaterial;

    private void Awake()
    {
        triggerCollider = GetComponent<BoxCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.size = new Vector3(1.65f, 1.65f, 1.65f);
        triggerCollider.center = Vector3.zero;

        baseLocalPos = transform.localPosition;
        phaseOffset = (transform.position.x * 0.37f + transform.position.z * 0.23f) % (Mathf.PI * 2f);

        EnsureVisualHierarchy();
    }

    public void EnsureVisualHierarchy()
    {
        EnsureSharedMaterials();

        var existing = transform.Find("ItemBoxVisualPivot");
        if (existing != null)
        {
            visualPivot = existing;
            innerCore = visualPivot.Find("ItemBox3DModel/InnerCore") ?? visualPivot.Find("InnerCore");
        }
        else
        {
            visualPivot = new GameObject("ItemBoxVisualPivot").transform;
            visualPivot.SetParent(transform, false);
            visualPivot.localPosition = Vector3.zero;

            var modelPrefab = Resources.Load<GameObject>("PartyCart/ItemBox3D");
            if (modelPrefab != null)
            {
                var modelInstance = Instantiate(modelPrefab, visualPivot, false);
                modelInstance.name = "ItemBox3DModel";
                modelInstance.transform.localPosition = Vector3.zero;
                modelInstance.transform.localRotation = Quaternion.identity;
                modelInstance.transform.localScale = Vector3.one;

                foreach (var col in modelInstance.GetComponentsInChildren<Collider>(true))
                {
                    DestroyImmediate(col);
                }

                Quaternion diamondTilt = Quaternion.Euler(35.264f, 45f, 0f);
                var outerTransform = modelInstance.transform.Find("OuterDiamond");
                var coreTransform = modelInstance.transform.Find("InnerCore");
                var trimTransform = modelInstance.transform.Find("TrimFrame");

                if (outerTransform != null)
                {
                    outerTransform.localRotation = diamondTilt;
                    SetupRenderer(outerTransform.GetComponent<Renderer>(), sharedGoldMaterial);
                }
                if (trimTransform != null)
                {
                    trimTransform.localRotation = diamondTilt;
                    SetupRenderer(trimTransform.GetComponent<Renderer>(), sharedInkMaterial);
                }
                if (coreTransform != null)
                {
                    SetupRenderer(coreTransform.GetComponent<Renderer>(), sharedTealMaterial);
                    innerCore = coreTransform;
                }
            }
        }

        if (visualPivot.Find("CFXR_ItemBox_Aura") == null)
        {
            var auraPrefab = Resources.Load<GameObject>("PartyCart/VFX/CFXR_ItemBox_Aura");
            if (auraPrefab != null)
            {
                var aura = Instantiate(auraPrefab, visualPivot, false);
                aura.name = "CFXR_ItemBox_Aura";
                aura.transform.localPosition = Vector3.zero;
                aura.transform.localScale = Vector3.one * 0.72f;
                foreach (var fx in aura.GetComponentsInChildren<CFXR_Effect>(true))
                {
                    if (Application.isPlaying) Destroy(fx);
                    else DestroyImmediate(fx);
                }
                foreach (var light in aura.GetComponentsInChildren<Light>(true))
                {
                    light.enabled = false;
                }
            }
        }

        if (pickupBurst == null)
        {
            var sparkMat = Resources.Load<Material>("PartyCart/DriftSpark");
            if (sparkMat != null)
            {
                var burstGo = new GameObject("Pickup Burst VFX");
                burstGo.transform.SetParent(transform, false);
                pickupBurst = burstGo.AddComponent<ParticleSystem>();
                pickupBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = pickupBurst.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.45f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
                main.startColor = new Color(1.6f, 1.45f, 0.35f, 1f);
                main.maxParticles = 32;

                var emission = pickupBurst.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

                var shape = pickupBurst.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.35f;

                var size = pickupBurst.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

                var col = pickupBurst.colorOverLifetime;
                col.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(1f, 0.96f, 0.45f), 0f), new GradientColorKey(new Color(0.4f, 0.95f, 0.9f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
                col.color = grad;

                var r = pickupBurst.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = sparkMat;
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.06f;
                r.lengthScale = 1.6f;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }

    private static void SetupRenderer(Renderer r, Material mat)
    {
        if (r == null) return;
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.On;
        r.receiveShadows = true;
    }

    private static void EnsureSharedMaterials()
    {
        if (sharedGoldMaterial != null) return;
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        sharedGoldMaterial = new Material(lit) { name = "PartyCart ItemBox Gold" };
        ApplyColor(sharedGoldMaterial, new Color32(233, 240, 89, 255), new Color(0.32f, 0.34f, 0.08f), 0.15f, 0.72f);

        sharedTealMaterial = new Material(lit) { name = "PartyCart ItemBox Teal" };
        ApplyColor(sharedTealMaterial, new Color32(97, 198, 198, 255), new Color(0.08f, 0.28f, 0.30f), 0.25f, 0.78f);

        sharedInkMaterial = new Material(lit) { name = "PartyCart ItemBox Ink" };
        ApplyColor(sharedInkMaterial, new Color32(21, 63, 71, 255), Color.black, 0.1f, 0.55f);
    }

    private static void ApplyColor(Material mat, Color baseCol, Color emissionCol, float metallic, float smoothness)
    {
        if (mat == null) return;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emissionCol.maxColorComponent > 0.01f && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionCol);
        }
    }

    private void Update()
    {
        if (PartyCartGameOverlay.IsGamePaused) return;

        float dt = Time.deltaTime;
        if (respawnRemaining > 0f)
        {
            respawnRemaining -= dt;
            if (respawnRemaining <= 0f)
            {
                respawnRemaining = 0f;
                popInTimer = 0.36f;
                if (visualPivot != null)
                {
                    visualPivot.gameObject.SetActive(true);
                    visualPivot.localScale = Vector3.one * 0.05f;
                }
            }
            return;
        }

        if (visualPivot != null)
        {
            float bob = Mathf.Sin(Time.time * bobFrequency + phaseOffset) * bobAmplitude;
            visualPivot.localPosition = new Vector3(0f, bob, 0f);
            visualPivot.Rotate(0f, spinSpeed * dt, 0f, Space.World);
            if (innerCore != null)
            {
                innerCore.Rotate(spinSpeed * 0.6f * dt, -spinSpeed * 1.2f * dt, 0f, Space.Self);
            }

            if (popInTimer > 0f)
            {
                popInTimer = Mathf.Max(0f, popInTimer - dt);
                float t = 1f - popInTimer / 0.36f;
                float scale = t < 0.72f
                    ? Mathf.Lerp(0.05f, 1.14f, 1f - Mathf.Pow(1f - t / 0.72f, 2f))
                    : Mathf.Lerp(1.14f, 1f, (t - 0.72f) / 0.28f);
                visualPivot.localScale = Vector3.one * scale;
            }
            else
            {
                visualPivot.localScale = Vector3.one;
            }
        }

        // Fast proximity check against registered racers so high-speed karts never tunnel past a box
        if (RaceCountdownController.RaceStarted && RaceManager.Instance != null)
        {
            var racers = RaceManager.Instance.Racers;
            Vector3 pos = transform.position;
            for (int i = 0; i < racers.Count; i++)
            {
                var racer = racers[i];
                if (racer == null || racer.HasFinished) continue;
                Vector3 diff = racer.transform.position - pos;
                if (Mathf.Abs(diff.y) < 2.2f && (diff.x * diff.x + diff.z * diff.z) <= 1.85f * 1.85f)
                {
                    var inv = racer.GetComponent<PartyCartRacerInventory>();
                    if (inv != null && Collect(inv))
                    {
                        break;
                    }
                }
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsAvailable || other == null) return;
        var inv = other.GetComponentInParent<PartyCartRacerInventory>();
        if (inv == null && other.attachedRigidbody != null)
        {
            inv = other.attachedRigidbody.GetComponent<PartyCartRacerInventory>();
        }
        if (inv != null)
        {
            Collect(inv);
        }
    }

    public bool Collect(PartyCartRacerInventory inventory, PartyCartItemType? forcedItem = null)
    {
        if (!IsAvailable || inventory == null) return false;

        // Trigger the racer's item roulette if their slot is free
        inventory.TryCollectItemBox(forcedItem);

        // Break the box and start respawn timer
        respawnRemaining = Mathf.Max(0.5f, respawnSeconds);
        PickupCount++;
        if (visualPivot != null)
        {
            visualPivot.gameObject.SetActive(false);
        }

        var poofPrefab = Resources.Load<GameObject>("PartyCart/VFX/CFXR_ItemBox_Poof");
        if (poofPrefab != null)
        {
            CFXR_Effect.GlobalDisableCameraShake = true;
            var poof = Instantiate(poofPrefab, transform.position, Quaternion.identity);
            poof.transform.localScale = Vector3.one * 0.95f;
            foreach (var fx in poof.GetComponentsInChildren<CFXR_Effect>(true))
            {
                fx.clearBehavior = CFXR_Effect.ClearBehavior.None;
                if (fx.cameraShake != null) fx.cameraShake.enabled = false;
            }
            foreach (var ps in poof.GetComponentsInChildren<ParticleSystem>(true))
            {
                ps.Play(true);
            }
            Destroy(poof, 1.6f);
        }
        else if (pickupBurst != null)
        {
            pickupBurst.Play();
        }
        return true;
    }

    public void ForceRespawnImmediate()
    {
        respawnRemaining = 0f;
        popInTimer = 0f;
        if (visualPivot != null)
        {
            visualPivot.gameObject.SetActive(true);
            visualPivot.localScale = Vector3.one;
        }
    }
}

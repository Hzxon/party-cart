using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds and animates 100% custom procedural 3D attachments (zero Unity primitives) on the player kart
/// and in the Garage Shop 3D showcase:
/// - Visual upgrade evolutions (Speed Lv4/5 exhausts, Handling Lv4/5 aero kit &amp; GT wing, Accuracy Lv4/5 splitter &amp; dorsal fin)
/// - Cosmetic 3D Toppers (Golden Crown, Floating Neon Halo, Curved Crimson Devil Horns, Twin Nitro Tanks)
/// - Lightweight additive Neon Underglow disc (zero dynamic lights, optional live RGB cycle)
/// - Optional 3D exhaust boost flame plumes for the Garage Shop Trail showcase.
/// </summary>
public sealed class PartyCartKartCosmeticParts : MonoBehaviour
{
    private struct KartAnchorProfile
    {
        public Vector3 CrownPos;
        public float CrownTiltX;
        public float CrownScale;
        public Vector3 HaloPos;
        public float HaloRadius;
        public float HaloTiltX;
        public Vector3 HornPos;
        public float HornCenterX;
        public float HornScale;
        public Vector3 NitroPackPos;
        public float NitroTiltX;
        public Vector3 ExhaustPos;
        public Vector3 SideSkirtPos;
        public float SideSkirtLength;
        public Vector3 GtWingPos;
        public float GtWingSpan;
        public float GtWingStrutHeight;
        public Vector3 SplitterPos;
        public float SplitterWidth;
        public float SplitterDepth;
        public Vector3 DorsalFinPos;
        public float DorsalFinHeight;
        public float DorsalFinDepth;
        public float UnderglowY;
    }

    private Transform floatingHalo;
    private Vector3 haloBasePos;
    private Material underglowMat;
    private PartyCartUnderglowOption activeUnderglow;
    private Material nitroGlowMat;
    private Material trailPlumeOuterMat;
    private Material trailPlumeInnerMat;
    private Transform trailPlumeLeft;
    private Transform trailPlumeRight;
    private PartyCartTrailOption activeTrail;
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly List<Mesh> runtimeMeshes = new List<Mesh>();
    private static Texture2D cachedUnderglowTex;

    public static void ApplyToKart(
        Transform visualRoot,
        PartyCartCharacterOption character,
        int carType,
        string cosmeticIdOverride = null,
        string topperIdOverride = null,
        string underglowIdOverride = null,
        string trailIdOverride = null,
        bool showTrailPlume = false,
        bool isStudioShowcase = false)
    {
        if (visualRoot == null || character == null) return;

        Transform existing = visualRoot.Find("PartyCartCosmeticAttachments");
        if (existing != null)
        {
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }

        var host = new GameObject("PartyCartCosmeticAttachments");
        host.transform.SetParent(visualRoot, false);
        host.transform.localPosition = Vector3.zero;
        host.transform.localRotation = Quaternion.identity;
        host.transform.localScale = Vector3.one;

        var builder = host.AddComponent<PartyCartKartCosmeticParts>();
        builder.Build(character, carType, cosmeticIdOverride, topperIdOverride, underglowIdOverride, trailIdOverride, showTrailPlume, isStudioShowcase);
    }

    private void Build(
        PartyCartCharacterOption character,
        int carType,
        string cosmeticIdOverride,
        string topperIdOverride,
        string underglowIdOverride,
        string trailIdOverride,
        bool showTrailPlume,
        bool isStudioShowcase)
    {
        string charId = character.id ?? PartyCartCharacterVehicleApplier.IdPotHead;
        int speedLvl = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Speed);
        int handlingLvl = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Handling);
        int accuracyLvl = PartyCartEconomy.GetTotalBoxes(character, PartyCartStatType.Accuracy);

        string paintId = !string.IsNullOrWhiteSpace(cosmeticIdOverride)
            ? cosmeticIdOverride
            : PartyCartEconomy.GetEquippedCosmeticId(charId);
        string topperId = !string.IsNullOrWhiteSpace(topperIdOverride)
            ? topperIdOverride
            : PartyCartEconomy.GetEquippedTopperId(charId);
        string underglowId = !string.IsNullOrWhiteSpace(underglowIdOverride)
            ? underglowIdOverride
            : PartyCartEconomy.GetEquippedUnderglowId(charId);
        string trailId = !string.IsNullOrWhiteSpace(trailIdOverride)
            ? trailIdOverride
            : PartyCartEconomy.GetEquippedTrailId(charId);

        var paint = PartyCartCosmetics.GetOption(charId, paintId);
        var topper = PartyCartCosmetics.GetTopper(topperId);
        activeUnderglow = PartyCartCosmetics.GetUnderglow(underglowId);
        activeTrail = PartyCartCosmetics.GetTrail(trailId);

        KartAnchorProfile anchors = GetAnchorProfile(carType);

        Material carbonMat = MakeLitMat("Cosmetic_Carbon", new Color(0.11f, 0.13f, 0.17f), 0.35f, 0.62f);
        Material chromeMat = MakeLitMat("Cosmetic_Chrome", new Color(0.76f, 0.80f, 0.85f), 0.88f, 0.82f);
        Material accentMat = MakeLitMat("Cosmetic_Accent", paint.AccentColor, 0.35f, 0.68f);
        Material goldMat = MakeLitMat("Cosmetic_Gold", new Color(0.98f, 0.78f, 0.16f), 0.85f, 0.84f);

        // 1. SPEED UPGRADE VISUALS (Lv4 Twin Exhausts -> Lv5 Turbo Nitro Thrusters)
        if (speedLvl >= 5)
        {
            nitroGlowMat = MakeEmissiveMat("Cosmetic_NitroGlow", activeTrail.EvaluatePrimary(0f), 2.5f);
            BuildNitroThrusters(chromeMat, carbonMat, nitroGlowMat, anchors.ExhaustPos);
        }
        else if (speedLvl >= 4)
        {
            BuildTwinExhausts(chromeMat, carbonMat, anchors.ExhaustPos);
        }

        // 2. HANDLING UPGRADE VISUALS (Lv4 Side Aero Skirts -> Lv5 Pro Carbon GT Wing)
        if (handlingLvl >= 4)
        {
            BuildSideSkirts(carbonMat, accentMat, anchors.SideSkirtPos, anchors.SideSkirtLength);
        }
        if (handlingLvl >= 5)
        {
            BuildGtRearWing(carbonMat, accentMat, anchors.GtWingPos, anchors.GtWingSpan, anchors.GtWingStrutHeight);
        }

        // 3. ACCURACY UPGRADE VISUALS (Lv4 Front Splitter -> Lv5 Dorsal Aero Fin)
        if (accuracyLvl >= 4)
        {
            BuildFrontSplitter(carbonMat, goldMat, anchors.SplitterPos, anchors.SplitterWidth, anchors.SplitterDepth);
        }
        if (accuracyLvl >= 5)
        {
            BuildDorsalFin(carbonMat, accentMat, anchors.DorsalFinPos, anchors.DorsalFinHeight, anchors.DorsalFinDepth);
        }

        // 4. COSMETIC 3D TOPPER
        if (topper != null && !topper.IsDefault)
        {
            if (string.Equals(topper.Id, "crown", System.StringComparison.OrdinalIgnoreCase))
            {
                BuildGoldenCrown(goldMat, anchors.CrownPos, anchors.CrownTiltX, anchors.CrownScale);
            }
            else if (string.Equals(topper.Id, "halo", System.StringComparison.OrdinalIgnoreCase))
            {
                BuildNeonHalo(anchors.HaloPos, anchors.HaloRadius, anchors.HaloTiltX);
            }
            else if (string.Equals(topper.Id, "horns", System.StringComparison.OrdinalIgnoreCase))
            {
                BuildDevilHorns(anchors.HornPos, anchors.HornCenterX, anchors.HornScale);
            }
            else if (string.Equals(topper.Id, "nitro", System.StringComparison.OrdinalIgnoreCase))
            {
                BuildNitroPack(goldMat, anchors.NitroPackPos, anchors.NitroTiltX);
            }
        }

        // 5. NEON UNDERGLOW
        if (activeUnderglow != null && !activeUnderglow.IsDefault)
        {
            BuildUnderglow(activeUnderglow, anchors.UnderglowY, isStudioShowcase);
        }

        // 6. OPTIONAL 3D EXHAUST TRAIL FLAME PLUME (used by Garage Shop Trail tab showcase)
        if (showTrailPlume && activeTrail != null)
        {
            BuildShowcaseTrailPlumes(anchors.ExhaustPos, speedLvl >= 5 ? -0.24f : (speedLvl >= 4 ? -0.18f : -0.06f), isStudioShowcase);
        }
    }

    private static KartAnchorProfile GetAnchorProfile(int carType)
    {
        if (carType == 1)
        {
            // Cardboard Mask (carType=1): tilted giant box top (Z=-0.18, Y=1.086), narrow rear engine block (X=±0.21),
            // mid side-pods (X=±0.395), stock high wing (Y=0.35..0.466), front bar (Y=-0.467, X=±0.47).
            return new KartAnchorProfile
            {
                CrownPos = new Vector3(0.020f, 1.086f, -0.180f),
                CrownTiltX = -8f,
                CrownScale = 1.22f,
                HaloPos = new Vector3(0.020f, 1.260f, -0.195f),
                HaloRadius = 0.275f,
                HaloTiltX = -6f,
                HornPos = new Vector3(0.342f, 1.000f, -0.130f),
                HornCenterX = 0.020f,
                HornScale = 1.12f,
                NitroPackPos = new Vector3(0.175f, 0.395f, -0.645f),
                NitroTiltX = 52f,
                ExhaustPos = new Vector3(0.155f, -0.340f, -0.865f),
                SideSkirtPos = new Vector3(0.415f, -0.455f, 0.040f),
                SideSkirtLength = 0.56f,
                GtWingPos = new Vector3(0f, 0.355f, -0.860f),
                GtWingSpan = 1.06f,
                GtWingStrutHeight = 0.245f,
                SplitterPos = new Vector3(0f, -0.482f, 0.905f),
                SplitterWidth = 0.88f,
                SplitterDepth = 0.24f,
                DorsalFinPos = new Vector3(0f, 0.365f, -0.730f),
                DorsalFinHeight = 0.28f,
                DorsalFinDepth = 0.22f,
                UnderglowY = -0.545f
            };
        }

        if (carType == 2)
        {
            // Robber Car (carType=2): rounded ski-mask head (Z=-0.115, top Y=0.788), wide doors (X=±0.485),
            // wingless sloped trunk (Y=+0.11 at Z=-0.60 down to Y=-0.03 at Z=-0.85), silver front bumper (Y=-0.499).
            return new KartAnchorProfile
            {
                CrownPos = new Vector3(0f, 0.745f, -0.115f),
                CrownTiltX = 0f,
                CrownScale = 1.00f,
                HaloPos = new Vector3(0f, 0.925f, -0.115f),
                HaloRadius = 0.220f,
                HaloTiltX = 0f,
                HornPos = new Vector3(0.162f, 0.668f, -0.100f),
                HornCenterX = 0f,
                HornScale = 1.00f,
                NitroPackPos = new Vector3(0.150f, 0.145f, -0.600f),
                NitroTiltX = 58f,
                ExhaustPos = new Vector3(0.240f, -0.345f, -0.885f),
                SideSkirtPos = new Vector3(0.492f, -0.435f, -0.025f),
                SideSkirtLength = 0.56f,
                GtWingPos = new Vector3(0f, -0.020f, -0.775f),
                GtWingSpan = 1.06f,
                GtWingStrutHeight = 0.280f,
                SplitterPos = new Vector3(0f, -0.488f, 0.905f),
                SplitterWidth = 0.84f,
                SplitterDepth = 0.24f,
                DorsalFinPos = new Vector3(0f, 0.085f, -0.600f),
                DorsalFinHeight = 0.30f,
                DorsalFinDepth = 0.25f,
                UnderglowY = -0.545f
            };
        }

        // Pot Head (carType=0): pot lid dome (Z=-0.371, rim Y=0.505, knob Y=0.585, right loop handle +X=0.22 Z=-0.395),
        // mid sill (X=±0.415, Y=-0.465), stock wing (Y=0.14..0.214), narrow rounded nose (X=±0.34).
        return new KartAnchorProfile
        {
            CrownPos = new Vector3(0f, 0.520f, -0.371f),
            CrownTiltX = 0f,
            CrownScale = 1.00f,
            HaloPos = new Vector3(0f, 0.720f, -0.371f),
            HaloRadius = 0.215f,
            HaloTiltX = 0f,
            HornPos = new Vector3(0.142f, 0.482f, -0.340f),
            HornCenterX = 0f,
            HornScale = 0.98f,
            NitroPackPos = new Vector3(0.155f, 0.210f, -0.625f),
            NitroTiltX = 58f,
            ExhaustPos = new Vector3(0.210f, -0.325f, -0.880f),
            SideSkirtPos = new Vector3(0.425f, -0.425f, 0.020f),
            SideSkirtLength = 0.62f,
            GtWingPos = new Vector3(0f, 0.145f, -0.860f),
            GtWingSpan = 1.08f,
            GtWingStrutHeight = 0.235f,
            SplitterPos = new Vector3(0f, -0.465f, 0.905f),
            SplitterWidth = 0.66f,
            SplitterDepth = 0.23f,
            DorsalFinPos = new Vector3(0f, 0.125f, -0.680f),
            DorsalFinHeight = 0.29f,
            DorsalFinDepth = 0.24f,
            UnderglowY = -0.545f
        };
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (floatingHalo != null)
        {
            floatingHalo.localPosition = haloBasePos + Vector3.up * (Mathf.Sin(t * 3.6f) * 0.028f);
            floatingHalo.Rotate(0f, 55f * Time.unscaledDeltaTime, 0f, Space.Self);
        }
        if (underglowMat != null && activeUnderglow != null && activeUnderglow.IsRgb)
        {
            Color c = activeUnderglow.EvaluateColor(t);
            c.a = 0.88f;
            if (underglowMat.HasProperty("_BaseColor")) underglowMat.SetColor("_BaseColor", c);
            if (underglowMat.HasProperty("_Color")) underglowMat.SetColor("_Color", c);
        }
        if (nitroGlowMat != null && activeTrail != null && activeTrail.IsRgb)
        {
            Color c = activeTrail.EvaluatePrimary(t);
            if (nitroGlowMat.HasProperty("_EmissionColor")) nitroGlowMat.SetColor("_EmissionColor", c * 2.5f);
            if (nitroGlowMat.HasProperty("_BaseColor")) nitroGlowMat.SetColor("_BaseColor", c);
        }
        if (trailPlumeLeft != null && trailPlumeRight != null && activeTrail != null)
        {
            float pulse = 0.90f + Mathf.Sin(t * 28f) * 0.12f;
            Vector3 s = new Vector3(1f, pulse, 1f);
            trailPlumeLeft.localScale = s;
            trailPlumeRight.localScale = s;

            if (activeTrail.IsRgb)
            {
                Color pCol = activeTrail.EvaluatePrimary(t);
                Color sCol = activeTrail.EvaluateSecondary(t);
                pCol.a = 0.86f;
                sCol.a = 0.95f;
                if (trailPlumeOuterMat != null && trailPlumeOuterMat.HasProperty("_BaseColor")) trailPlumeOuterMat.SetColor("_BaseColor", pCol);
                if (trailPlumeInnerMat != null && trailPlumeInnerMat.HasProperty("_BaseColor")) trailPlumeInnerMat.SetColor("_BaseColor", sCol);
            }
        }
    }

    private void BuildTwinExhausts(Material chrome, Material dark, Vector3 anchor)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var pipe = CreatePart("Upgrade_Exhaust_" + (side < 0 ? "L" : "R"),
                BuildTubeMesh("ExhaustPipe", 0.056f, 0.066f, 0.34f, 14, true), chrome, transform);
            pipe.localPosition = new Vector3(side * anchor.x, anchor.y, anchor.z);
            pipe.localRotation = Quaternion.Euler(-12f, -side * 6f, 0f);

            var tip = CreatePart("ExhaustTip", BuildDiscMesh("ExhaustBore", 0.045f, 12), dark, pipe);
            tip.localPosition = new Vector3(0f, 0f, -0.172f);
            tip.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }
    }

    private void BuildNitroThrusters(Material chrome, Material carbon, Material glowMat, Vector3 anchor)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var barrel = CreatePart("Upgrade_NitroThruster_" + (side < 0 ? "L" : "R"),
                BuildTubeMesh("NitroBarrel", 0.088f, 0.072f, 0.44f, 16, true), carbon, transform);
            barrel.localPosition = new Vector3(side * (anchor.x + 0.015f), anchor.y + 0.025f, anchor.z);
            barrel.localRotation = Quaternion.Euler(-14f, -side * 6f, 0f);

            var collar = CreatePart("NitroCollar", BuildTubeMesh("NitroCollar", 0.095f, 0.095f, 0.085f, 16, true), chrome, barrel);
            collar.localPosition = new Vector3(0f, 0f, -0.145f);

            var core = CreatePart("NitroGlowCore", BuildDiscMesh("NitroGlowDisc", 0.074f, 14), glowMat, barrel);
            core.localPosition = new Vector3(0f, 0f, -0.222f);
            core.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }
    }

    private void BuildSideSkirts(Material carbon, Material accent, Vector3 anchor, float length)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            var skirt = CreatePart("Upgrade_SideSkirt_" + (side < 0 ? "L" : "R"),
                BuildBoxMesh("AeroSkirt", new Vector3(0.095f, 0.044f, length)), carbon, transform);
            skirt.localPosition = new Vector3(side * anchor.x, anchor.y, anchor.z);

            var trim = CreatePart("SkirtAccent",
                BuildBoxMesh("SkirtTrim", new Vector3(0.024f, 0.026f, length - 0.04f)), accent, skirt);
            trim.localPosition = new Vector3(side * 0.046f, 0.010f, 0f);
        }
    }

    private void BuildGtRearWing(Material carbon, Material accent, Vector3 anchor, float span, float strutHeight)
    {
        var wingRoot = new GameObject("Upgrade_GTWing").transform;
        wingRoot.SetParent(transform, false);
        wingRoot.localPosition = anchor;

        // Main upper carbon aero blade
        var blade = CreatePart("GTWing_Blade", BuildBoxMesh("GTBlade", new Vector3(span, 0.036f, 0.24f)), carbon, wingRoot);
        blade.localPosition = new Vector3(0f, strutHeight, -0.075f);
        blade.localRotation = Quaternion.Euler(11f, 0f, 0f);

        // Dual struts connecting cleanly from anchor base up to blade
        for (int side = -1; side <= 1; side += 2)
        {
            var strut = CreatePart("GTWing_Strut_" + side,
                BuildBoxMesh("GTStrut", new Vector3(0.032f, strutHeight + 0.05f, 0.095f)), carbon, wingRoot);
            strut.localPosition = new Vector3(side * 0.24f, strutHeight * 0.48f, -0.035f);
            strut.localRotation = Quaternion.Euler(-14f, 0f, 0f);

            var endplate = CreatePart("GTWing_Plate_" + side,
                BuildBoxMesh("GTPlate", new Vector3(0.030f, 0.16f, 0.29f)), accent, wingRoot);
            endplate.localPosition = new Vector3(side * (span * 0.5f + 0.01f), strutHeight, -0.075f);
            endplate.localRotation = Quaternion.Euler(11f, 0f, 0f);
        }
    }

    private void BuildFrontSplitter(Material carbon, Material gold, Vector3 anchor, float width, float depth)
    {
        var lip = CreatePart("Upgrade_FrontSplitter",
            BuildBoxMesh("FrontSplitter", new Vector3(width, 0.034f, depth)), carbon, transform);
        lip.localPosition = anchor;

        float rodSpan = Mathf.Min(0.20f, width * 0.28f);
        for (int side = -1; side <= 1; side += 2)
        {
            var rod = CreatePart("SplitterRod_" + side,
                BuildTubeMesh("SplitterRod", 0.012f, 0.012f, 0.17f, 8, true), gold, lip);
            rod.localPosition = new Vector3(side * rodSpan, 0.068f, -0.02f);
            rod.localRotation = Quaternion.Euler(52f, 0f, 0f);
        }
    }

    private void BuildDorsalFin(Material carbon, Material accent, Vector3 anchor, float height, float depth)
    {
        var fin = CreatePart("Upgrade_DorsalFin", BuildFinMesh("DorsalFin", 0.034f, height, depth), carbon, transform);
        fin.localPosition = anchor;

        var tip = CreatePart("FinTip", BuildBoxMesh("FinTip", new Vector3(0.042f, 0.044f, depth * 0.48f)), accent, fin);
        tip.localPosition = new Vector3(0f, height * 0.78f, -depth * 0.14f);
    }

    private void BuildGoldenCrown(Material gold, Vector3 crownPos, float tiltX, float scale)
    {
        var root = new GameObject("Topper_GoldenCrown").transform;
        root.SetParent(transform, false);
        root.localPosition = crownPos;
        root.localRotation = Quaternion.Euler(tiltX, 0f, 0f);
        root.localScale = Vector3.one * scale;

        var band = CreatePart("CrownBand", BuildCrownRingMesh("CrownBand", 0.128f, 0.158f, 0.072f, 20), gold, root);
        band.localPosition = new Vector3(0f, 0.036f, 0f);

        Material ruby = MakeLitMat("CrownRuby", new Color(0.92f, 0.15f, 0.20f), 0.22f, 0.92f);
        Material sapphire = MakeLitMat("CrownSapphire", new Color(0.16f, 0.68f, 0.98f), 0.22f, 0.92f);
        const int spikes = 6;
        for (int i = 0; i < spikes; i++)
        {
            float a = (i / (float)spikes) * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            Vector3 p = new Vector3(ca * 0.142f, 0.066f, sa * 0.142f);
            var spike = CreatePart("Spike_" + i, BuildConeMesh("CrownSpike", 0.038f, 0.095f, 8), gold, root);
            spike.localPosition = p;
            spike.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);

            var orb = CreatePart("SpikeOrb_" + i, BuildSphereMesh("CrownOrb", 0.019f, 8, 6), gold, root);
            orb.localPosition = new Vector3(ca * 0.142f, 0.164f, sa * 0.142f);

            Material gemMat = (i & 1) == 0 ? ruby : sapphire;
            var gem = CreatePart("Gem_" + i, BuildBoxMesh("CrownGem", new Vector3(0.026f, 0.026f, 0.026f)), gemMat, root);
            gem.localPosition = new Vector3(ca * 0.158f, 0.036f, sa * 0.158f);
            gem.localRotation = Quaternion.Euler(45f, -a * Mathf.Rad2Deg, 45f);
        }
    }

    private void BuildNeonHalo(Vector3 center, float majorRadius, float tiltX)
    {
        Material haloMat = MakeEmissiveMat("Topper_HaloGlow", new Color(0.14f, 0.88f, 1.0f), 2.8f);
        var halo = CreatePart("Topper_NeonHalo", BuildTorusMesh("NeonHalo", majorRadius, 0.028f, 28, 12), haloMat, transform);
        halo.localPosition = center;
        halo.localRotation = Quaternion.Euler(tiltX, 0f, 0f);
        floatingHalo = halo;
        haloBasePos = center;
    }

    private void BuildDevilHorns(Vector3 anchor, float centerX, float scale)
    {
        Material hornMat = MakeLitMat("Topper_Horns", new Color(0.88f, 0.13f, 0.15f), 0.25f, 0.80f);
        for (int side = -1; side <= 1; side += 2)
        {
            var horn = CreatePart("Topper_Horn_" + (side < 0 ? "L" : "R"),
                BuildCurvedHornMesh("DevilHorn_" + side, 0.050f * scale, 0.22f * scale, 0.095f * scale, -0.055f * scale, 9, 10, side),
                hornMat, transform);
            horn.localPosition = new Vector3(centerX + side * anchor.x, anchor.y, anchor.z);
        }
    }

    private void BuildNitroPack(Material gold, Vector3 anchor, float tiltX)
    {
        Material tankBlue = MakeLitMat("Topper_NitroBlue", new Color(0.08f, 0.56f, 0.92f), 0.55f, 0.82f);
        Material valveRed = MakeLitMat("Topper_NitroRed", new Color(0.92f, 0.20f, 0.18f), 0.3f, 0.7f);
        for (int side = -1; side <= 1; side += 2)
        {
            var tank = CreatePart("Topper_NitroTank_" + (side < 0 ? "L" : "R"),
                BuildTubeMesh("NitroTank", 0.068f, 0.068f, 0.28f, 14, true), tankBlue, transform);
            tank.localPosition = new Vector3(side * anchor.x, anchor.y, anchor.z);
            tank.localRotation = Quaternion.Euler(tiltX, 0f, 0f);

            var strap = CreatePart("Strap", BuildTubeMesh("NitroStrap", 0.074f, 0.074f, 0.044f, 14, true), gold, tank);
            strap.localPosition = Vector3.zero;

            var cap = CreatePart("Valve", BuildConeMesh("NitroValve", 0.042f, 0.062f, 10), valveRed, tank);
            cap.localPosition = new Vector3(0f, 0f, -0.140f);
            cap.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }
    }

    private void BuildUnderglow(PartyCartUnderglowOption opt, float localY, bool isStudioShowcase)
    {
        Material baseMat = Resources.Load<Material>("PartyCart/DriftSpark");
        if (baseMat != null)
        {
            underglowMat = new Material(baseMat) { name = "Cosmetic_Underglow_" + opt.Id };
        }
        else
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            if (unlit == null) return;
            underglowMat = new Material(unlit) { name = "Cosmetic_Underglow_" + opt.Id };
        }

        Color col = opt.EvaluateColor(0f);
        col.a = isStudioShowcase ? 0.94f : 0.88f;
        underglowMat.SetOverrideTag("RenderType", "Transparent");
        if (underglowMat.HasProperty("_Surface")) underglowMat.SetFloat("_Surface", 1f);
        if (underglowMat.HasProperty("_Blend")) underglowMat.SetFloat("_Blend", isStudioShowcase ? 0f : 2f);
        if (underglowMat.HasProperty("_Cull")) underglowMat.SetFloat("_Cull", 0f);
        if (underglowMat.HasProperty("_SrcBlend")) underglowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (underglowMat.HasProperty("_DstBlend")) underglowMat.SetFloat("_DstBlend", (float)(isStudioShowcase ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
        if (underglowMat.HasProperty("_SrcBlendAlpha")) underglowMat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (underglowMat.HasProperty("_DstBlendAlpha")) underglowMat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (underglowMat.HasProperty("_ZWrite")) underglowMat.SetFloat("_ZWrite", 0f);
        if (underglowMat.HasProperty("_BaseColor")) underglowMat.SetColor("_BaseColor", col);
        if (underglowMat.HasProperty("_Color")) underglowMat.SetColor("_Color", col);

        Texture2D glowTex = GetOrCreateUnderglowTexture();
        if (glowTex != null && underglowMat.HasProperty("_BaseMap")) underglowMat.SetTexture("_BaseMap", glowTex);
        underglowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        underglowMat.renderQueue = 3000;
        runtimeMaterials.Add(underglowMat);

        var glow = CreatePart("Cosmetic_NeonUnderglow", BuildDiscMesh("UnderglowDisc", 1.0f, 28), underglowMat, transform);
        glow.localPosition = new Vector3(0f, localY, 0f);
        glow.localScale = new Vector3(1.22f, 1f, 1.58f);
    }

    private void BuildShowcaseTrailPlumes(Vector3 exhaustAnchor, float zRearShift, bool isStudioShowcase)
    {
        Color pCol = activeTrail.EvaluatePrimary(0f);
        Color sCol = activeTrail.EvaluateSecondary(0f);
        pCol.a = isStudioShowcase ? 0.90f : 0.86f;
        sCol.a = 0.96f;

        trailPlumeOuterMat = MakeTrailMat("ShowcaseTrailOuter", pCol, isStudioShowcase);
        trailPlumeInnerMat = MakeTrailMat("ShowcaseTrailInner", sCol, isStudioShowcase);
        if (trailPlumeOuterMat == null || trailPlumeInnerMat == null) return;

        for (int side = -1; side <= 1; side += 2)
        {
            var plumeRoot = new GameObject("Showcase_TrailPlume_" + (side < 0 ? "L" : "R")).transform;
            plumeRoot.SetParent(transform, false);
            plumeRoot.localPosition = new Vector3(side * exhaustAnchor.x, exhaustAnchor.y + 0.02f, exhaustAnchor.z + zRearShift);
            plumeRoot.localRotation = Quaternion.Euler(-96f, -side * 6f, 0f);

            var outer = CreatePart("PlumeOuter", BuildConeMesh("TrailPlumeOuter", 0.075f, 0.56f, 12), trailPlumeOuterMat, plumeRoot);
            outer.localPosition = Vector3.zero;

            var inner = CreatePart("PlumeInner", BuildConeMesh("TrailPlumeInner", 0.042f, 0.36f, 10), trailPlumeInnerMat, plumeRoot);
            inner.localPosition = new Vector3(0f, 0.01f, 0f);

            if (side < 0) trailPlumeLeft = plumeRoot;
            else trailPlumeRight = plumeRoot;
        }
    }

    private Material MakeTrailMat(string name, Color col, bool isStudioShowcase)
    {
        Material baseMat = Resources.Load<Material>("PartyCart/DriftSpark");
        Material mat;
        if (baseMat != null)
        {
            mat = new Material(baseMat) { name = name };
        }
        else
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (unlit == null) return null;
            mat = new Material(unlit) { name = name };
        }
        mat.SetOverrideTag("RenderType", "Transparent");
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", isStudioShowcase ? 0f : 2f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(isStudioShowcase ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3010;
        runtimeMaterials.Add(mat);
        return mat;
    }

    private static Texture2D GetOrCreateUnderglowTexture()
    {
        if (cachedUnderglowTex != null) return cachedUnderglowTex;

        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "PartyCartUnderglowPool",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color[size * size];
        float inv = 2f / size;
        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) * inv - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) * inv - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float fade = Mathf.Clamp01(1f - r);
                // Soft inner ground pool + crisp bright neon tube ring around r = 0.68
                float pool = Mathf.Pow(fade, 1.55f) * 0.58f;
                float ringDist = Mathf.Abs(r - 0.68f);
                float ring = Mathf.Exp(-ringDist * ringDist * 140f) * 0.92f;
                float a = Mathf.Clamp01((pool + ring) * Mathf.SmoothStep(1f, 0.82f, r));
                pixels[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(false, true);
        cachedUnderglowTex = tex;
        return cachedUnderglowTex;
    }

    private Transform CreatePart(string name, Mesh mesh, Material mat, Transform parent)
    {
        runtimeMeshes.Add(mesh);
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    private Material MakeLitMat(string name, Color col, float metallic, float smoothness)
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit")
            ?? Shader.Find("Universal Render Pipeline/Simple Lit")
            ?? Shader.Find("Standard");
        var mat = new Material(lit) { name = name };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        runtimeMaterials.Add(mat);
        return mat;
    }

    private Material MakeEmissiveMat(string name, Color col, float intensity)
    {
        var mat = MakeLitMat(name, col, 0.1f, 0.85f);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * intensity);
        }
        return mat;
    }

    private static Mesh BuildBoxMesh(string name, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3[] v =
        {
            // Front (+Z)
            new Vector3(-h.x,-h.y, h.z), new Vector3( h.x,-h.y, h.z), new Vector3( h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            // Back (-Z)
            new Vector3( h.x,-h.y,-h.z), new Vector3(-h.x,-h.y,-h.z), new Vector3(-h.x, h.y,-h.z), new Vector3( h.x, h.y,-h.z),
            // Top (+Y)
            new Vector3(-h.x, h.y, h.z), new Vector3( h.x, h.y, h.z), new Vector3( h.x, h.y,-h.z), new Vector3(-h.x, h.y,-h.z),
            // Bottom (-Y)
            new Vector3(-h.x,-h.y,-h.z), new Vector3( h.x,-h.y,-h.z), new Vector3( h.x,-h.y, h.z), new Vector3(-h.x,-h.y, h.z),
            // Right (+X)
            new Vector3( h.x,-h.y, h.z), new Vector3( h.x,-h.y,-h.z), new Vector3( h.x, h.y,-h.z), new Vector3( h.x, h.y, h.z),
            // Left (-X)
            new Vector3(-h.x,-h.y,-h.z), new Vector3(-h.x,-h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y,-h.z)
        };
        // Unity left-handed CW front-face winding: (v1-v0) x (v2-v0) points outward
        int[] tris = new int[36];
        for (int f = 0; f < 6; f++)
        {
            int vi = f * 4, ti = f * 6;
            tris[ti] = vi; tris[ti + 1] = vi + 1; tris[ti + 2] = vi + 2;
            tris[ti + 3] = vi; tris[ti + 4] = vi + 2; tris[ti + 5] = vi + 3;
        }
        var m = new Mesh { name = name };
        m.vertices = v;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildTubeMesh(string name, float rBack, float rFront, float length, int segs, bool capped)
    {
        float hz = length * 0.5f;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rBack, sa * rBack, -hz));
            verts.Add(new Vector3(ca * rFront, sa * rFront, hz));
        }
        for (int s = 0; s < segs; s++)
        {
            int i0 = s * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
            tris.Add(i1); tris.Add(i2); tris.Add(i3);
        }

        if (capped)
        {
            int backCenter = verts.Count;
            verts.Add(new Vector3(0f, 0f, -hz));
            int backRing = verts.Count;
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * rBack, Mathf.Sin(a) * rBack, -hz));
            }
            for (int s = 0; s < segs; s++)
            {
                tris.Add(backCenter); tris.Add(backRing + s + 1); tris.Add(backRing + s);
            }

            int frontCenter = verts.Count;
            verts.Add(new Vector3(0f, 0f, hz));
            int frontRing = verts.Count;
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * rFront, Mathf.Sin(a) * rFront, hz));
            }
            for (int s = 0; s < segs; s++)
            {
                tris.Add(frontCenter); tris.Add(frontRing + s); tris.Add(frontRing + s + 1);
            }
        }

        var m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildCrownRingMesh(string name, float rInner, float rOuter, float height, int segs)
    {
        float hy = height * 0.5f;
        var verts = new List<Vector3>();
        var tris = new List<int>();

        // 4 separate vertex rings for crisp hard edges (outer, inner, top rim, bottom rim)
        int outerStart = verts.Count;
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rOuter, -hy, sa * rOuter));
            verts.Add(new Vector3(ca * rOuter, hy, sa * rOuter));
        }
        for (int s = 0; s < segs; s++)
        {
            int i0 = outerStart + s * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
            tris.Add(i1); tris.Add(i3); tris.Add(i2);
        }

        int innerStart = verts.Count;
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rInner, -hy, sa * rInner));
            verts.Add(new Vector3(ca * rInner, hy, sa * rInner));
        }
        for (int s = 0; s < segs; s++)
        {
            int i0 = innerStart + s * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
            tris.Add(i1); tris.Add(i2); tris.Add(i3);
        }

        int topStart = verts.Count;
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rInner, hy, sa * rInner));
            verts.Add(new Vector3(ca * rOuter, hy, sa * rOuter));
        }
        for (int s = 0; s < segs; s++)
        {
            int i0 = topStart + s * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i2); tris.Add(i1);
            tris.Add(i1); tris.Add(i2); tris.Add(i3);
        }

        int botStart = verts.Count;
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            verts.Add(new Vector3(ca * rInner, -hy, sa * rInner));
            verts.Add(new Vector3(ca * rOuter, -hy, sa * rOuter));
        }
        for (int s = 0; s < segs; s++)
        {
            int i0 = botStart + s * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
            tris.Add(i0); tris.Add(i1); tris.Add(i2);
            tris.Add(i1); tris.Add(i3); tris.Add(i2);
        }

        var m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildConeMesh(string name, float radius, float height, int segs)
    {
        var verts = new List<Vector3> { new Vector3(0f, height, 0f) };
        var tris = new List<int>();
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
        for (int s = 0; s < segs; s++)
        {
            tris.Add(0); tris.Add(s + 2); tris.Add(s + 1);
        }

        int botCenter = verts.Count;
        verts.Add(Vector3.zero);
        int botRing = verts.Count;
        for (int s = 0; s <= segs; s++)
        {
            float a = (s / (float)segs) * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
        for (int s = 0; s < segs; s++)
        {
            tris.Add(botCenter); tris.Add(botRing + s); tris.Add(botRing + s + 1);
        }

        var m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildSphereMesh(string name, float radius, int segs, int rings)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float phi = (r / (float)rings) * Mathf.PI;
            float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
            for (int s = 0; s <= segs; s++)
            {
                float theta = (s / (float)segs) * Mathf.PI * 2f;
                Vector3 n = new Vector3(sp * Mathf.Cos(theta), cp, sp * Mathf.Sin(theta));
                verts.Add(n * radius);
                norms.Add(n);
            }
        }
        int stride = segs + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segs; s++)
            {
                int a = r * stride + s, b = a + 1, c = (r + 1) * stride + s, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        var m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildCurvedHornMesh(
        string name, float baseRadius, float height, float sweepX, float sweepZ, int rings, int segs, int sideSign)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();

        Vector3 CurvePoint(float t)
        {
            return new Vector3(
                sideSign * (sweepX * t * t * 1.15f),
                height * (t - 0.14f * t * t),
                sweepZ * (t * 0.45f + 0.55f * t * t));
        }

        // Build rings along curve t in [0, 1)
        for (int r = 0; r < rings; r++)
        {
            float t = r / (float)rings;
            Vector3 c = CurvePoint(t);
            Vector3 cNext = CurvePoint(Mathf.Min(1f, t + 0.02f));
            Vector3 tangent = (cNext - c).normalized;
            Vector3 refUp = Mathf.Abs(Vector3.Dot(tangent, Vector3.forward)) > 0.9f ? Vector3.right : Vector3.forward;
            Vector3 u = Vector3.Cross(tangent, refUp).normalized;
            Vector3 v = Vector3.Cross(u, tangent).normalized;

            float rad = baseRadius * Mathf.Pow(1f - t, 0.78f);
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                verts.Add(c + (Mathf.Cos(a) * u + Mathf.Sin(a) * v) * rad);
            }
        }

        int stride = segs + 1;
        for (int r = 0; r < rings - 1; r++)
        {
            for (int s = 0; s < segs; s++)
            {
                int a = r * stride + s, b = a + 1, c = (r + 1) * stride + s, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        // Sharp tip apex
        int tipIdx = verts.Count;
        verts.Add(CurvePoint(1f));
        int lastRing = (rings - 1) * stride;
        for (int s = 0; s < segs; s++)
        {
            tris.Add(lastRing + s); tris.Add(tipIdx); tris.Add(lastRing + s + 1);
        }

        // Base cap
        int baseCenter = verts.Count;
        verts.Add(CurvePoint(0f));
        for (int s = 0; s < segs; s++)
        {
            tris.Add(baseCenter); tris.Add(s); tris.Add(s + 1);
        }

        var m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildTorusMesh(string name, float majorR, float minorR, int majorSegs, int minorSegs)
    {
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i <= majorSegs; i++)
        {
            float u = (i / (float)majorSegs) * Mathf.PI * 2f;
            float cu = Mathf.Cos(u), su = Mathf.Sin(u);
            Vector3 center = new Vector3(cu * majorR, 0f, su * majorR);
            for (int j = 0; j <= minorSegs; j++)
            {
                float v = (j / (float)minorSegs) * Mathf.PI * 2f;
                float r = majorR + minorR * Mathf.Cos(v);
                Vector3 pos = new Vector3(cu * r, minorR * Mathf.Sin(v), su * r);
                verts.Add(pos);
                norms.Add((pos - center).normalized);
            }
        }
        int stride = minorSegs + 1;
        for (int i = 0; i < majorSegs; i++)
        {
            for (int j = 0; j < minorSegs; j++)
            {
                int a = i * stride + j, b = a + 1, c = (i + 1) * stride + j, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        var m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildFinMesh(string name, float thickness, float height, float depth)
    {
        float ht = thickness * 0.5f;
        Vector3 l0 = new Vector3(-ht, 0f, depth * 0.5f);
        Vector3 l1 = new Vector3(-ht, 0f, -depth * 0.5f);
        Vector3 l2 = new Vector3(-ht, height, -depth * 0.35f);
        Vector3 r0 = new Vector3(ht, 0f, depth * 0.5f);
        Vector3 r1 = new Vector3(ht, 0f, -depth * 0.5f);
        Vector3 r2 = new Vector3(ht, height, -depth * 0.35f);

        // Separate vertices per face so normals are crisp and outward-facing
        Vector3[] v =
        {
            // Left (-X)
            l0, l2, l1,
            // Right (+X)
            r0, r1, r2,
            // Leading edge (+Y/+Z)
            l0, r0, r2, l2,
            // Trailing edge (+Y/-Z)
            l1, l2, r2, r1,
            // Bottom (-Y)
            l0, l1, r1, r0
        };
        int[] tris =
        {
            0, 1, 2,
            3, 4, 5,
            6, 7, 8, 6, 8, 9,
            10, 11, 12, 10, 12, 13,
            14, 15, 16, 14, 16, 17
        };
        var m = new Mesh { name = name };
        m.vertices = v;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildDiscMesh(string name, float radius, int segs)
    {
        var verts = new Vector3[segs + 1];
        var uvs = new Vector2[segs + 1];
        var tris = new int[segs * 3];
        verts[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            verts[i + 1] = new Vector3(c * radius, 0f, s * radius);
            uvs[i + 1] = new Vector2(0.5f + c * 0.48f, 0.5f + s * 0.48f);
            int next = (i + 1) % segs + 1;
            tris[i * 3] = 0; tris[i * 3 + 1] = next; tris[i * 3 + 2] = i + 1;
        }
        var m = new Mesh { name = name };
        m.vertices = verts;
        m.uv = uvs;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
            if (runtimeMaterials[i] != null)
            {
                if (Application.isPlaying) Destroy(runtimeMaterials[i]);
                else DestroyImmediate(runtimeMaterials[i]);
            }
        for (int i = 0; i < runtimeMeshes.Count; i++)
            if (runtimeMeshes[i] != null)
            {
                if (Application.isPlaying) Destroy(runtimeMeshes[i]);
                else DestroyImmediate(runtimeMeshes[i]);
            }
    }
}

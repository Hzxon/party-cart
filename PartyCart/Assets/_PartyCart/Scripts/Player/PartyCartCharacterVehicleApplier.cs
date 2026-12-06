using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menerapkan pilihan karakter/mobil dari PartyCartRaceChoice ke objek Mobil pemain di SampleScene
/// maupun ke Live 3D Studio Showcase di Garage Shop:
/// - Mengatur statistik fisika FungsiGerak (speed, turnSpeed, grip) sesuai 5-kotak status karakter.
/// - Memisahkan roda statis dari mesh FBX mobil ke-2 (Cardboard Mask) dan ke-3 (Robber Car) secara runtime (cached),
///   sehingga ke-4 roda 3D berjari-jari berputar &amp; berbelok persis seperti mobil pertama (Pot Head).
/// - Mengatur posisi poros keempat roda, palet warna shader Party Cart/Racer Materials (_CarType),
///   dan 3D attachments (PartyCartKartCosmeticParts).
/// </summary>
public static class PartyCartCharacterVehicleApplier
{
    public const string IdPotHead = "pot-head";
    public const string IdCardboardMask = "cardboard-mask";
    public const string IdRobberCar = "robber-car";

    private static readonly Dictionary<string, Mesh> CachedBodyMeshes = new Dictionary<string, Mesh>();

    private static readonly string[] LinerNames =
    {
        "FrontLeftFenderLiner",
        "FrontRightFenderLiner",
        "RearLeftFenderLiner",
        "RearRightFenderLiner"
    };

    private static readonly Vector3[] PotHeadAxles =
    {
        new Vector3(-0.500f, -0.335f,  0.625f),
        new Vector3( 0.500f, -0.335f,  0.625f),
        new Vector3(-0.500f, -0.335f, -0.610f),
        new Vector3( 0.500f, -0.335f, -0.610f)
    };

    private static readonly Vector3[] CardboardAxles =
    {
        new Vector3(-0.508f, -0.335f,  0.596f),
        new Vector3( 0.508f, -0.335f,  0.596f),
        new Vector3(-0.512f, -0.335f, -0.594f),
        new Vector3( 0.512f, -0.335f, -0.594f)
    };

    private static readonly Vector3[] RobberAxles =
    {
        new Vector3(-0.515f, -0.335f,  0.524f),
        new Vector3( 0.515f, -0.335f,  0.524f),
        new Vector3(-0.530f, -0.335f, -0.582f),
        new Vector3( 0.530f, -0.335f, -0.582f)
    };

    private static Mesh defaultPotHeadBodyMesh;
    private static Material defaultPotHeadBodyMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCaches()
    {
        CachedBodyMeshes.Clear();
        defaultPotHeadBodyMesh = null;
        defaultPotHeadBodyMaterial = null;
    }

    public static PartyCartCharacterOption GetSelectedCharacterOption()
    {
        var catalog = Resources.Load<PartyCartRaceCatalog>("PartyCart/RaceCatalog");
        string selectedId = PartyCartRaceChoice.CharacterId;
        if (string.IsNullOrWhiteSpace(selectedId) || !PartyCartEconomy.IsUnlocked(selectedId))
        {
            selectedId = IdPotHead;
        }

        PartyCartCharacterOption selected = null;
        if (catalog != null && catalog.characters != null)
        {
            for (int i = 0; i < catalog.characters.Length; i++)
            {
                var entry = catalog.characters[i];
                if (entry != null && string.Equals(entry.id, selectedId, StringComparison.OrdinalIgnoreCase))
                {
                    selected = entry;
                    break;
                }
            }
            if (selected == null && catalog.characters.Length > 0)
            {
                selected = catalog.characters[0];
            }
        }
        return selected;
    }

    public static void ApplyToPlayer(FungsiGerak driver)
    {
        if (driver == null) return;

        PartyCartCharacterOption selected = GetSelectedCharacterOption();
        string selectedId = selected != null && !string.IsNullOrWhiteSpace(selected.id) ? selected.id : IdPotHead;

        if (selected != null)
        {
            // Nilai scene (Mobil: speed 30, acceleration 10) jadi acuan. Akselerasi & deselerasi ikut diskalakan
            // supaya waktu mencapai top speed sama (~3 dtk) untuk semua mobil; mobil cepat tidak terasa "berat".
            float baseSpeed = Mathf.Max(0.1f, driver.speed);
            float effectiveSpeed = PartyCartEconomy.GetEffectiveSpeed(selected);
            if (effectiveSpeed > 0.01f)
            {
                float ratio = effectiveSpeed / baseSpeed;
                driver.speed = effectiveSpeed;
                driver.acceleration *= ratio;
                driver.deceleration *= ratio;
            }
            float effectiveTurn = PartyCartEconomy.GetEffectiveTurnSpeed(selected);
            float effectiveGrip = PartyCartEconomy.GetEffectiveGrip(selected);
            if (effectiveTurn > 0.01f) driver.turnSpeed = effectiveTurn;
            if (effectiveGrip > 0.01f) driver.grip = effectiveGrip;
            selectedId = selected.id;
        }

        Transform visual = driver.transform.Find("PotHeadVisual");
        if (visual == null) return;

        Transform bodyTransform = visual.Find("Body");
        if (bodyTransform == null) return;

        var bodyFilter = bodyTransform.GetComponent<MeshFilter>();
        var bodyRenderer = bodyTransform.GetComponent<MeshRenderer>();
        if (bodyFilter == null || bodyRenderer == null) return;

        if (defaultPotHeadBodyMesh == null && bodyFilter.sharedMesh != null)
        {
            defaultPotHeadBodyMesh = bodyFilter.sharedMesh;
        }
        if (defaultPotHeadBodyMaterial == null && bodyRenderer.sharedMaterial != null)
        {
            defaultPotHeadBodyMaterial = bodyRenderer.sharedMaterial;
        }

        Material[] baseFenderMats = new Material[4];
        for (int i = 0; i < LinerNames.Length; i++)
        {
            Transform liner = visual.Find(LinerNames[i]);
            var mr = liner != null ? liner.GetComponent<MeshRenderer>() : null;
            if (mr != null) baseFenderMats[i] = mr.sharedMaterial;
        }

        ApplyCharacterToVisual(
            visual,
            selected,
            defaultPotHeadBodyMesh,
            defaultPotHeadBodyMaterial,
            baseFenderMats);
    }

    public static bool TryResolvePotHeadStudioAssets(
        PartyCartRaceCatalog catalog,
        out Mesh bodyMesh,
        out Material bodyMat,
        out Material rimMat,
        out Material tireMat,
        out Mesh[] rotatingWheels,
        out Mesh[] fenderMeshes,
        out Material[] fenderMats)
    {
        bodyMesh = catalog != null ? catalog.potHeadBodyMesh : null;
        bodyMat = catalog != null ? catalog.potHeadBodyMaterial : null;
        rimMat = catalog != null ? catalog.wheelRimMaterial : null;
        tireMat = catalog != null ? catalog.tireRubberMaterial : null;
        rotatingWheels = catalog != null ? catalog.wheelRotatingMeshes : null;
        fenderMeshes = catalog != null ? catalog.wheelFenderMeshes : null;
        fenderMats = catalog != null ? catalog.wheelFenderMaterials : null;

#if UNITY_EDITOR
        if (bodyMesh == null)
            bodyMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_PartyCart/Models/PotHeadRacer/Body.asset");
        if (bodyMat == null)
            bodyMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_PartyCart/Materials/PartyCartBodyPaint.mat");
        if (rimMat == null)
            rimMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_PartyCart/Materials/Liveries/WeekendClub_Rim.mat");
        if (tireMat == null)
            tireMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_PartyCart/Models/PotHeadRacer/SeparatedWheels/TireRubber.mat");

        string[] names = { "FrontLeft", "FrontRight", "RearLeft", "RearRight" };
        if (rotatingWheels == null || rotatingWheels.Length != 4) rotatingWheels = new Mesh[4];
        if (fenderMeshes == null || fenderMeshes.Length != 4) fenderMeshes = new Mesh[4];
        if (fenderMats == null || fenderMats.Length != 4) fenderMats = new Material[4];
        for (int i = 0; i < 4; i++)
        {
            if (rotatingWheels[i] == null)
                rotatingWheels[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/_PartyCart/Models/PotHeadRacer/SeparatedWheels/{names[i]}_Rotating.asset");
            if (fenderMeshes[i] == null)
                fenderMeshes[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/_PartyCart/Models/PotHeadRacer/SeparatedWheels/{names[i]}_FixedLiner.asset");
            if (fenderMats[i] == null)
                fenderMats[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/_PartyCart/Materials/Liveries/WeekendClub_{names[i]}FenderLiner.mat");
        }
#endif

        return bodyMesh != null && bodyMat != null && rotatingWheels != null && rotatingWheels.Length == 4
            && rotatingWheels[0] != null && rotatingWheels[1] != null && rotatingWheels[2] != null && rotatingWheels[3] != null;
    }

    public static GameObject CreateStudioVisualHierarchy(PartyCartRaceCatalog catalog, Transform parent)
    {
        if (!TryResolvePotHeadStudioAssets(catalog, out Mesh bodyMesh, out Material bodyMat,
            out Material rimMat, out Material tireMat, out Mesh[] rotatingWheels,
            out Mesh[] fenderMeshes, out Material[] fenderMats))
        {
            return null;
        }

        var visualGo = new GameObject("PotHeadVisual");
        visualGo.transform.SetParent(parent, false);
        visualGo.transform.localPosition = Vector3.zero;
        visualGo.transform.localRotation = Quaternion.identity;
        visualGo.transform.localScale = Vector3.one;

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(visualGo.transform, false);
        bodyGo.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
        var bodyMr = bodyGo.AddComponent<MeshRenderer>();
        bodyMr.sharedMaterial = bodyMat;
        bodyMr.shadowCastingMode = ShadowCastingMode.Off;

        string[] steerNames = { "FrontLeftSteer", "FrontRightSteer", null, null };
        string[] spinNames = { "FrontLeftSpin", "FrontRightSpin", "RearLeftSpin", "RearRightSpin" };
        Material[] wheelMats = (rimMat != null && tireMat != null)
            ? new[] { rimMat, tireMat }
            : (rimMat != null ? new[] { rimMat } : Array.Empty<Material>());

        for (int i = 0; i < 4; i++)
        {
            Transform axleParent = visualGo.transform;
            if (!string.IsNullOrEmpty(steerNames[i]))
            {
                var steerGo = new GameObject(steerNames[i]);
                steerGo.transform.SetParent(visualGo.transform, false);
                steerGo.transform.localPosition = PotHeadAxles[i];
                axleParent = steerGo.transform;
            }

            var spinGo = new GameObject(spinNames[i]);
            spinGo.transform.SetParent(axleParent, false);
            spinGo.transform.localPosition = string.IsNullOrEmpty(steerNames[i]) ? PotHeadAxles[i] : Vector3.zero;

            var meshGo = new GameObject("WheelMesh");
            meshGo.transform.SetParent(spinGo.transform, false);
            meshGo.AddComponent<MeshFilter>().sharedMesh = rotatingWheels[i];
            var wmr = meshGo.AddComponent<MeshRenderer>();
            wmr.sharedMaterials = wheelMats;
            wmr.shadowCastingMode = ShadowCastingMode.Off;

            if (fenderMeshes != null && i < fenderMeshes.Length && fenderMeshes[i] != null)
            {
                var linerGo = new GameObject(LinerNames[i]);
                linerGo.transform.SetParent(visualGo.transform, false);
                linerGo.transform.localPosition = PotHeadAxles[i];
                linerGo.AddComponent<MeshFilter>().sharedMesh = fenderMeshes[i];
                var lmr = linerGo.AddComponent<MeshRenderer>();
                if (fenderMats != null && i < fenderMats.Length) lmr.sharedMaterial = fenderMats[i];
                lmr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        return visualGo;
    }

    public static void ApplyCharacterToVisual(
        Transform visual,
        PartyCartCharacterOption selected,
        Mesh potHeadBodyMesh,
        Material potHeadBodyMat,
        Material[] potHeadFenderBaseMats,
        string cosmeticIdOverride = null,
        string topperIdOverride = null,
        string underglowIdOverride = null,
        string trailIdOverride = null,
        bool showTrailPlume = false,
        List<Material> trackedRuntimeMaterials = null,
        bool isStudioShowcase = false)
    {
        if (visual == null) return;

        string selectedId = selected != null && !string.IsNullOrWhiteSpace(selected.id) ? selected.id : IdPotHead;

        Transform bodyTransform = visual.Find("Body");
        if (bodyTransform == null) return;

        var bodyFilter = bodyTransform.GetComponent<MeshFilter>();
        var bodyRenderer = bodyTransform.GetComponent<MeshRenderer>();
        if (bodyFilter == null || bodyRenderer == null) return;

        int carType = 0;
        if (string.Equals(selectedId, IdCardboardMask, StringComparison.OrdinalIgnoreCase))
            carType = 1;
        else if (string.Equals(selectedId, IdRobberCar, StringComparison.OrdinalIgnoreCase))
            carType = 2;

        string equippedCosmeticId = !string.IsNullOrWhiteSpace(cosmeticIdOverride)
            ? cosmeticIdOverride
            : PartyCartEconomy.GetEquippedCosmeticId(selectedId);

        if (carType == 0)
        {
            bodyTransform.localPosition = Vector3.zero;
            bodyTransform.localRotation = Quaternion.identity;
            bodyTransform.localScale = Vector3.one;
            if (potHeadBodyMesh != null) bodyFilter.sharedMesh = potHeadBodyMesh;
            Material potBaseMat = potHeadBodyMat != null ? potHeadBodyMat : bodyRenderer.sharedMaterial;
            if (potBaseMat != null)
            {
                var runtimeMat = new Material(potBaseMat)
                {
                    name = "PartyCartBodyPaint (" + selectedId + ":" + equippedCosmeticId + ")"
                };
                PartyCartCosmetics.ApplyToMaterial(runtimeMat, selectedId, equippedCosmeticId, false);
                bodyRenderer.sharedMaterial = runtimeMat;
                trackedRuntimeMaterials?.Add(runtimeMat);
            }
            ApplyCosmeticToFenderLiners(visual, selectedId, equippedCosmeticId, potHeadFenderBaseMats, trackedRuntimeMaterials);
            SetWheelAxles(visual, PotHeadAxles[0], PotHeadAxles[1], PotHeadAxles[2], PotHeadAxles[3]);
            SetFenderLinersActive(visual, true);
            PartyCartKartCosmeticParts.ApplyToKart(
                visual, selected, 0,
                equippedCosmeticId, topperIdOverride, underglowIdOverride, trailIdOverride, showTrailPlume, isStudioShowcase);
            return;
        }

        Mesh sourceMesh = ResolveSourceMesh(selected, carType);
        if (sourceMesh != null)
        {
            Mesh splitBody = GetOrBuildBodyMesh(selectedId, sourceMesh, carType, out bool bakedTransform);
            if (splitBody != null)
            {
                bodyFilter.sharedMesh = splitBody;
                if (bakedTransform)
                {
                    bodyTransform.localPosition = Vector3.zero;
                    bodyTransform.localRotation = Quaternion.identity;
                    bodyTransform.localScale = Vector3.one;
                }
                else
                {
                    float yOffset = carType == 1 ? 0.264f : 0.101f;
                    Bounds b = splitBody.bounds;
                    float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                    float scale = maxDim < 0.2f ? 100f : 1f;
                    bool rotX = b.size.y > b.size.z;
                    bodyTransform.localPosition = new Vector3(0f, yOffset, 0f);
                    bodyTransform.localRotation = rotX ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                    bodyTransform.localScale = Vector3.one * scale;
                }
            }
        }

        Material baseMat = potHeadBodyMat != null ? potHeadBodyMat : bodyRenderer.sharedMaterial;
        if (baseMat != null)
        {
            var runtimeMat = new Material(baseMat)
            {
                name = "PartyCartBodyPaint (" + selectedId + ":" + equippedCosmeticId + ")"
            };
            PartyCartCosmetics.ApplyToMaterial(runtimeMat, selectedId, equippedCosmeticId, false);
            bodyRenderer.sharedMaterial = runtimeMat;
            trackedRuntimeMaterials?.Add(runtimeMat);
        }

        if (carType == 1)
        {
            SetWheelAxles(visual, CardboardAxles[0], CardboardAxles[1], CardboardAxles[2], CardboardAxles[3]);
            SetFenderLinersActive(visual, false);
        }
        else
        {
            SetWheelAxles(visual, RobberAxles[0], RobberAxles[1], RobberAxles[2], RobberAxles[3]);
            SetFenderLinersActive(visual, false);
        }

        PartyCartKartCosmeticParts.ApplyToKart(
            visual, selected, carType,
            equippedCosmeticId, topperIdOverride, underglowIdOverride, trailIdOverride, showTrailPlume, isStudioShowcase);
    }

    private static Mesh ResolveSourceMesh(PartyCartCharacterOption option, int carType)
    {
        if (option != null && option.sourceMesh != null)
            return option.sourceMesh;

#if UNITY_EDITOR
        string fbxPath = carType == 1
            ? "Assets/_PartyCart/Models/Cardboard Mask/mii_cardboard_mask_kart.fbx"
            : "Assets/_PartyCart/Models/Robber in Food Car.fbxz/robber_food_car.fbx";

        Mesh loadedMesh = null;
        var assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        if (assets != null)
        {
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Mesh m)
                {
                    loadedMesh = m;
                    break;
                }
            }
        }

        if (loadedMesh != null && !loadedMesh.isReadable)
        {
            var importer = UnityEditor.AssetImporter.GetAtPath(fbxPath) as UnityEditor.ModelImporter;
            if (importer != null)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
            assets = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (assets != null)
            {
                for (int i = 0; i < assets.Length; i++)
                {
                    if (assets[i] is Mesh m)
                    {
                        loadedMesh = m;
                        break;
                    }
                }
            }
        }

        if (loadedMesh != null && option != null)
        {
            option.sourceMesh = loadedMesh;
        }
        if (loadedMesh != null) return loadedMesh;
#endif
        return option != null ? option.sourceMesh : null;
    }

    public static Mesh GetOrBuildBodyMesh(string key, Mesh source, int carType, out bool bakedTransform)
    {
        bakedTransform = false;
        if (source == null) return null;
        if (CachedBodyMeshes.TryGetValue(key, out Mesh cached) && cached != null)
        {
            bakedTransform = true;
            return cached;
        }

        if (!source.isReadable)
        {
            Debug.LogWarning("Source mesh for " + key + " is not readable; using raw mesh with Transform compensation.");
            return source;
        }
        bakedTransform = true;

        Vector3[] srcVerts = source.vertices;
        Vector3[] srcNormals = source.normals;
        Vector2[] srcUv = source.uv;
        int[] srcTris = source.triangles;

        bool hasNormals = srcNormals != null && srcNormals.Length == srcVerts.Length;
        bool hasUv = srcUv != null && srcUv.Length == srcVerts.Length;

        // FBX models have UnitScaleFactor=1.0 (0.01x in mesh vertices, 100x on root Transform)
        // and bakeAxisConversion: 0 (Z-up in raw mesh space: length along Y, height along Z).
        Bounds rawBounds = source.bounds;
        float maxRawDim = Mathf.Max(rawBounds.size.x, Mathf.Max(rawBounds.size.y, rawBounds.size.z));
        float unitScale = maxRawDim < 0.2f ? 100f : 1f;
        bool rotateXMinus90 = rawBounds.size.y > rawBounds.size.z;
        float yOffset = carType == 1 ? 0.264f : 0.101f;

        Vector3[] transformedVerts = new Vector3[srcVerts.Length];
        Vector3[] transformedNormals = hasNormals ? new Vector3[srcVerts.Length] : null;

        for (int i = 0; i < srcVerts.Length; i++)
        {
            Vector3 v = srcVerts[i] * unitScale;
            if (rotateXMinus90)
            {
                v = new Vector3(v.x, v.z, -v.y);
            }
            transformedVerts[i] = v;

            if (hasNormals)
            {
                Vector3 n = srcNormals[i];
                if (rotateXMinus90)
                {
                    n = new Vector3(n.x, n.z, -n.y);
                }
                transformedNormals[i] = n.normalized;
            }
        }

        var remap = new int[srcVerts.Length];
        for (int i = 0; i < remap.Length; i++) remap[i] = -1;

        var outVerts = new List<Vector3>(srcVerts.Length);
        var outNormals = hasNormals ? new List<Vector3>(srcVerts.Length) : null;
        var outUv = hasUv ? new List<Vector2>(srcVerts.Length) : null;
        var outTris = new List<int>(srcTris.Length);

        for (int i = 0; i < srcTris.Length; i += 3)
        {
            int i0 = srcTris[i];
            int i1 = srcTris[i + 1];
            int i2 = srcTris[i + 2];

            Vector3 v0 = transformedVerts[i0];
            Vector3 v1 = transformedVerts[i1];
            Vector3 v2 = transformedVerts[i2];
            Vector3 c = (v0 + v1 + v2) * (1f / 3f);

            if (IsStaticWheelTriangle(c, carType))
            {
                continue;
            }

            outTris.Add(MapVertex(i0, transformedVerts, transformedNormals, srcUv, yOffset, remap, outVerts, outNormals, outUv));
            outTris.Add(MapVertex(i1, transformedVerts, transformedNormals, srcUv, yOffset, remap, outVerts, outNormals, outUv));
            outTris.Add(MapVertex(i2, transformedVerts, transformedNormals, srcUv, yOffset, remap, outVerts, outNormals, outUv));
        }

        var bodyMesh = new Mesh
        {
            name = key + "_Body_NoWheels",
            indexFormat = outVerts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };
        bodyMesh.SetVertices(outVerts);
        if (outNormals != null && outNormals.Count == outVerts.Count) bodyMesh.SetNormals(outNormals);
        if (outUv != null && outUv.Count == outVerts.Count) bodyMesh.SetUVs(0, outUv);
        bodyMesh.SetTriangles(outTris, 0);
        if (outNormals == null || outNormals.Count == 0) bodyMesh.RecalculateNormals();
        bodyMesh.RecalculateBounds();

        CachedBodyMeshes[key] = bodyMesh;
        return bodyMesh;
    }

    private static int MapVertex(
        int srcIndex,
        Vector3[] verts,
        Vector3[] normals,
        Vector2[] uvs,
        float yOffset,
        int[] remap,
        List<Vector3> outVerts,
        List<Vector3> outNormals,
        List<Vector2> outUv)
    {
        int mapped = remap[srcIndex];
        if (mapped >= 0) return mapped;

        mapped = outVerts.Count;
        remap[srcIndex] = mapped;

        Vector3 v = verts[srcIndex];
        v.y += yOffset;
        outVerts.Add(v);

        if (outNormals != null && normals != null)
        {
            outNormals.Add(normals[srcIndex]);
        }
        if (outUv != null && uvs != null)
        {
            outUv.Add(uvs[srcIndex]);
        }
        return mapped;
    }

    private static bool IsStaticWheelTriangle(Vector3 c, int carType)
    {
        float ax = Mathf.Abs(c.x);
        if (carType == 1)
        {
            // Cardboard Mask static wheels
            if (ax < 0.415f || c.y > -0.37f) return false;
            float df = Vector2.Distance(new Vector2(c.y, c.z), new Vector2(-0.620f, 0.596f));
            float dr = Vector2.Distance(new Vector2(c.y, c.z), new Vector2(-0.615f, -0.594f));
            return df < 0.242f || dr < 0.242f;
        }
        else
        {
            // Robber Car static wheels
            if (ax < 0.355f || c.y > -0.20f) return false;
            float df = Vector2.Distance(new Vector2(c.y, c.z), new Vector2(-0.453f, 0.524f));
            float dr = Vector2.Distance(new Vector2(c.y, c.z), new Vector2(-0.440f, -0.582f));
            if (df < 0.255f || dr < 0.255f) return true;
            if (ax > 0.53f && c.y < -0.36f && (Mathf.Abs(c.z - 0.524f) < 0.31f || Mathf.Abs(c.z + 0.582f) < 0.31f))
                return true;
            return false;
        }
    }

    private static void SetWheelAxles(Transform visual, Vector3 fl, Vector3 fr, Vector3 rl, Vector3 rr)
    {
        Transform flSteer = visual.Find("FrontLeftSteer");
        Transform frSteer = visual.Find("FrontRightSteer");
        Transform rlSpin = visual.Find("RearLeftSpin");
        Transform rrSpin = visual.Find("RearRightSpin");

        if (flSteer != null) flSteer.localPosition = fl;
        if (frSteer != null) frSteer.localPosition = fr;
        if (rlSpin != null) rlSpin.localPosition = rl;
        if (rrSpin != null) rrSpin.localPosition = rr;
    }

    private static void ApplyCosmeticToFenderLiners(
        Transform visual,
        string characterId,
        string cosmeticId,
        Material[] baseFenderMats,
        List<Material> trackedRuntimeMaterials)
    {
        for (int i = 0; i < LinerNames.Length; i++)
        {
            Transform liner = visual.Find(LinerNames[i]);
            if (liner == null) continue;
            var mr = liner.GetComponent<MeshRenderer>();
            if (mr == null) continue;
            Material sourceMat = (baseFenderMats != null && i < baseFenderMats.Length && baseFenderMats[i] != null)
                ? baseFenderMats[i]
                : mr.sharedMaterial;
            if (sourceMat == null || !sourceMat.HasProperty("_FenderPart")) continue;
            var mat = new Material(sourceMat)
            {
                name = "FenderLiner (" + characterId + ":" + cosmeticId + ")"
            };
            PartyCartCosmetics.ApplyToMaterial(mat, characterId, cosmeticId, true);
            mr.sharedMaterial = mat;
            trackedRuntimeMaterials?.Add(mat);
        }
    }

    private static void SetFenderLinersActive(Transform visual, bool active)
    {
        for (int i = 0; i < LinerNames.Length; i++)
        {
            Transform liner = visual.Find(LinerNames[i]);
            if (liner != null)
            {
                liner.gameObject.SetActive(active);
            }
        }
    }
}

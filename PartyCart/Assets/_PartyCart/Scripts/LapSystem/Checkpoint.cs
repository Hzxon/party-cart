using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class Checkpoint : MonoBehaviour
{
    [Tooltip("0 = Start/Finish, 1-7 = checkpoints in race order.")]
    public int checkpointIndex;

    [SerializeField] private LapManager lapManager;

    private static Texture2D sharedCheckerTexture;
    private static Material sharedCheckerMaterial;
    private static Mesh sharedStripMesh;
    private static Mesh sharedPillarMesh;
    private static readonly RaycastHit[] GroundHits = new RaycastHit[8];

    private void Awake()
    {
        // Hide editor-only Transparent Marker primitive quads during runtime gameplay
        foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null) continue;
            if (mf.gameObject.name == "Transparent Marker" ||
                (mf.sharedMesh != null && mf.sharedMesh.name == "Quad"))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
            }
        }

        if (checkpointIndex == 0)
        {
            EnsureFinishCheckeredVisuals();
        }
    }

    /// <summary>Builds a high-contrast black-and-white checkered floor strip and edge pillars on Start/Finish.</summary>
    public void EnsureFinishCheckeredVisuals()
    {
        if (transform.Find("FinishCheckeredStrip") != null) return;

        EnsureSharedCheckerAssets();

        var extrude = FindAnyObjectByType<UnityEngine.Splines.SplineExtrude>();
        var box = GetComponent<BoxCollider>();
        float roadWidth = extrude != null && extrude.Radius > 1f
            ? extrude.Radius * 0.96f
            : (box != null ? Mathf.Clamp(box.size.x * 0.45f, 9f, 48f) : 10f);

        float localGroundY = -0.72f;
        int hitCount = Physics.RaycastNonAlloc(transform.position + Vector3.up * 3f, Vector3.down, GroundHits, 12f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hitCount; i++)
        {
            if (GroundHits[i].collider != null && GroundHits[i].point.y > bestY)
                bestY = GroundHits[i].point.y;
        }
        if (bestY > float.MinValue)
            localGroundY = bestY - transform.position.y;

        var strip = new GameObject("FinishCheckeredStrip");
        strip.transform.SetParent(transform, false);
        strip.transform.localPosition = new Vector3(0f, localGroundY + 0.04f, 0f);
        strip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        strip.transform.localScale = new Vector3(roadWidth, 4.6f, 1f);
        strip.AddComponent<MeshFilter>().sharedMesh = GetOrCreateStripMesh();

        var mr = strip.AddComponent<MeshRenderer>();
        mr.sharedMaterial = sharedCheckerMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // Add slim checkered finish posts just outside road edges so racers spot Finish from afar.
        float postOffset = roadWidth * 0.5f + 0.45f;
        for (int side = -1; side <= 1; side += 2)
        {
            var pillar = new GameObject(side < 0 ? "FinishPillarLeft" : "FinishPillarRight");
            pillar.transform.SetParent(transform, false);
            pillar.transform.localPosition = new Vector3(side * postOffset, localGroundY + 2.1f, 0f);
            pillar.transform.localScale = new Vector3(0.55f, 4.2f, 0.55f);
            pillar.AddComponent<MeshFilter>().sharedMesh = GetOrCreatePillarMesh();
            var pmr = pillar.AddComponent<MeshRenderer>();
            pmr.sharedMaterial = sharedCheckerMaterial;
            pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private static Mesh GetOrCreateStripMesh()
    {
        if (sharedStripMesh != null) return sharedStripMesh;
        var mesh = new Mesh { name = "PartyCartFinishStripMesh", hideFlags = HideFlags.DontSave };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        sharedStripMesh = mesh;
        return sharedStripMesh;
    }

    private static Mesh GetOrCreatePillarMesh()
    {
        if (sharedPillarMesh != null) return sharedPillarMesh;
        var mesh = new Mesh { name = "PartyCartFinishPillarMesh", hideFlags = HideFlags.DontSave };
        const float h = 0.5f;
        mesh.vertices = new[]
        {
            // Front (+Z)
            new Vector3(-h, -h,  h), new Vector3( h, -h,  h), new Vector3( h,  h,  h), new Vector3(-h,  h,  h),
            // Back (-Z)
            new Vector3( h, -h, -h), new Vector3(-h, -h, -h), new Vector3(-h,  h, -h), new Vector3( h,  h, -h),
            // Right (+X)
            new Vector3( h, -h,  h), new Vector3( h, -h, -h), new Vector3( h,  h, -h), new Vector3( h,  h,  h),
            // Left (-X)
            new Vector3(-h, -h, -h), new Vector3(-h, -h,  h), new Vector3(-h,  h,  h), new Vector3(-h,  h, -h),
            // Top (+Y)
            new Vector3(-h,  h,  h), new Vector3( h,  h,  h), new Vector3( h,  h, -h), new Vector3(-h,  h, -h),
            // Bottom (-Y)
            new Vector3(-h, -h, -h), new Vector3( h, -h, -h), new Vector3( h, -h,  h), new Vector3(-h, -h,  h)
        };
        mesh.normals = new[]
        {
            Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward,
            Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            Vector3.right, Vector3.right, Vector3.right, Vector3.right,
            Vector3.left, Vector3.left, Vector3.left, Vector3.left,
            Vector3.up, Vector3.up, Vector3.up, Vector3.up,
            Vector3.down, Vector3.down, Vector3.down, Vector3.down
        };
        var uvs = new Vector2[24];
        for (int f = 0; f < 6; f++)
        {
            uvs[f * 4 + 0] = new Vector2(0f, 0f);
            uvs[f * 4 + 1] = new Vector2(1f, 0f);
            uvs[f * 4 + 2] = new Vector2(1f, 1f);
            uvs[f * 4 + 3] = new Vector2(0f, 1f);
        }
        mesh.uv = uvs;
        var tris = new int[36];
        for (int f = 0; f < 6; f++)
        {
            int b = f * 4;
            int t = f * 6;
            tris[t + 0] = b + 0; tris[t + 1] = b + 2; tris[t + 2] = b + 1;
            tris[t + 3] = b + 0; tris[t + 4] = b + 3; tris[t + 5] = b + 2;
        }
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        sharedPillarMesh = mesh;
        return sharedPillarMesh;
    }

    private static void DestroyImmediateIfEditorOrRuntime(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    private static void EnsureSharedCheckerAssets()
    {
        if (sharedCheckerTexture == null)
        {
            const int cols = 16;
            const int rows = 3;
            const int cell = 16;
            int w = cols * cell;
            int h = rows * cell + 8;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PartyCartFinishCheckerTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.DontSave
            };
            Color32 black = new Color32(14, 17, 24, 255);
            Color32 white = new Color32(250, 251, 255, 255);
            Color32 border = new Color32(255, 212, 46, 255);
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                bool isBorder = y < 4 || y >= h - 4;
                int ry = (y - 4) / cell;
                for (int x = 0; x < w; x++)
                {
                    if (isBorder)
                    {
                        pixels[y * w + x] = border;
                    }
                    else
                    {
                        int rx = x / cell;
                        pixels[y * w + x] = ((rx + ry) & 1) == 0 ? black : white;
                    }
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            sharedCheckerTexture = tex;
        }

        if (sharedCheckerMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            var mat = new Material(shader)
            {
                name = "PartyCartFinishCheckerMat",
                hideFlags = HideFlags.DontSave
            };
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", sharedCheckerTexture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", sharedCheckerTexture);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            sharedCheckerMaterial = mat;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (lapManager == null || other.attachedRigidbody == null)
        {
            return;
        }

        lapManager.PlayerPassedCheckpoint(checkpointIndex, other.attachedRigidbody);
    }

    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider>();
        if (box == null)
        {
            return;
        }

        Gizmos.color = checkpointIndex == 0 ? Color.green : Color.cyan;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.center, box.size);
    }
}

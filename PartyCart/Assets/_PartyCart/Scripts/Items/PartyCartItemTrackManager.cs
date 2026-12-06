using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns and manages rows of Item Boxes along the race track route
/// and ensures all racers (Player & AI) have a PartyCartRacerInventory component.
/// </summary>
[DisallowMultipleComponent]
public sealed class PartyCartItemTrackManager : MonoBehaviour
{
    public static PartyCartItemTrackManager Instance { get; private set; }

    private static readonly float[] StationFractions = { 0.14f, 0.32f, 0.50f, 0.68f, 0.85f };
    private static readonly float[] StandardLaneOffsets = { -3.6f, -1.8f, 0f, 1.8f, 3.6f };
    private static readonly float[] WideLaneOffsets = { -8.4f, -4.2f, 0f, 4.2f, 8.4f };
    private static readonly RaycastHit[] GroundHits = new RaycastHit[16];

    [SerializeField] private List<PartyCartItemBox> itemBoxes = new List<PartyCartItemBox>();
    public IReadOnlyList<PartyCartItemBox> ItemBoxes => itemBoxes;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        EnsureRacersHaveInventory();
        if (itemBoxes.Count == 0)
        {
            itemBoxes.AddRange(GetComponentsInChildren<PartyCartItemBox>(true));
        }
        if (itemBoxes.Count == 0 && WaypointManager.Instance != null && WaypointManager.Instance.waypoints.Count >= 10)
        {
            BuildTrackItemBoxes(WaypointManager.Instance);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void EnsureRacersHaveInventory()
    {
        var trackers = FindObjectsByType<RaceProgressTracker>();
        for (int i = 0; i < trackers.Length; i++)
        {
            var tracker = trackers[i];
            if (tracker == null) continue;
            if (tracker.GetComponent<PartyCartRacerInventory>() == null)
            {
                tracker.gameObject.AddComponent<PartyCartRacerInventory>();
            }
        }
    }

    public void BuildTrackItemBoxes(WaypointManager route)
    {
        if (route == null) return;
        if (route.waypoints == null || route.waypoints.Count == 0)
        {
            route.BuildWaypointList();
        }
        int wpCount = route.waypoints.Count;
        if (wpCount < 5) return;

        // Clear existing children
        itemBoxes.Clear();
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        for (int i = 0; i < wpCount; i++)
        {
            if (route.waypoints[i] != null) route.waypoints[i].hasItemBox = false;
        }

        var extrude = FindAnyObjectByType<UnityEngine.Splines.SplineExtrude>();
        float[] laneOffsets = extrude != null && extrude.Radius > 14f ? WideLaneOffsets : StandardLaneOffsets;

        for (int s = 0; s < StationFractions.Length; s++)
        {
            int wpIndex = Mathf.Clamp(Mathf.RoundToInt(StationFractions[s] * wpCount), 2, wpCount - 3);
            Waypoint wp = route.GetWaypoint(wpIndex);
            Waypoint nextWp = route.GetWaypoint(wpIndex + 1);
            if (wp == null || nextWp == null) continue;

            wp.hasItemBox = true;

            Vector3 forward = Vector3.ProjectOnPlane(nextWp.transform.position - wp.transform.position, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            Quaternion roadRot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 right = roadRot * Vector3.right;

            var stationRoot = new GameObject("ItemBox Station " + (s + 1).ToString("D2") + " (WP " + wpIndex.ToString("D3") + ")");
            stationRoot.transform.SetParent(transform, false);
            stationRoot.transform.SetPositionAndRotation(wp.transform.position, roadRot);

            for (int l = 0; l < laneOffsets.Length; l++)
            {
                Vector3 candidate = wp.transform.position + right * laneOffsets[l];
                float groundY = SampleGroundY(candidate, wp.transform.position.y);
                Vector3 boxPos = new Vector3(candidate.x, groundY + 1.05f, candidate.z);

                var boxGo = new GameObject("ItemBox_" + (s + 1).ToString("D2") + "_" + (l + 1));
                boxGo.transform.SetParent(stationRoot.transform, true);
                boxGo.transform.SetPositionAndRotation(boxPos, roadRot);

                var box = boxGo.AddComponent<PartyCartItemBox>();
                box.EnsureVisualHierarchy();
                itemBoxes.Add(box);
            }
        }
    }

    private static float SampleGroundY(Vector3 point, float fallbackY)
    {
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 4f, Vector3.down, GroundHits, 10f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            var hit = GroundHits[i];
            if (hit.collider == null || hit.rigidbody != null || hit.normal.y < 0.65f) continue;
            if (Mathf.Abs(hit.point.y - fallbackY) > 2.5f) continue;
            bestY = Mathf.Max(bestY, hit.point.y);
        }
        return float.IsNegativeInfinity(bestY) ? fallbackY : bestY;
    }
}

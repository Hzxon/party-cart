using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Automatically places glowing floor Boost Pads along the track route on every map
/// (when none exist yet in the scene) and drives their shared chevron scroll animation.
/// </summary>
[DisallowMultipleComponent]
public sealed class PartyCartBoostPadManager : MonoBehaviour
{
    public static PartyCartBoostPadManager Instance { get; private set; }

    private static readonly float[] PadFractions = { 0.09f, 0.24f, 0.41f, 0.58f, 0.74f, 0.90f };
    private static readonly RaycastHit[] GroundHits = new RaycastHit[16];

    private readonly List<PartyCartBoostPad> pads = new List<PartyCartBoostPad>();
    public IReadOnlyList<PartyCartBoostPad> Pads => pads;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        if (pads.Count == 0)
            pads.AddRange(FindObjectsByType<PartyCartBoostPad>(FindObjectsInactive.Include));

        if (pads.Count == 0 && WaypointManager.Instance != null && WaypointManager.Instance.waypoints.Count >= 10)
            BuildTrackBoostPads(WaypointManager.Instance);
    }

    private void LateUpdate()
    {
        if (pads.Count > 0) PartyCartBoostPad.StepSharedAnimation();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void BuildTrackBoostPads(WaypointManager route)
    {
        if (route == null) return;
        if (route.waypoints == null || route.waypoints.Count == 0)
            route.BuildWaypointList();

        int wpCount = route.waypoints.Count;
        if (wpCount < 10) return;

        var extrude = FindAnyObjectByType<UnityEngine.Splines.SplineExtrude>();
        float maxSideOffset = extrude != null && extrude.Radius > 14f ? 5.5f : 2.1f;

        for (int i = 0; i < PadFractions.Length; i++)
        {
            int wpIndex = Mathf.Clamp(Mathf.RoundToInt(PadFractions[i] * wpCount), 3, wpCount - 3);
            Waypoint wp = route.GetWaypoint(wpIndex);
            Waypoint nextWp = route.GetWaypoint(wpIndex + 1);
            if (wp == null || nextWp == null) continue;

            Vector3 forward = Vector3.ProjectOnPlane(nextWp.transform.position - wp.transform.position, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);
            Vector3 right = rot * Vector3.right;

            float side = (i % 3 == 0) ? 0f : (i % 2 == 0 ? maxSideOffset : -maxSideOffset);
            Vector3 pos = wp.transform.position + right * side;
            pos.y = SampleRoadY(pos, wp.transform.position.y);

            var go = new GameObject("BoostPad_" + (i + 1).ToString("D2"));
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(pos, rot);
            pads.Add(go.AddComponent<PartyCartBoostPad>());
        }
    }

    private static float SampleRoadY(Vector3 worldPos, float fallbackY)
    {
        int hitCount = Physics.RaycastNonAlloc(worldPos + Vector3.up * 6f, Vector3.down, GroundHits, 24f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < hitCount; i++)
        {
            if (GroundHits[i].collider != null && GroundHits[i].point.y > bestY)
                bestY = GroundHits[i].point.y;
        }
        return bestY > float.MinValue ? bestY : fallbackY;
    }
}

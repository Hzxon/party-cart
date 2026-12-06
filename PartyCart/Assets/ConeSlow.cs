using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hard static road obstacle (heavy Traffic Cone / Bollard): stays firmly anchored
/// on the road surface with a smooth cylindrical CapsuleCollider so karts collide solidly
/// and lose speed without launching the cone or getting glued dead-on at 0 m/s.
/// </summary>
public class ConeSlow : MonoBehaviour
{
    [Header("Pengaturan Tabrakan Obstacle")]
    [Range(0.1f, 0.95f)]
    public float speedMultiplier = 0.45f;
    public float hitCooldown = 0.85f;
    public float reboundImpulse = 2.6f;
    public float glanceImpulse = 3.8f;

    private readonly Dictionary<Rigidbody, float> lastHitByRacer = new Dictionary<Rigidbody, float>();
    private static readonly RaycastHit[] GroundHits = new RaycastHit[12];

    private void Awake()
    {
        var rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
        }

        // Convert sharp BoxCollider into a smooth solid CapsuleCollider so karts never deadlock nose-first.
        var box = GetComponent<BoxCollider>();
        if (box != null)
        {
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.center = box.center;
            capsule.height = Mathf.Max(box.size.y, 0.5f);
            capsule.radius = Mathf.Clamp(Mathf.Min(box.size.x, box.size.z) * 0.48f, 0.16f, 0.35f);
            capsule.direction = 1;
            capsule.isTrigger = false;
            capsule.enabled = true;
            box.enabled = false;
        }

        foreach (var col in GetComponentsInChildren<Collider>(true))
        {
            if (col == null || col == box) continue;
            col.enabled = true;
            col.isTrigger = false;
        }
    }

    private void Start()
    {
        // Run after SplineExtrude.OnEnable and EnsureSplineColliders so cones snap onto the built road collider, not terrain beneath it.
        SnapToRoadSurface();
    }

    private void SnapToRoadSurface()
    {
        int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * 3f, Vector3.down, GroundHits, 10f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = float.MinValue;
        for (int i = 0; i < count; i++)
        {
            var hit = GroundHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.rigidbody != null) continue;
            if (hit.point.y > bestY) bestY = hit.point.y;
        }

        if (bestY > float.MinValue)
        {
            var p = transform.position;
            p.y = bestY + 0.02f;
            transform.position = p;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        Rigidbody carRb = collision.rigidbody != null
            ? collision.rigidbody
            : collision.gameObject.GetComponentInParent<Rigidbody>();

        if (carRb == null || carRb.isKinematic) return;
        if (collision.gameObject.GetComponentInParent<ConeSlow>() != null) return;

        bool isRacer = carRb.gameObject.name == "Mobil" ||
                       carRb.GetComponent<RaceProgressTracker>() != null ||
                       carRb.CompareTag("Player");
        if (!isRacer) return;

        if (lastHitByRacer.TryGetValue(carRb, out float prev) && Time.time - prev < hitCooldown)
            return;
        lastHitByRacer[carRb] = Time.time;

        carRb.linearVelocity *= speedMultiplier;
        Vector3 pushOut = Vector3.ProjectOnPlane(carRb.position - transform.position, Vector3.up);
        if (pushOut.sqrMagnitude > 0.001f)
        {
            Vector3 pushDir = pushOut.normalized;
            carRb.AddForce(pushDir * reboundImpulse, ForceMode.VelocityChange);

            // If nearly head-on, add a lateral glance so the kart slides past rather than pinning flat.
            Vector3 right = Vector3.ProjectOnPlane(carRb.transform.right, Vector3.up).normalized;
            float lat = Vector3.Dot(pushDir, right);
            if (Mathf.Abs(lat) < 0.35f && right.sqrMagnitude > 0.001f)
            {
                float sign = lat >= 0f ? 1f : -1f;
                carRb.AddForce(right * (sign * glanceImpulse), ForceMode.VelocityChange);
            }
        }
    }
}

using UnityEngine;

public class ConeSlow : MonoBehaviour
{
    [Header("Pengaturan Tabrakan Cone")]
    [Range(0.1f, 0.95f)]
    public float speedMultiplier = 0.5f; // 0.5 = kecepatan mobil berkurang 50%
    public float launchForce = 15f;      // Kekuatan mental cone ke udara
    public float spinForce = 10f;        // Putaran cone saat terbang

    private bool isHit = false;

    private void OnCollisionEnter(Collision collision)
    {
        if (isHit) return;

        Rigidbody carRb = collision.rigidbody != null 
            ? collision.rigidbody 
            : collision.gameObject.GetComponentInParent<Rigidbody>();

        if (carRb != null && (collision.gameObject.CompareTag("Player") || carRb.gameObject.name == "Mobil"))
        {
            isHit = true;

            // 1. Perlambat mobil pemain
            carRb.linearVelocity *= speedMultiplier;

            // 2. Lontarkan cone ke depan-atas & buat berputar
            Rigidbody coneRb = GetComponent<Rigidbody>();
            if (coneRb != null)
            {
                Vector3 flyDirection = (transform.position - carRb.transform.position).normalized;
                flyDirection.y = 0.7f;

                coneRb.AddForce(flyDirection * launchForce, ForceMode.Impulse);
                coneRb.AddTorque(Random.insideUnitSphere * spinForce, ForceMode.Impulse);
            }
        }
    }
}
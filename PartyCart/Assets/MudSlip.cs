using UnityEngine;

public class MudSlip : MonoBehaviour
{
    [Header("Pengaturan Tergelincir")]
    public float spinTorque = 8f;       // Kekuatan putaran mobil saat tergelincir
    public float speedPenalty = 0.7f;   // 0.7 = kecepatan berkurang 30% di lumpur
    public float slideForce = 5f;       // Dorongan menyamping agar mobil ngepot
    public float cooldown = 1.5f;       // Jeda waktu agar mobil tidak berputar terus-menerus

    private float lastTriggerTime = -10f;

    private void OnTriggerEnter(Collider other)
    {
        if (Time.time - lastTriggerTime < cooldown) return;

        Rigidbody carRb = other.GetComponentInParent<Rigidbody>();
        if (carRb != null && (other.CompareTag("Player") || carRb.gameObject.name == "Mobil" || carRb.GetComponent<RaceProgressTracker>() != null))
        {
            lastTriggerTime = Time.time;

            // 1. Kurangi kecepatan sesaat
            carRb.linearVelocity *= speedPenalty;

            // 2. Pilih arah tergelincir acak (kiri atau kanan)
            float randomDirection = Random.value > 0.5f ? 1f : -1f;

            // 3. Putar bodi mobil (efek spin out)
            carRb.AddTorque(Vector3.up * spinTorque * randomDirection, ForceMode.VelocityChange);

            // 4. Dorong sedikit ke samping agar ban terasa selip
            carRb.AddForce(carRb.transform.right * slideForce * randomDirection, ForceMode.VelocityChange);
        }
    }
}
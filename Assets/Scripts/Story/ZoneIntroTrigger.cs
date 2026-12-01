using UnityEngine;

// Memicu dialog pengenalan zona cerita saat Kades memasuki area trigger.
[RequireComponent(typeof(BoxCollider))]
public class ZoneIntroTrigger : MonoBehaviour
{
    public string sequenceId = "Zona2";

    // Memastikan collider trigger aktif pada area pemicu dialog.
    private void Awake()
    {
        BoxCollider col = GetComponent<BoxCollider>();
        if (col != null) col.isTrigger = true;
    }

    // Memanggil pemutaran dialog zona pada StoryFlow saat pemain masuk trigger.
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        StoryFlow.Instance?.TryZoneIntro(sequenceId);
    }
}

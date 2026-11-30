using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent, RequireComponent(typeof(SphereCollider))]
public sealed class MudPuddleHazard : MonoBehaviour
{
    private const float FeedbackCooldown = 5.5f;
    private static float nextFeedbackTime;
    private static readonly HashSet<int> protectedScenes = new HashSet<int>();

    // The cart and the player body can enter/exit the same puddle independently.
    private readonly Dictionary<Collider, PlayerController> contacts = new Dictionary<Collider, PlayerController>();
    private readonly List<Collider> expired = new List<Collider>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetFeedback()
    {
        nextFeedbackTime = 0f;
        protectedScenes.Clear();
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private static void OnSceneUnloaded(Scene scene) => protectedScenes.Remove(scene.handle);

    private void Reset() => ConfigureTrigger();
    private void Awake() => ConfigureTrigger();

    private void ConfigureTrigger()
    {
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
        GetComponent<SphereCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isActiveAndEnabled || contacts.ContainsKey(other)) return;
        PlayerController player = other.GetComponentInParent<PlayerController>();
        if (player == null || !player.isActiveAndEnabled) return;

        bool firstContact = !contacts.ContainsValue(player);
        contacts.Add(other, player);
        player.EnterMud(this);
        if (firstContact) TryFeedback(player.HasMudProtection());
    }

    private void OnTriggerStay(Collider other)
    {
        if (!isActiveAndEnabled) return;
        if (!contacts.TryGetValue(other, out PlayerController player)) { OnTriggerEnter(other); return; }
        if (player == null || !player.isActiveAndEnabled) return;
        // Dialogue can disable and re-enable the controller without moving its collider.
        player.EnterMud(this);
        if (player.HasMudProtection() && !protectedScenes.Contains(gameObject.scene.handle)) TryFeedback(true);
    }

    private void TryFeedback(bool boots)
    {
        UIManager ui = UIManager.instance;
        if (ui == null || Time.unscaledTime < nextFeedbackTime) return;
        if (boots && !protectedScenes.Add(gameObject.scene.handle)) return;
        nextFeedbackTime = Time.unscaledTime + FeedbackCooldown;
        if (boots) ui.ShowFeedback("Sepatu Boots melindungimu melintasi lumpur!", new Color(0.55f, 0.88f, 0.63f));
        else ui.ShowFeedback("Terjebak lumpur! Pakai Sepatu Boots agar tidak melambat.", new Color(0.85f, 0.58f, 0.25f));
    }

    private void OnTriggerExit(Collider other) => RemoveContact(other);

    private void RemoveContact(Collider other)
    {
        if (!contacts.TryGetValue(other, out PlayerController player)) return;
        contacts.Remove(other);
        if (player != null && !contacts.ContainsValue(player)) player.ExitMud(this);
    }

    private void FixedUpdate()
    {
        // Unity does not guarantee OnTriggerExit for a collider disabled or destroyed in place.
        foreach (var pair in contacts)
            if (pair.Key == null || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy || pair.Value == null)
                expired.Add(pair.Key);
        foreach (var col in expired) RemoveContact(col);
        expired.Clear();
    }

    private void OnDisable()
    {
        foreach (PlayerController player in contacts.Values)
            if (player != null) player.ExitMud(this);
        contacts.Clear();
        expired.Clear();
    }
}

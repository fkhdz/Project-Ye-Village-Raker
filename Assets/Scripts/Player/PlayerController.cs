using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif

// Mengatur pergerakan Kades relatif terhadap kamera, animasi jalan, langkah kaki, dan efek lumpur/B3.
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Referensi Kamera")]
    [Tooltip("Transform Main Camera. Jika kosong, otomatis memakai Camera.main.")]
    public Transform cam;

    [Header("Status Gerak")]
    public float moveSpeed = 5f;
    public float turnSmoothTime = 0.1f;
    public bool isSlowed = false;

    [Header("Mud Hazard")]
    [Range(0f, 1f)] public float mudSlowMultiplier = 0.50f;
    private readonly HashSet<MudPuddleHazard> activeMudPuddles = new HashSet<MudPuddleHazard>();
    public bool IsInMud => activeMudPuddles.Count > 0;
    private bool SlowedByMud => IsInMud && !HasMudProtection();

    // Sepatu Boots menaikkan kecepatan dasar menjadi 7.5 dan melindungi karakter dari efek lumpur.
    public bool HasMudProtection() => moveSpeed >= 7.5f;

    // Mencatat genangan lumpur yang sedang diinjak pemain.
    public void EnterMud(MudPuddleHazard puddle)
    {
        if (isActiveAndEnabled && puddle != null) activeMudPuddles.Add(puddle);
    }

    // Menghapus genangan lumpur dari daftar saat pemain keluar dari area genangan.
    public void ExitMud(MudPuddleHazard puddle) => activeMudPuddles.Remove(puddle);

    private void OnDisable() => activeMudPuddles.Clear();

    [Header("Audio Langkah Kaki")]
    [Tooltip("Jeda antar suara langkah saat berjalan (detik).")]
    public float footstepInterval = 0.45f;

    private Rigidbody rb;
    private Animator anim;
    private float turnSmoothVelocity;
    private float footstepTimer;
    private bool isMoving;
    private Vector3 inputDirection;

    // Menyiapkan Rigidbody, Animator karakter, serta referensi kamera utama.
    private void Start()
    {
        rb = GetComponent<Rigidbody>();
        Animator[] animators = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            if (animators[i] != null && animators[i].runtimeAnimatorController != null)
            {
                anim = animators[i];
                break;
            }
        }
        if (anim == null)
        {
            anim = GetComponentInChildren<Animator>();
        }
        if (anim != null)
        {
            anim.applyRootMotion = false;
        }

        if (cam == null && Camera.main != null)
        {
            cam = Camera.main.transform;
        }
    }

    // Membaca input gerak WASD, mengatur kecepatan animasi jalan, dan memutar suara langkah.
    private void Update()
    {
        bool blocked = PauseMenu.isPaused || Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked;
        if (blocked)
        {
            inputDirection = Vector3.zero;
            isMoving = false;
            footstepTimer = 0f;
            if (anim != null)
            {
                anim.SetBool("isWalking", false);
                anim.speed = 1f;
            }
            return;
        }

        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");
        inputDirection = new Vector3(horizontal, 0f, vertical);
        if (inputDirection.sqrMagnitude > 1f)
        {
            inputDirection.Normalize();
        }

        isMoving = inputDirection.sqrMagnitude >= 0.01f && cam != null;

        if (anim != null)
        {
            anim.SetBool("isWalking", isMoving);
            if (isMoving)
            {
                anim.speed = isSlowed ? 0.75f : (moveSpeed > 5.01f ? Mathf.Clamp(moveSpeed / 5f, 1f, 1.3f) : 1f);
                if (SlowedByMud) anim.speed *= Mathf.Lerp(0.3f, 1f, mudSlowMultiplier);
            }
            else
            {
                anim.speed = 1f;
            }
        }

        if (!isMoving)
        {
            footstepTimer = 0f;
            return;
        }

        footstepTimer -= Time.deltaTime;
        if (footstepTimer <= 0f)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayFootstep();
            }

            footstepTimer = footstepInterval;
        }
    }

    // Menggerakkan Rigidbody secara horizontal dengan mempertimbangkan debuff B3, lumpur, dan gravitasi.
    private void FixedUpdate()
    {
        if (PauseMenu.isPaused || Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        float currentSpeed = isSlowed ? moveSpeed * 0.6f : moveSpeed;
        if (SlowedByMud)
        {
            currentSpeed = Mathf.Clamp(currentSpeed * Mathf.Clamp01(mudSlowMultiplier), Mathf.Min(1.8f, currentSpeed), currentSpeed);
        }

        if (inputDirection.sqrMagnitude >= 0.01f && cam != null)
        {
            float targetAngle = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg + cam.eulerAngles.y;

            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnSmoothVelocity, turnSmoothTime);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);

            Vector3 moveDir = Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;

            // Sumbu Y dibiarkan mengikuti gravitasi bawaan Rigidbody.
            rb.linearVelocity = new Vector3(moveDir.x * currentSpeed, rb.linearVelocity.y, moveDir.z * currentSpeed);
        }
        else
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }
    }
}

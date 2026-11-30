using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using Input = VillageEditorInput;
#endif

/// <summary>
/// Pergerakan Kades (third-person, camera-relative) sesuai dokumen 02.
/// Dipasang pada GameObject "Kades" yang memiliki Rigidbody + CapsuleCollider.
/// </summary>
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

    // BuyBoots sets the base speed to 7.5; GameSession restores that same value on arrival.
    public bool HasMudProtection() => moveSpeed >= 7.5f;

    public void EnterMud(MudPuddleHazard puddle)
    {
        if (isActiveAndEnabled && puddle != null) activeMudPuddles.Add(puddle);
    }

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

        // Fallback aman: jika slot Cam belum diisi di Inspector.
        if (cam == null && Camera.main != null)
        {
            cam = Camera.main.transform;
        }
    }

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

        // Baca input di Update() agar responsif dan status animasi tidak berkedip di antara FixedUpdate.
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

        // Suara langkah kaki memakai cooldown timer.
        // Alternatif resmi: Animation Event pada animasi Walk (lihat AudioManager.PlayFootstep).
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

    private void FixedUpdate()
    {
        if (PauseMenu.isPaused || Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        // Kecepatan aktual: debuff B3 mengurangi 40% kecepatan.
        float currentSpeed = isSlowed ? moveSpeed * 0.6f : moveSpeed;
        if (SlowedByMud)
        {
            // Keep the B3 penalty and a walkable floor, without ever accelerating a slower player.
            currentSpeed = Mathf.Clamp(currentSpeed * Mathf.Clamp01(mudSlowMultiplier), Mathf.Min(1.8f, currentSpeed), currentSpeed);
        }

        if (inputDirection.sqrMagnitude >= 0.01f && cam != null)
        {
            // Arah gerak relatif kamera: sudut target memakai yaw kamera (sumbu Y).
            float targetAngle = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg + cam.eulerAngles.y;

            // Rotasi karakter dihaluskan menuju arah gerak.
            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnSmoothVelocity, turnSmoothTime);
            transform.rotation = Quaternion.Euler(0f, angle, 0f);

            // Vektor gerak hasil rotasi target.
            Vector3 moveDir = Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;

            // Fisika Rigidbody: sumbu Y TIDAK diubah agar gravitasi bawaan tetap bekerja.
            rb.linearVelocity = new Vector3(moveDir.x * currentSpeed, rb.linearVelocity.y, moveDir.z * currentSpeed);
        }
        else
        {
            // Diam: hentikan X/Z, biarkan Y (gravitasi) apa adanya.
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
        }
    }
}

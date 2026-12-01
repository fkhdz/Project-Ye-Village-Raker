using UnityEngine;

// Mengatur kamera third-person agar mengikuti Kades, berputar 360 derajat, dan menghindari tabrakan objek.
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Karakter yang diikuti. Jika kosong, otomatis mencari GameObject bertag Player.")]
    public Transform target;
    public Vector3 targetOffset = new Vector3(0f, 1.6f, 0f);

    [Header("Pengaturan Kamera")]
    public float distance = 6f;
    public float mouseSensitivity = 3f;
    public float minPitch = -20f;
    public float maxPitch = 60f;
    public float followSmoothTime = 0.05f;

    [Header("Camera Collision")]
    [SerializeField] private bool enableCameraCollision = true;
    [SerializeField] private float collisionRadius = 0.28f;
    [SerializeField] private float collisionBuffer = 0.18f;
    [SerializeField] private float minCollisionDistance = 0.85f;
    [SerializeField] private float collisionInSpeed = 18f;
    [SerializeField] private float collisionOutSpeed = 6f;
    [Tooltip("Layer Ignore Raycast dikecualikan agar kamera tidak memantul ke pembatas tak terlihat.")]
    [SerializeField] private LayerMask collisionMask = ~(1 << 2);

    private float yaw;
    private float pitch = 18f;
    private Vector3 currentVelocity;
    private float currentCollisionDistance;
    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    // Mencari target pemain serta mengunci kursor saat gameplay dimulai.
    private void Start()
    {
        if (target == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
            }
        }

        yaw = transform.eulerAngles.y;
        currentCollisionDistance = distance;

        if (!StoryProgress.IsGameplayInputBlocked && Time.timeScale > 0f)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // Mengikuti posisi pemain, memproses rotasi orbit kamera, dan menerapkan penghindaran halangan.
    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        if (PauseMenu.isPaused || Time.timeScale == 0f || StoryProgress.IsGameplayInputBlocked)
        {
            return;
        }

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        Vector3 pivot = target.position + targetOffset;
        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredPosition = pivot + orbitRotation * new Vector3(0f, 0f, -distance);

        Vector3 smoothedPosition = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, followSmoothTime);

        if (enableCameraCollision)
        {
            smoothedPosition = ResolveCameraCollision(pivot, smoothedPosition);
        }

        // Menjaga kamera tidak menembus ke bawah permukaan tanah.
        smoothedPosition.y = Mathf.Max(smoothedPosition.y, pivot.y - 0.6f);

        transform.position = smoothedPosition;
        transform.rotation = Quaternion.LookRotation(pivot - transform.position);
    }

    // Menarik posisi kamera mendekat jika terhalang objek fisik antara pivot dan kamera.
    private Vector3 ResolveCameraCollision(Vector3 pivot, Vector3 desiredPosition)
    {
        Vector3 toCamera = desiredPosition - pivot;
        float desiredDistance = toCamera.magnitude;
        if (desiredDistance < 0.001f)
        {
            return desiredPosition;
        }

        Vector3 direction = toCamera / desiredDistance;
        float allowedDistance = desiredDistance;

        int hitCount = Physics.SphereCastNonAlloc(
            pivot,
            collisionRadius,
            direction,
            hitBuffer,
            desiredDistance,
            collisionMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = hitBuffer[i];
            if (hit.collider == null || IsCollisionIgnored(hit.collider))
            {
                continue;
            }

            float candidate = hit.distance - collisionBuffer;
            if (candidate < allowedDistance)
            {
                allowedDistance = candidate;
            }
        }

        allowedDistance = Mathf.Max(minCollisionDistance, allowedDistance);

        float speed = allowedDistance < currentCollisionDistance ? collisionInSpeed : collisionOutSpeed;
        currentCollisionDistance = Mathf.MoveTowards(currentCollisionDistance, allowedDistance, speed * Time.deltaTime);
        currentCollisionDistance = Mathf.Clamp(currentCollisionDistance, minCollisionDistance, desiredDistance);

        return pivot + direction * currentCollisionDistance;
    }

    // Mengecualikan collider pembatas tak terlihat, collider pemain, dan objek tanpa renderer aktif.
    private bool IsCollisionIgnored(Collider collider)
    {
        if (collider.gameObject.layer == 2)
        {
            return true;
        }

        if (target != null && collider.transform.IsChildOf(target))
        {
            return true;
        }

        return !HasVisibleRenderer(collider.gameObject);
    }

    // Memeriksa apakah objek atau induk terdekatnya memiliki Renderer yang aktif.
    private static bool HasVisibleRenderer(GameObject obj)
    {
        Renderer renderer = obj.GetComponent<Renderer>();
        if (renderer != null && renderer.enabled)
        {
            return true;
        }

        Transform parent = obj.transform.parent;
        int guard = 0;
        while (parent != null && guard < 6)
        {
            renderer = parent.GetComponent<Renderer>();
            if (renderer != null && renderer.enabled)
            {
                return true;
            }

            parent = parent.parent;
            guard++;
        }

        return false;
    }
}

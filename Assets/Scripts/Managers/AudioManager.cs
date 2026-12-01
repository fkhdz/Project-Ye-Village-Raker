using UnityEngine;
using UnityEngine.SceneManagement;

// Mengelola pemutaran musik latar (BGM) dan efek suara (SFX) secara persisten antar scene.
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance;

    [Header("Sumber Audio")]
    public AudioSource bgmSource;
    public AudioSource sfxSource;

    [Header("Musik Latar")]
    public AudioClip bgmGameplay;
    public AudioClip bgmVictory;

    [Header("Efek Suara")]
    public AudioClip sfxPickup;
    public AudioClip sfxCorrect;
    public AudioClip sfxWrong;
    public AudioClip sfxBuy;
    public AudioClip sfxFootstep;

    private bool victoryMusicActive;

    // Mereset referensi singleton statis saat memulai sesi Play baru.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        Instance = null;
    }

    // Menjaga singleton persisten serta menyiapkan AudioSource BGM dan SFX.
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;

        if (bgmSource == null)
        {
            bgmSource = gameObject.AddComponent<AudioSource>();
        }

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
        }

        bgmSource.loop = true;
        bgmSource.playOnAwake = true;
        sfxSource.loop = false;
        sfxSource.playOnAwake = false;
    }

    // Memulai pemutaran BGM gameplay apabila belum aktif.
    private void Start()
    {
        if (bgmSource != null && !bgmSource.isPlaying)
        {
            if (bgmSource.clip == null)
            {
                bgmSource.clip = bgmGameplay;
            }

            if (bgmSource.clip != null)
            {
                bgmSource.Play();
            }
        }
    }

    // Memastikan BGM gameplay tetap berjalan tanpa mengulang musik kemenangan.
    private void Update()
    {
        if (victoryMusicActive || bgmSource == null || bgmSource.clip == null)
        {
            return;
        }

        if (!bgmSource.isPlaying)
        {
            bgmSource.Play();
        }
    }

    // Memutar efek suara sekali pada volume penuh tanpa memotong SFX lain.
    public void PlaySFX(AudioClip clip) => PlaySFX(clip, 1f);

    // Memutar efek suara sekali dengan skala volume tertentu.
    public void PlaySFX(AudioClip clip, float volumeScale)
    {
        if (clip == null || sfxSource == null)
        {
            return;
        }

        sfxSource.PlayOneShot(clip, volumeScale);
    }

    // Mengembalikan musik gameplay saat scene dimuat ulang setelah kemenangan.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!victoryMusicActive || mode != LoadSceneMode.Single) return;
        victoryMusicActive = false;
        bgmSource.loop = true;
        bgmSource.clip = bgmGameplay;
        if (bgmGameplay != null) bgmSource.Play();
    }

    // Melepas listener scene dan referensi singleton saat AudioManager dihancurkan.
    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    // Mengganti BGM menjadi fanfare kemenangan satu kali putar.
    public void PlayVictoryMusic()
    {
        if (bgmSource == null || bgmVictory == null)
        {
            return;
        }

        victoryMusicActive = true;
        bgmSource.Stop();
        bgmSource.clip = bgmVictory;
        bgmSource.loop = false;
        bgmSource.Play();
    }

    // Memutar efek suara langkah kaki Kades.
    public void PlayFootstep()
    {
        PlaySFX(sfxFootstep);
    }
}

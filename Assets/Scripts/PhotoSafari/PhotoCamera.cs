using System.Collections;
using UnityEngine;

/// <summary>
/// Camara de fotos del jugador. Va en la camara en primera persona.
/// Click izquierdo (o Espacio) saca la foto, click derecho hace zoom.
/// </summary>
[RequireComponent(typeof(Camera))]
public sealed class PhotoCamera : MonoBehaviour
{
    [Header("Captura")]
    [Tooltip("Distancia maxima a la que se puede fotografiar un animal.")]
    [SerializeField] private float maxDistance = 80f;
    [Tooltip("Cuan centrado tiene que estar el animal, en grados desde el centro de la mira.")]
    [SerializeField] private float captureAngle = 10f;
    [Tooltip("Capas que pueden tapar al animal (arboles, terreno, etc).")]
    [SerializeField] private LayerMask occluders = ~0;

    [Header("Zoom")]
    [SerializeField] private float zoomedFov = 28f;
    [SerializeField] private float zoomSpeed = 10f;

    [Header("Foto")]
    [Tooltip("Guarda una miniatura real de la foto en el album.")]
    [SerializeField] private bool saveThumbnails = true;
    [SerializeField] private float shutterCooldown = 0.4f;
    [SerializeField] private bool shutterSound = true;

    public static PhotoCamera Instance { get; private set; }

    private Camera cam;
    private PhotoSafariHUD hud;
    private AudioSource audioSource;
    private AudioClip shutterClip;

    private float defaultFov;
    private float nextShotTime;
    private float nextAimCheckTime;
    private bool busy;
    private bool wasLocked;

    private void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
        defaultFov = cam.fieldOfView;

        if (shutterSound)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 0.5f;
            shutterClip = BuildShutterClip();
        }
    }

    private void Start()
    {
        hud = PhotoSafariHUD.Instance;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (hud == null)
        {
            hud = PhotoSafariHUD.Instance;
        }

        bool locked = Cursor.lockState == CursorLockMode.Locked;

        // Con el cursor libre (ESC) no se saca foto: ese click solo vuelve a capturar el mouse.
        if (!locked)
        {
            wasLocked = false;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, defaultFov, Time.deltaTime * zoomSpeed);

            if (hud != null)
            {
                hud.SetAim(false, default, false, false);
            }

            return;
        }

        bool zooming = Input.GetMouseButton(1);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, zooming ? zoomedFov : defaultFov, Time.deltaTime * zoomSpeed);

        if (hud != null)
        {
            hud.SetZoom(zooming, defaultFov / Mathf.Max(cam.fieldOfView, 0.01f));

            // El resaltado de la mira se actualiza salteado para no escanear en todos los frames.
            if (Time.time >= nextAimCheckTime)
            {
                nextAimCheckTime = Time.time + 0.08f;

                PhotoSubject aimed = FindTarget(out bool aimedTooFar);
                if (aimed == null)
                {
                    hud.SetAim(false, default, false, false);
                }
                else
                {
                    hud.SetAim(true, aimed.Animal, hud.IsCaptured(aimed.Animal), aimedTooFar);
                }
            }
        }

        bool shoot = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space);
        if (shoot && wasLocked && !busy && Time.time >= nextShotTime)
        {
            nextShotTime = Time.time + shutterCooldown;
            StartCoroutine(TakePhoto());
        }

        wasLocked = true;
    }

    private IEnumerator TakePhoto()
    {
        busy = true;

        if (audioSource != null && shutterClip != null)
        {
            audioSource.PlayOneShot(shutterClip);
        }

        PhotoSubject target = FindTarget(out bool targetTooFar);
        Texture2D thumbnail = null;

        if (target != null && !targetTooFar && saveThumbnails)
        {
            // Escondemos la interfaz un frame para que la miniatura sea solo el paisaje.
            if (hud != null)
            {
                hud.SetHudVisible(false);
            }

            yield return new WaitForEndOfFrame();

            thumbnail = CaptureThumbnail();

            if (hud != null)
            {
                hud.SetHudVisible(true);
            }
        }

        if (hud != null)
        {
            hud.OnPhotoTaken(target, thumbnail, targetTooFar);
        }

        busy = false;
    }

    /// <summary>
    /// Animal mas centrado en la mira y visible. Null si no hay ninguno.
    /// tooFar queda en true cuando lo unico encuadrado esta fuera de su distancia
    /// de captura (cada animal tiene la suya: a la mariposa hay que acercarse).
    /// </summary>
    private PhotoSubject FindTarget(out bool tooFar)
    {
        tooFar = false;

        Vector3 origin = cam.transform.position;
        Vector3 forward = cam.transform.forward;

        // Trabajamos con el coseno del angulo: nos evita un acos por animal y en la
        // escena puede haber miles de mariposas.
        float minDot = Mathf.Cos(captureAngle * Mathf.Deg2Rad);
        float maxDistanceSqr = maxDistance * maxDistance;

        // El candidato que si se puede fotografiar tiene prioridad sobre el que esta lejos.
        PhotoSubject bestValid = null;
        Vector3 bestValidPoint = Vector3.zero;
        float bestValidDistance = 0f;
        float bestValidDot = minDot;

        PhotoSubject bestAny = null;
        Vector3 bestAnyPoint = Vector3.zero;
        float bestAnyDistance = 0f;
        float bestAnyDot = minDot;

        var subjects = PhotoSubject.Active;
        int count = subjects.Count;

        for (int i = 0; i < count; ++i)
        {
            PhotoSubject subject = subjects[i];
            if (subject == null)
            {
                continue;
            }

            Vector3 point = subject.GetAimPoint();
            Vector3 delta = point - origin;
            float distanceSqr = delta.sqrMagnitude;

            if (distanceSqr < 0.0025f || distanceSqr > maxDistanceSqr)
            {
                continue;
            }

            float distance = Mathf.Sqrt(distanceSqr);
            float dot = Vector3.Dot(forward, delta) / distance;

            if (dot <= minDot)
            {
                continue;
            }

            float limit = subject.MaxPhotoDistance > 0f
                ? Mathf.Min(subject.MaxPhotoDistance, maxDistance)
                : maxDistance;

            if (distance <= limit && dot > bestValidDot)
            {
                bestValidDot = dot;
                bestValid = subject;
                bestValidPoint = point;
                bestValidDistance = distance;
            }

            if (dot > bestAnyDot)
            {
                bestAnyDot = dot;
                bestAny = subject;
                bestAnyPoint = point;
                bestAnyDistance = distance;
            }
        }

        PhotoSubject best;
        Vector3 bestPoint;
        float bestDistance;

        if (bestValid != null)
        {
            best = bestValid;
            bestPoint = bestValidPoint;
            bestDistance = bestValidDistance;
        }
        else if (bestAny != null)
        {
            best = bestAny;
            bestPoint = bestAnyPoint;
            bestDistance = bestAnyDistance;
            tooFar = true;
        }
        else
        {
            return null;
        }

        // Un solo raycast, y solo para el candidato: si algo lo tapa, no hay foto.
        if (IsBlocked(origin, bestPoint, bestDistance, best))
        {
            tooFar = false;
            return null;
        }

        return best;
    }

    private bool IsBlocked(Vector3 origin, Vector3 point, float distance, PhotoSubject subject)
    {
        Vector3 direction = (point - origin) / distance;

        if (!Physics.Raycast(origin, direction, out RaycastHit hit, distance - 0.05f, occluders, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        // Chocar contra el propio animal no cuenta como estar tapado.
        return !hit.transform.IsChildOf(subject.transform);
    }

    private static Texture2D CaptureThumbnail()
    {
        Texture2D full = null;

        try
        {
            full = ScreenCapture.CaptureScreenshotAsTexture();
            if (full == null)
            {
                return null;
            }

            const int height = 120;
            int width = Mathf.Max(1, Mathf.RoundToInt(height * (full.width / (float)full.height)));

            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.Default, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;

            Graphics.Blit(full, rt);
            RenderTexture.active = rt;

            Texture2D thumbnail = new Texture2D(width, height, TextureFormat.RGB24, false);
            thumbnail.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            thumbnail.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            return thumbnail;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("No se pudo guardar la miniatura de la foto: " + e.Message);
            return null;
        }
        finally
        {
            if (full != null)
            {
                Destroy(full);
            }
        }
    }

    /// <summary>Click de obturador generado por codigo, asi no hace falta ningun asset de audio.</summary>
    private static AudioClip BuildShutterClip()
    {
        const int sampleRate = 44100;
        const int samples = 4410; // 0.1 segundos
        float[] data = new float[samples];

        Random.State state = Random.state;
        Random.InitState(1234);

        for (int i = 0; i < samples; ++i)
        {
            float t = i / (float)samples;
            float envelope = Mathf.Exp(-14f * t);
            float click = Random.Range(-1f, 1f) * 0.6f + Mathf.Sin(t * 900f) * 0.4f;
            data[i] = click * envelope;
        }

        Random.state = state;

        AudioClip clip = AudioClip.Create("ShutterClick", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}

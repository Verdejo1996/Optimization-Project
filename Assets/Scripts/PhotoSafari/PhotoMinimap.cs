using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Radar circular abajo a la izquierda: muestra donde esta cada animal respecto del
/// jugador. No usa una segunda camara (seria un render extra de toda la escena):
/// dibuja puntitos de UI a partir de las posiciones, que es muchisimo mas barato.
/// </summary>
[DisallowMultipleComponent]
public sealed class PhotoMinimap : MonoBehaviour
{
    [Header("Radar")]
    [Tooltip("Alcance del radar en metros.")]
    [SerializeField] private float range = 60f;
    [SerializeField] private float size = 240f;
    [Tooltip("Cada cuanto se recalculan los puntos, en segundos.")]
    [SerializeField] private float refreshInterval = 0.1f;

    [Tooltip("Los animales grandes fuera de alcance se pegan al borde del radar para saber hacia donde ir.")]
    [SerializeField] private bool clampDistantAnimals = true;

    private const int TypeCount = 4;
    private const int PerType = 6;
    private const int MaxBlips = TypeCount * PerType;

    private struct Candidate
    {
        public Vector3 position;
        public float distanceSqr;
    }

    private readonly Candidate[] candidates = new Candidate[MaxBlips];
    private readonly int[] counts = new int[TypeCount];

    private PhotoSafariHUD hud;
    private Transform viewer;
    private Sprite circle;
    private Sprite ring;

    private Image[] blips;
    private RectTransform[] blipRects;
    private RectTransform northMarker;

    private float uiRadius;
    private float nextRefresh;

    private void Start()
    {
        hud = PhotoSafariHUD.Instance;
        if (hud == null || hud.CanvasRoot == null)
        {
            Debug.LogWarning("PhotoMinimap necesita un PhotoSafariHUD en la escena.");
            enabled = false;
            return;
        }

        circle = BuildCircleSprite();
        ring = BuildRingSprite();
        Build(hud.CanvasRoot);
    }

    private void Update()
    {
        if (Time.time < nextRefresh)
        {
            return;
        }

        nextRefresh = Time.time + refreshInterval;
        Refresh();
    }

    private void Refresh()
    {
        if (viewer == null)
        {
            viewer = PhotoCamera.Instance != null
                ? PhotoCamera.Instance.transform
                : (Camera.main != null ? Camera.main.transform : null);

            if (viewer == null)
            {
                return;
            }
        }

        Vector3 center = viewer.position;
        float rangeSqr = range * range;

        for (int i = 0; i < TypeCount; ++i)
        {
            counts[i] = 0;
        }

        // Barrido barato: solo distancia horizontal al cuadrado, sin raiz ni rotaciones.
        var subjects = PhotoSubject.Active;
        int count = subjects.Count;

        for (int i = 0; i < count; ++i)
        {
            PhotoSubject subject = subjects[i];
            if (subject == null)
            {
                continue;
            }

            int type = (int)subject.Animal;
            if (type < 0 || type >= TypeCount)
            {
                continue;
            }

            Vector3 position = subject.transform.position;
            float dx = position.x - center.x;
            float dz = position.z - center.z;
            float distanceSqr = dx * dx + dz * dz;

            bool outside = distanceSqr > rangeSqr;
            if (outside && (!clampDistantAnimals || type == (int)AnimalType.Butterfly))
            {
                // Las mariposas fuera de alcance no se muestran: son miles y taparian todo.
                continue;
            }

            Insert(type, position, distanceSqr);
        }

        // La rotacion solo se calcula para los pocos puntos que se dibujan.
        Quaternion inverseYaw = Quaternion.Inverse(Quaternion.Euler(0f, viewer.eulerAngles.y, 0f));
        float scale = uiRadius / range;
        int blip = 0;

        for (int type = 0; type < TypeCount; ++type)
        {
            AnimalType animal = (AnimalType)type;
            Color color = PhotoSubject.TypeColor(animal);
            bool captured = hud.IsCaptured(animal);
            int found = counts[type];

            for (int k = 0; k < found && blip < MaxBlips; ++k, ++blip)
            {
                Candidate candidate = candidates[type * PerType + k];

                Vector3 delta = candidate.position - center;
                delta.y = 0f;

                Vector3 local = inverseYaw * delta;
                Vector2 point = new Vector2(local.x, local.z) * scale;

                bool outside = candidate.distanceSqr > rangeSqr;
                if (outside)
                {
                    point = point.sqrMagnitude > 0.0001f ? point.normalized * uiRadius : Vector2.zero;
                }

                float dotSize = animal == AnimalType.Butterfly ? 9f : 14f;
                float alpha = captured ? 0.3f : 1f;

                if (outside)
                {
                    dotSize *= 0.65f;
                    alpha *= 0.7f;
                }

                blipRects[blip].sizeDelta = new Vector2(dotSize, dotSize);
                blipRects[blip].anchoredPosition = point;
                blips[blip].color = new Color(color.r, color.g, color.b, alpha);
                blips[blip].gameObject.SetActive(true);
            }
        }

        for (; blip < MaxBlips; ++blip)
        {
            blips[blip].gameObject.SetActive(false);
        }

        // La "N" gira alrededor del borde para no perder el norte.
        Vector3 north = inverseYaw * Vector3.forward;
        northMarker.anchoredPosition = new Vector2(north.x, north.z) * (uiRadius - 4f);
    }

    /// <summary>Guarda los PerType mas cercanos de cada tipo, ordenados, sin allocar nada.</summary>
    private void Insert(int type, Vector3 position, float distanceSqr)
    {
        int start = type * PerType;
        int n = counts[type];

        if (n == PerType && distanceSqr >= candidates[start + PerType - 1].distanceSqr)
        {
            return;
        }

        int at = n < PerType ? n : PerType - 1;

        while (at > 0 && candidates[start + at - 1].distanceSqr > distanceSqr)
        {
            candidates[start + at] = candidates[start + at - 1];
            --at;
        }

        candidates[start + at] = new Candidate { position = position, distanceSqr = distanceSqr };

        if (n < PerType)
        {
            counts[type] = n + 1;
        }
    }

    private void Build(Transform canvasRoot)
    {
        uiRadius = size * 0.5f - 12f;

        GameObject root = NewUI("Minimap", canvasRoot);
        Anchor(root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
            new Vector2(28f, 54f), new Vector2(size, size));

        // Fondo oscuro y, encima, un anillo real (no un circulo relleno: eso aclararia
        // todo el disco al mezclarse en espacio lineal).
        AddCircle("Background", root.transform, new Color(0.02f, 0.04f, 0.03f, 0.8f), size, Vector2.zero);

        Image border = AddImage("Ring", root.transform, new Color(1f, 1f, 1f, 0.55f),
            Vector2.zero, new Vector2(size + 4f, size + 4f));
        border.sprite = ring;

        // Cruz interna.
        AddImage("CrossH", root.transform, new Color(1f, 1f, 1f, 0.12f), Vector2.zero, new Vector2(size - 40f, 1f));
        AddImage("CrossV", root.transform, new Color(1f, 1f, 1f, 0.12f), Vector2.zero, new Vector2(1f, size - 40f));

        // Los puntos se crean una sola vez y se reciclan.
        blips = new Image[MaxBlips];
        blipRects = new RectTransform[MaxBlips];

        for (int i = 0; i < MaxBlips; ++i)
        {
            Image dot = AddCircle("Blip_" + i, root.transform, Color.white, 12f, Vector2.zero);
            dot.gameObject.SetActive(false);
            blips[i] = dot;
            blipRects[i] = (RectTransform)dot.transform;
        }

        // El jugador siempre en el centro, mirando hacia arriba.
        Image player = AddCircle("Player", root.transform, new Color(1f, 1f, 1f, 0.95f), 8f, Vector2.zero);
        AddImage("PlayerHeading", root.transform, new Color(1f, 1f, 1f, 0.8f), new Vector2(0f, 11f), new Vector2(2f, 14f));

        northMarker = (RectTransform)AddText("North", root.transform, "N", 18,
            new Color(1f, 1f, 1f, 0.7f), Vector2.zero, new Vector2(24f, 24f)).transform;

        AddText("Range", root.transform, "RADAR   " + Mathf.RoundToInt(range) + " m", 16,
            new Color(1f, 1f, 1f, 0.45f), new Vector2(0f, -size * 0.5f - 12f), new Vector2(200f, 22f));
    }

    // ------------------------------------------------------------ utilidades

    private static GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static RectTransform Anchor(GameObject go, Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size)
    {
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        return rt;
    }

    private Image AddCircle(string name, Transform parent, Color color, float diameter, Vector2 position)
    {
        Image image = AddImage(name, parent, color, position, new Vector2(diameter, diameter));
        image.sprite = circle;
        image.type = Image.Type.Simple;
        return image;
    }

    private static Image AddImage(string name, Transform parent, Color color, Vector2 position, Vector2 size)
    {
        GameObject go = NewUI(name, parent);
        Anchor(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Text AddText(string name, Transform parent, string content, int fontSize, Color color,
        Vector2 position, Vector2 size)
    {
        GameObject go = NewUI(name, parent);
        Anchor(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size);

        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (text.font == null)
        {
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        text.text = content;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    /// <summary>Anillo generado por codigo, para el borde del radar.</summary>
    private static Sprite BuildRingSprite()
    {
        const int resolution = 128;
        const float thickness = 2.5f;

        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[resolution * resolution];
        float radius = resolution * 0.5f - 1f;
        Vector2 center = new Vector2(resolution * 0.5f, resolution * 0.5f);

        for (int y = 0; y < resolution; ++y)
        {
            for (int x = 0; x < resolution; ++x)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float outer = Mathf.Clamp01(radius - distance);
                float inner = Mathf.Clamp01(distance - (radius - thickness));
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, Mathf.Min(outer, inner));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Circulo generado por codigo para no depender de ningun sprite del proyecto.</summary>
    private static Sprite BuildCircleSprite()
    {
        const int resolution = 64;
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[resolution * resolution];
        float radius = resolution * 0.5f - 1f;
        Vector2 center = new Vector2(resolution * 0.5f, resolution * 0.5f);

        for (int y = 0; y < resolution; ++y)
        {
            for (int x = 0; x < resolution; ++x)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float alpha = Mathf.Clamp01(radius - distance);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();

        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f), 100f);
    }
}

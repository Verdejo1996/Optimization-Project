using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Interfaz del juego: visor de camara + album con los 4 animales.
/// Toda la UI se arma por codigo, asi que alcanza con tener este componente
/// en un GameObject vacio de la escena.
/// </summary>
[DisallowMultipleComponent]
public sealed class PhotoSafariHUD : MonoBehaviour
{
    public static PhotoSafariHUD Instance { get; private set; }

    /// <summary>Canvas compartido, para que el radar se cuelgue del mismo.</summary>
    public Transform CanvasRoot => canvas != null ? canvas.transform : null;

    [Header("Colores")]
    [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.7f);
    [SerializeField] private Color targetColor = new Color(0.35f, 0.92f, 0.55f, 1f);
    [SerializeField] private Color repeatedColor = new Color(1f, 0.82f, 0.25f, 1f);
    [SerializeField] private Color missColor = new Color(1f, 0.45f, 0.4f, 1f);

    private static readonly AnimalType[] Order =
    {
        AnimalType.Butterfly,
        AnimalType.Deer,
        AnimalType.Fox,
        AnimalType.Rabbit
    };

    private sealed class Row
    {
        public Image background;
        public RawImage photo;
        public Text placeholder;
        public Text label;
        public GameObject check;
        public bool captured;
    }

    private readonly Dictionary<AnimalType, Row> rows = new Dictionary<AnimalType, Row>();
    private readonly List<Image> focusBars = new List<Image>();

    private Canvas canvas;
    private Font font;

    private Text counterText;
    private Text messageText;
    private Text aimLabel;
    private Text zoomText;
    private Text bannerText;
    private Image flash;

    private Color focusColor;
    private float messageTimer;
    private float flashTimer;
    private int capturedCount;

    private const float MessageDuration = 2.2f;
    private const float FlashDuration = 0.28f;

    private void Awake()
    {
        Instance = this;
        focusColor = idleColor;

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null)
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        BuildUI();
        UpdateCounter();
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
        // Fogonazo del flash.
        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;
            float a = Mathf.Clamp01(flashTimer / FlashDuration);
            flash.color = new Color(1f, 1f, 1f, a * 0.85f);
        }
        else if (flash.color.a > 0f)
        {
            flash.color = new Color(1f, 1f, 1f, 0f);
        }

        // Mensaje que se desvanece.
        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            float a = Mathf.Clamp01(messageTimer / 0.6f);
            Color c = messageText.color;
            messageText.color = new Color(c.r, c.g, c.b, a);
        }

        // La mira acompania al objetivo apuntado.
        for (int i = 0; i < focusBars.Count; ++i)
        {
            focusBars[i].color = Color.Lerp(focusBars[i].color, focusColor, Time.deltaTime * 12f);
        }
    }

    // ------------------------------------------------------------------ API

    public bool IsCaptured(AnimalType animal)
    {
        return rows.TryGetValue(animal, out Row row) && row.captured;
    }

    public void SetHudVisible(bool visible)
    {
        if (canvas != null)
        {
            canvas.enabled = visible;
        }
    }

    public void SetZoom(bool zooming, float factor)
    {
        if (zoomText == null)
        {
            return;
        }

        zoomText.text = "ZOOM x" + factor.ToString("0.0");
        zoomText.color = zooming ? targetColor : new Color(1f, 1f, 1f, 0.55f);
    }

    /// <summary>
    /// Feedback de la mira: verde si hay un animal nuevo encuadrado, amarillo si ya lo
    /// tenemos y rojo si esta encuadrado pero todavia demasiado lejos.
    /// </summary>
    public void SetAim(bool hasTarget, AnimalType animal, bool alreadyCaptured, bool tooFar)
    {
        if (!hasTarget)
        {
            focusColor = idleColor;
            aimLabel.text = string.Empty;
            return;
        }

        if (tooFar)
        {
            focusColor = missColor;
            aimLabel.color = missColor;
            aimLabel.text = PhotoSubject.DisplayName(animal) + "  (muy lejos, acercate)";
            return;
        }

        focusColor = alreadyCaptured ? repeatedColor : targetColor;
        aimLabel.color = focusColor;
        aimLabel.text = PhotoSubject.DisplayName(animal) + (alreadyCaptured ? "  (ya la tenes)" : "");
    }

    /// <summary>Resultado de apretar el obturador. subject en null = no habia nada encuadrado.</summary>
    public void OnPhotoTaken(PhotoSubject subject, Texture2D thumbnail, bool tooFar)
    {
        flashTimer = FlashDuration;

        if (subject == null)
        {
            ShowMessage("No hay ningun animal en el encuadre", missColor);
            return;
        }

        AnimalType animal = subject.Animal;
        string name = PhotoSubject.DisplayName(animal);

        if (tooFar)
        {
            ShowMessage("Muy lejos: acercate a " + PhotoSubject.WithArticle(animal), missColor);
            return;
        }

        if (!rows.TryGetValue(animal, out Row row))
        {
            return;
        }

        if (row.captured)
        {
            ShowMessage("Ya tenes la foto de: " + name, repeatedColor);
            return;
        }

        row.captured = true;
        capturedCount++;

        if (thumbnail != null)
        {
            row.photo.texture = thumbnail;
            row.photo.color = Color.white;
            row.placeholder.text = string.Empty;
        }
        else
        {
            row.placeholder.text = "OK";
            row.placeholder.color = targetColor;
        }

        row.label.color = targetColor;
        row.background.color = new Color(targetColor.r, targetColor.g, targetColor.b, 0.18f);
        row.check.SetActive(true);

        UpdateCounter();
        ShowMessage(CapturedLine(animal), targetColor);

        if (capturedCount >= Order.Length)
        {
            bannerText.text = "ALBUM COMPLETO - 4 / 4";
            bannerText.gameObject.SetActive(true);
        }
    }

    // -------------------------------------------------------------- interna

    private static string CapturedLine(AnimalType animal)
    {
        string name = PhotoSubject.DisplayName(animal);
        bool feminine = animal == AnimalType.Butterfly;
        return "Foto de " + name + " " + (feminine ? "conseguida!" : "conseguido!");
    }

    private void ShowMessage(string text, Color color)
    {
        messageText.text = text;
        messageText.color = color;
        messageTimer = MessageDuration;
    }

    private void UpdateCounter()
    {
        counterText.text = capturedCount + " / " + Order.Length;
        counterText.color = capturedCount >= Order.Length ? targetColor : new Color(1f, 1f, 1f, 0.85f);
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("PhotoSafari Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        canvasGo.layer = LayerMask.NameToLayer("UI");

        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Transform root = canvasGo.transform;

        BuildViewfinder(root);
        BuildAlbum(root);
        BuildMessages(root);

        flash = AddImage("Flash", root, new Color(1f, 1f, 1f, 0f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
    }

    private void BuildViewfinder(Transform root)
    {
        GameObject frame = NewUI("Viewfinder", root);
        Anchor(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1160f, 660f));

        // Esquinas del encuadre.
        Vector2[] corners = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) };
        for (int i = 0; i < corners.Length; ++i)
        {
            Vector2 a = corners[i];
            AddImage("CornerH", frame.transform, new Color(1f, 1f, 1f, 0.8f), a, a, a, Vector2.zero, new Vector2(96f, 6f));
            AddImage("CornerV", frame.transform, new Color(1f, 1f, 1f, 0.8f), a, a, a, Vector2.zero, new Vector2(6f, 96f));
        }

        // Cuadro de enfoque central (cambia de color cuando hay un animal apuntado).
        GameObject focus = NewUI("Focus", root);
        Anchor(focus, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(200f, 200f));

        for (int i = 0; i < corners.Length; ++i)
        {
            Vector2 a = corners[i];
            focusBars.Add(AddImage("FocusH", focus.transform, idleColor, a, a, a, Vector2.zero, new Vector2(38f, 4f)));
            focusBars.Add(AddImage("FocusV", focus.transform, idleColor, a, a, a, Vector2.zero, new Vector2(4f, 38f)));
        }

        // Punto central.
        focusBars.Add(AddImage("Dot", root, idleColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f)));

        // Nombre del animal apuntado, debajo de la mira.
        aimLabel = AddText("AimLabel", root, string.Empty, 26, TextAnchor.MiddleCenter, idleColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -132f), new Vector2(600f, 34f));

        // Datos de camara, solo decorativos.
        zoomText = AddText("Zoom", root, "ZOOM x1.0", 24, TextAnchor.UpperRight, new Color(1f, 1f, 1f, 0.55f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-32f, -28f), new Vector2(300f, 30f));

        AddText("Specs", root, "f/2.8   1/250   ISO 400", 20, TextAnchor.LowerRight, new Color(1f, 1f, 1f, 0.4f),
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-32f, 28f), new Vector2(400f, 26f));

        AddText("Hints", root, "CLICK IZQ  sacar foto        CLICK DER  zoom        WASD  moverse        ESC  liberar mouse",
            22, TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.55f),
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 26f), new Vector2(1400f, 30f));
    }

    private void BuildAlbum(Transform root)
    {
        const float rowHeight = 66f;
        const float rowGap = 8f;
        const float width = 320f;
        float height = 78f + Order.Length * rowHeight + (Order.Length - 1) * rowGap + 16f;

        GameObject panel = NewUI("Album", root);
        Anchor(panel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -28f), new Vector2(width, height));

        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.45f);
        bg.raycastTarget = false;

        AddText("Title", panel.transform, "ALBUM DE FOTOS", 24, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.9f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -16f), new Vector2(200f, 30f));

        counterText = AddText("Counter", panel.transform, "0 / 4", 26, TextAnchor.UpperRight, Color.white,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-16f, -16f), new Vector2(90f, 30f));

        AddText("Subtitle", panel.transform, "sacale una foto a cada animal", 18, TextAnchor.UpperLeft,
            new Color(1f, 1f, 1f, 0.5f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, -46f), new Vector2(300f, 24f));

        for (int i = 0; i < Order.Length; ++i)
        {
            AnimalType animal = Order[i];
            float y = -78f - i * (rowHeight + rowGap);

            GameObject rowGo = NewUI("Row_" + animal, panel.transform);
            Anchor(rowGo, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(-24f, rowHeight));
            RectTransform rowRect = (RectTransform)rowGo.transform;
            rowRect.anchoredPosition = new Vector2(0f, y);

            Image rowBg = rowGo.AddComponent<Image>();
            rowBg.color = new Color(1f, 1f, 1f, 0.07f);
            rowBg.raycastTarget = false;

            // Franja del color con el que aparece este animal en el radar.
            AddImage("Tint", rowGo.transform, PhotoSubject.TypeColor(animal),
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(5f, 0f));

            // Recuadro de la foto.
            Image slot = AddImage("Slot", rowGo.transform, new Color(0f, 0f, 0f, 0.55f),
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(10f, 0f), new Vector2(92f, 52f));

            Text placeholder = AddText("Placeholder", slot.transform, "?", 26, TextAnchor.MiddleCenter,
                new Color(1f, 1f, 1f, 0.45f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);

            GameObject photoGo = NewUI("Photo", slot.transform);
            Anchor(photoGo, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            RawImage photo = photoGo.AddComponent<RawImage>();
            photo.color = new Color(1f, 1f, 1f, 0f);
            photo.raycastTarget = false;

            Text label = AddText("Label", rowGo.transform, PhotoSubject.DisplayName(animal), 26, TextAnchor.MiddleLeft,
                new Color(1f, 1f, 1f, 0.85f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(114f, 0f), new Vector2(160f, 34f));

            GameObject check = BuildCheck(rowGo.transform);
            check.SetActive(false);

            rows[animal] = new Row
            {
                background = rowBg,
                photo = photo,
                placeholder = placeholder,
                label = label,
                check = check
            };
        }
    }

    private void BuildMessages(Transform root)
    {
        messageText = AddText("Message", root, string.Empty, 36, TextAnchor.MiddleCenter, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -250f), new Vector2(1200f, 50f));
        messageText.fontStyle = FontStyle.Bold;
        messageText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

        bannerText = AddText("Banner", root, string.Empty, 44, TextAnchor.UpperCenter, targetColor,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -40f), new Vector2(900f, 60f));
        bannerText.fontStyle = FontStyle.Bold;
        bannerText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        bannerText.gameObject.SetActive(false);
    }

    private GameObject BuildCheck(Transform parent)
    {
        GameObject check = NewUI("Check", parent);
        Anchor(check, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-14f, 0f), new Vector2(30f, 30f));

        Image shortBar = AddImage("Short", check.transform, targetColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-8f, -4f), new Vector2(14f, 5f));
        shortBar.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);

        Image longBar = AddImage("Long", check.transform, targetColor,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(2f, 1f), new Vector2(26f, 5f));
        longBar.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        return check;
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

    private static Image AddImage(string name, Transform parent, Color color,
        Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size)
    {
        GameObject go = NewUI(name, parent);
        Anchor(go, min, max, pivot, position, size);

        Image image = go.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private Text AddText(string name, Transform parent, string content, int size, TextAnchor alignment, Color color,
        Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 rect)
    {
        GameObject go = NewUI(name, parent);
        Anchor(go, min, max, pivot, position, rect);

        Text text = go.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }
}

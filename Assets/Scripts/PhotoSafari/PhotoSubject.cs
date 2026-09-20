using System.Collections.Generic;
using UnityEngine;

/// <summary>Los cuatro animales a los que hay que sacarles foto.</summary>
public enum AnimalType
{
    Butterfly = 0,
    Deer = 1,
    Fox = 2,
    Rabbit = 3
}

/// <summary>
/// Marca a un animal como fotografiable. Va en cada animal de la escena y en los
/// prefabs que se instancian: todos los clones cuentan para el mismo casillero.
/// </summary>
[DisallowMultipleComponent]
public sealed class PhotoSubject : MonoBehaviour
{
    private static readonly List<PhotoSubject> active = new List<PhotoSubject>();

    /// <summary>Todos los animales vivos en la escena, sin usar Find ni FindObjectsOfType.</summary>
    public static IReadOnlyList<PhotoSubject> Active => active;

    [SerializeField] private AnimalType animal = AnimalType.Deer;

    [Tooltip("Distancia maxima, en metros, para poder fotografiar a este animal. 0 = usar la de la camara.")]
    [SerializeField] private float maxPhotoDistance = 0f;

    [Tooltip("Opcional: punto al que hay que apuntar. Si queda vacio se usa el centro de los renderers.")]
    [SerializeField] private Transform aimPoint;

    private bool measured;
    private Vector3 localCenter;
    private float radius = 0.25f;

    public AnimalType Animal => animal;

    /// <summary>Distancia maxima propia de este animal. 0 significa "usar la de la camara".</summary>
    public float MaxPhotoDistance => maxPhotoDistance;

    /// <summary>Radio aproximado del animal, en metros.</summary>
    public float Radius
    {
        get
        {
            if (!measured)
            {
                Measure();
            }

            return radius;
        }
    }

    // Si el proyecto tiene deshabilitado el domain reload la lista estatica sobrevive
    // entre plays, asi que la limpiamos a mano al arrancar.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        active.Clear();
    }

    private void OnEnable()
    {
        active.Add(this);
    }

    private void OnDisable()
    {
        active.Remove(this);
    }

    /// <summary>
    /// Centro visual del animal, que es a lo que apunta la camara. Es barato: el offset
    /// respecto del transform se mide una sola vez (hay muchisimas mariposas en escena).
    /// </summary>
    public Vector3 GetAimPoint()
    {
        if (aimPoint != null)
        {
            return aimPoint.position;
        }

        if (!measured)
        {
            Measure();
        }

        return transform.TransformPoint(localCenter);
    }

    private void Measure()
    {
        measured = true;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        bool found = false;
        Bounds bounds = default;

        for (int i = 0; i < renderers.Length; ++i)
        {
            Renderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            if (!found)
            {
                bounds = r.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        if (!found)
        {
            return;
        }

        localCenter = transform.InverseTransformPoint(bounds.center);
        radius = Mathf.Max(0.1f, bounds.extents.magnitude);
    }

    /// <summary>Color con el que se identifica cada animal en el radar y en el album.</summary>
    public static Color TypeColor(AnimalType type)
    {
        switch (type)
        {
            case AnimalType.Butterfly: return new Color(0.40f, 0.85f, 0.95f);
            case AnimalType.Deer: return new Color(0.96f, 0.70f, 0.25f);
            case AnimalType.Fox: return new Color(0.95f, 0.35f, 0.25f);
            case AnimalType.Rabbit: return new Color(0.90f, 0.90f, 0.95f);
            default: return Color.white;
        }
    }

    /// <summary>"la Mariposa" / "el Ciervo", para los mensajes.</summary>
    public static string WithArticle(AnimalType type)
    {
        string article = type == AnimalType.Butterfly ? "la " : "el ";
        return article + DisplayName(type);
    }

    public static string DisplayName(AnimalType type)
    {
        switch (type)
        {
            case AnimalType.Butterfly: return "Mariposa";
            case AnimalType.Deer: return "Ciervo";
            case AnimalType.Fox: return "Zorro";
            case AnimalType.Rabbit: return "Conejo";
            default: return type.ToString();
        }
    }
}

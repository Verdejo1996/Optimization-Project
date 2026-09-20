using UnityEngine;

/// <summary>
/// Rota una luz direccional de forma continua para simular el paso del día.
/// </summary>
public sealed class SunRotation : MonoBehaviour
{
    private static readonly int ExposureProperty = Shader.PropertyToID("_Exposure");

    [Tooltip("Grados que rota el sol por segundo. Un valor negativo invierte el ciclo.")]
    [SerializeField] private float rotationSpeed = 5f;

    [Header("Skybox")]
    [Tooltip("Se detecta automáticamente desde Render Settings si se deja vacío.")]
    [SerializeField] private Material skyboxMaterial;
    [SerializeField] private Light sunLight;
    [SerializeField] private float dayExposure = 0.0035f;
    [SerializeField] private float nightExposure = 0.0002f;

    private void Awake()
    {
        if (sunLight == null)
        {
            sunLight = GetComponentInChildren<Light>();
        }

        if (skyboxMaterial == null)
        {
            skyboxMaterial = RenderSettings.skybox;
        }
    }

    private void Update()
    {
        transform.Rotate(Vector3.right, rotationSpeed * Time.deltaTime, Space.Self);
        UpdateSkyboxExposure();
    }

    private void UpdateSkyboxExposure()
    {
        if (sunLight == null || skyboxMaterial == null || !skyboxMaterial.HasProperty(ExposureProperty))
        {
            return;
        }

        float sunAltitude = -sunLight.transform.forward.y;
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.15f, sunAltitude));
        skyboxMaterial.SetFloat(ExposureProperty, Mathf.Lerp(nightExposure, dayExposure, daylight));
    }
}

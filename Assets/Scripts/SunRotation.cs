using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sincroniza el sol, la iluminación y el skybox durante el ciclo día/noche.
/// </summary>
public sealed class SunRotation : MonoBehaviour
{
    private static readonly int ExposureProperty = Shader.PropertyToID("_Exposure");

    [Tooltip("Grados que rota el sol por segundo. Un valor negativo invierte el ciclo.")]
    [SerializeField] private float rotationSpeed = 0.5f;

    [Header("Skybox")]
    [Tooltip("Se detecta automáticamente desde Render Settings si se deja vacío.")]
    [SerializeField] private Material skyboxMaterial;
    [SerializeField] private Light sunLight;
    [SerializeField] private float dayExposure = 0.0035f;
    [SerializeField] private float nightExposure = 0.0002f;
    [SerializeField] private float nightAmbientIntensity = 0f;
    [Tooltip("Volumen global de la escena para oscurecer también los objetos con iluminación horneada.")]
    [SerializeField] private Volume postProcessVolume;
    [SerializeField] private float nightPostExposure = -2f;

    private Material originalSkybox;
    private Material runtimeSkybox;
    private ColorAdjustments colorAdjustments;
    private float daySunIntensity;
    private float dayShadowStrength;
    private float dayAmbientIntensity;
    private float dayReflectionIntensity;
    private float dayPostExposure;
    private bool dayPostExposureOverride;

    private void OnEnable()
    {
        if (sunLight == null)
        {
            sunLight = GetComponentInChildren<Light>();
        }

        originalSkybox = RenderSettings.skybox;
        if (skyboxMaterial == null)
        {
            skyboxMaterial = originalSkybox;
        }

        if (skyboxMaterial != null && skyboxMaterial.HasProperty(ExposureProperty))
        {
            runtimeSkybox = new Material(skyboxMaterial);
            runtimeSkybox.name = skyboxMaterial.name + " (Runtime)";
            RenderSettings.skybox = runtimeSkybox;
        }

        if (sunLight != null)
        {
            daySunIntensity = sunLight.intensity;
            dayShadowStrength = sunLight.shadowStrength;
        }

        dayAmbientIntensity = RenderSettings.ambientIntensity;
        dayReflectionIntensity = RenderSettings.reflectionIntensity;

        if (postProcessVolume != null && postProcessVolume.profile.TryGet(out colorAdjustments))
        {
            dayPostExposure = colorAdjustments.postExposure.value;
            dayPostExposureOverride = colorAdjustments.postExposure.overrideState;
            colorAdjustments.postExposure.overrideState = true;
        }

        UpdateLighting();
    }

    private void Update()
    {
        transform.Rotate(Vector3.right, rotationSpeed * Time.deltaTime, Space.Self);
        UpdateLighting();
    }

    private void UpdateLighting()
    {
        if (sunLight == null)
        {
            return;
        }

        // -forward apunta desde el suelo hacia el sol. Vale 1 al mediodía y <= 0 de noche.
        float sunAltitude = -sunLight.transform.forward.y;
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sunAltitude));

        if (runtimeSkybox != null)
        {
            runtimeSkybox.SetFloat(ExposureProperty, Mathf.Lerp(nightExposure, dayExposure, daylight));
        }

        sunLight.intensity = daySunIntensity * daylight;
        sunLight.shadowStrength = dayShadowStrength * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sunAltitude / 0.2f));
        RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbientIntensity, dayAmbientIntensity, daylight);
        RenderSettings.reflectionIntensity = dayReflectionIntensity * daylight;

        if (colorAdjustments != null)
        {
            colorAdjustments.postExposure.value = Mathf.Lerp(nightPostExposure, dayPostExposure, daylight);
        }
    }

    private void OnDisable()
    {
        if (sunLight != null)
        {
            sunLight.intensity = daySunIntensity;
            sunLight.shadowStrength = dayShadowStrength;
        }

        RenderSettings.ambientIntensity = dayAmbientIntensity;
        RenderSettings.reflectionIntensity = dayReflectionIntensity;

        if (colorAdjustments != null)
        {
            colorAdjustments.postExposure.value = dayPostExposure;
            colorAdjustments.postExposure.overrideState = dayPostExposureOverride;
        }

        if (runtimeSkybox != null)
        {
            if (RenderSettings.skybox == runtimeSkybox)
            {
                RenderSettings.skybox = originalSkybox;
            }

            Destroy(runtimeSkybox);
        }
    }
}

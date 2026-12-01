using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

[RequireComponent(typeof(Light))]
public class ARLightEstimation : MonoBehaviour
{
    [Header("Посилання")]
    [SerializeField] private ARCameraManager arCameraManager;
    [SerializeField] private Light mainLight;
    [SerializeField] private TMP_Text infoText;

    [Header("Що запитувати у AR")]
    [SerializeField] private LightEstimation requestedEstimation =
        LightEstimation.AmbientIntensity | LightEstimation.AmbientColor;

    [Header("Сила ефекту")]
    [SerializeField] private float intensityMultiplier = 1f;
    [SerializeField] private float ambientStrength = 0.6f;

    private readonly StringBuilder info = new StringBuilder();

    private void Awake()
    {
        if (mainLight == null) mainLight = GetComponent<Light>();
        mainLight.useColorTemperature = true;
        GraphicsSettings.lightsUseColorTemperature = true;

        if (arCameraManager == null && Camera.main != null)
            arCameraManager = Camera.main.GetComponent<ARCameraManager>();

        if (arCameraManager != null)
            arCameraManager.requestedLightEstimation = requestedEstimation;
    }

    private void OnEnable()
    {
        if (arCameraManager != null) arCameraManager.frameReceived += OnCameraFrameReceived;
    }

    private void OnDisable()
    {
        if (arCameraManager != null) arCameraManager.frameReceived -= OnCameraFrameReceived;
    }

    private void OnCameraFrameReceived(ARCameraFrameEventArgs args)
    {
        ARLightEstimationData light = args.lightEstimation;
        info.Clear();

        float brightness = 1f;
        Color ambientTint = Color.white;

        if (light.averageBrightness.HasValue)
        {
            brightness = light.averageBrightness.Value;
            mainLight.intensity = brightness * intensityMultiplier;
            info.AppendLine($"Яскравість: {brightness:F2}");
        }
        else
        {
            info.AppendLine("Яскравість: н/д");
        }

        if (light.averageColorTemperature.HasValue)
        {
            float temperature = light.averageColorTemperature.Value;
            mainLight.colorTemperature = temperature;
            ambientTint = Mathf.CorrelatedColorTemperatureToRGB(temperature);
            info.AppendLine($"Температура світла: {temperature:F0} K");
        }
        else
        {
            info.AppendLine("Температура світла: н/д");
        }

        if (light.colorCorrection.HasValue)
        {
            mainLight.color = light.colorCorrection.Value;
            ambientTint = light.colorCorrection.Value;
            info.AppendLine($"Color correction: {light.colorCorrection.Value}");
        }

        if (light.mainLightDirection.HasValue)
        {
            mainLight.transform.rotation = Quaternion.LookRotation(light.mainLightDirection.Value);
            info.AppendLine($"Main light direction: {light.mainLightDirection.Value}");
        }

        if (light.mainLightColor.HasValue)
        {
            mainLight.color = light.mainLightColor.Value;
            info.AppendLine($"Main light color: {light.mainLightColor.Value}");
        }

        if (light.averageMainLightBrightness.HasValue)
        {
            mainLight.intensity = light.averageMainLightBrightness.Value * intensityMultiplier;
        }

        if (light.mainLightIntensityLumens.HasValue)
        {
            info.AppendLine($"Main light intensity: {light.mainLightIntensityLumens.Value:F0} lm");
        }

        if (light.ambientSphericalHarmonics.HasValue)
        {
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientProbe = light.ambientSphericalHarmonics.Value;
            info.AppendLine("Spherical harmonics: yes");
        }
        else
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambientTint * brightness * ambientStrength;
        }

        if (infoText != null) infoText.text = info.ToString();
    }
}
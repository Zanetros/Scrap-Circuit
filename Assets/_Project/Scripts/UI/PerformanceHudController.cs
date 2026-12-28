using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class PerformanceHudController : MonoBehaviour
    {
        [SerializeField, Range(0.1f, 2f)] private float sampleIntervalSeconds = 0.5f;

        private UIDocument _uiDocument;
        private Label _fpsValueLabel;
        private Label _gpuTempValueLabel;
        private GpuTemperatureReader _gpuReader;
        private PerformanceMetricsSampler _sampler;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            BindVisualElements();
            _sampler.SampleTemperatureImmediately();
            RefreshDisplay();
        }

        private void EnsureInitialized()
        {
            if (_uiDocument == null)
            {
                _uiDocument = GetComponent<UIDocument>();
            }

            if (_gpuReader == null)
            {
                _gpuReader = new GpuTemperatureReader();
            }

            if (_sampler == null)
            {
                _sampler = new PerformanceMetricsSampler(sampleIntervalSeconds, _gpuReader.ReadTemperatureCelsius);
            }
        }

        private void Update()
        {
            if (_sampler != null && _sampler.RecordFrame(Time.unscaledDeltaTime))
            {
                RefreshDisplay();
            }
        }

        private void OnDestroy()
        {
            if (_gpuReader != null)
            {
                _gpuReader.Dispose();
                _gpuReader = null;
            }
        }

        public static string FormatFpsText(int fps)
        {
            return fps > 0 ? fps.ToString() : "--";
        }

        public static string FormatGpuTempText(int? tempCelsius)
        {
            return tempCelsius.HasValue ? $"{tempCelsius.Value}°C" : "N/A";
        }

        private void BindVisualElements()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                return;
            }

            VisualElement root = _uiDocument.rootVisualElement;
            _fpsValueLabel = root.Q<Label>("perf-fps-value");
            _gpuTempValueLabel = root.Q<Label>("perf-gpu-temp-value");
        }

        private void RefreshDisplay()
        {
            if (_fpsValueLabel == null || _gpuTempValueLabel == null)
            {
                BindVisualElements();
            }

            if (_sampler == null)
            {
                return;
            }

            if (_fpsValueLabel != null)
            {
                _fpsValueLabel.text = FormatFpsText(_sampler.CurrentFps);
            }

            if (_gpuTempValueLabel != null)
            {
                _gpuTempValueLabel.text = FormatGpuTempText(_sampler.GpuTemperatureCelsius);
                ThermalStatus status = _sampler.GpuThermalStatus;
                _gpuTempValueLabel.EnableInClassList("perf-value--normal", status == ThermalStatus.Normal);
                _gpuTempValueLabel.EnableInClassList("perf-value--warm", status == ThermalStatus.Warm);
                _gpuTempValueLabel.EnableInClassList("perf-value--hot", status == ThermalStatus.Hot);
                _gpuTempValueLabel.EnableInClassList("perf-value--unavailable", status == ThermalStatus.Unavailable);
            }
        }
    }
}

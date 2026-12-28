using System;

namespace ScrapCircuit.Core
{
    public enum ThermalStatus
    {
        Unavailable = 0,
        Normal = 1,
        Warm = 2,
        Hot = 3
    }

    public sealed class PerformanceMetricsSampler
    {
        public const int WarmThresholdCelsius = 70;
        public const int HotThresholdCelsius = 80;

        private readonly float _sampleIntervalSeconds;
        private readonly Func<int?> _gpuTempProvider;

        private float _accumulatedTime;
        private int _accumulatedFrames;

        public int CurrentFps { get; private set; }
        public float FrameTimeMs { get; private set; }
        public int? GpuTemperatureCelsius { get; private set; }
        public ThermalStatus GpuThermalStatus => ClassifyTemperature(GpuTemperatureCelsius);

        public PerformanceMetricsSampler(float sampleIntervalSeconds, Func<int?> gpuTempProvider)
        {
            _sampleIntervalSeconds = sampleIntervalSeconds > 0.05f ? sampleIntervalSeconds : 0.5f;
            _gpuTempProvider = gpuTempProvider;
        }

        public bool RecordFrame(float unscaledDeltaTime)
        {
            if (unscaledDeltaTime <= 0f)
            {
                return false;
            }

            _accumulatedTime += unscaledDeltaTime;
            _accumulatedFrames++;

            if (_accumulatedTime < _sampleIntervalSeconds)
            {
                return false;
            }

            float averageDelta = _accumulatedTime / _accumulatedFrames;
            CurrentFps = (int)Math.Round(_accumulatedFrames / _accumulatedTime);
            FrameTimeMs = averageDelta * 1000f;
            GpuTemperatureCelsius = _gpuTempProvider != null ? _gpuTempProvider() : null;

            _accumulatedTime = 0f;
            _accumulatedFrames = 0;
            return true;
        }

        public void SampleTemperatureImmediately()
        {
            GpuTemperatureCelsius = _gpuTempProvider != null ? _gpuTempProvider() : null;
        }

        public static ThermalStatus ClassifyTemperature(int? celsius)
        {
            if (!celsius.HasValue)
            {
                return ThermalStatus.Unavailable;
            }

            if (celsius.Value >= HotThresholdCelsius)
            {
                return ThermalStatus.Hot;
            }

            if (celsius.Value >= WarmThresholdCelsius)
            {
                return ThermalStatus.Warm;
            }

            return ThermalStatus.Normal;
        }
    }
}

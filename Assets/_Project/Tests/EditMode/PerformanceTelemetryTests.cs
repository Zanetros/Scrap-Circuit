using NUnit.Framework;
using ScrapCircuit.Core;
using ScrapCircuit.UI;

namespace ScrapCircuit.Tests.EditMode
{
    public sealed class PerformanceTelemetryTests
    {
        [Test]
        public void ResolveTargetFrameRate_ClampsAndHandlesInvalidRefreshRates()
        {
            Assert.AreEqual(60, FrameRateBootstrap.ResolveTargetFrameRate(60d));
            Assert.AreEqual(120, FrameRateBootstrap.ResolveTargetFrameRate(120d));
            Assert.AreEqual(144, FrameRateBootstrap.ResolveTargetFrameRate(144d));
            Assert.AreEqual(144, FrameRateBootstrap.ResolveTargetFrameRate(240d));
            Assert.AreEqual(60, FrameRateBootstrap.ResolveTargetFrameRate(30d));
            Assert.AreEqual(60, FrameRateBootstrap.ResolveTargetFrameRate(0d));
            Assert.AreEqual(60, FrameRateBootstrap.ResolveTargetFrameRate(double.NaN));
            Assert.AreEqual(60, FrameRateBootstrap.ResolveTargetFrameRate(double.PositiveInfinity));
        }

        [Test]
        public void PerformanceMetricsSampler_ComputesFpsAndPollsTemperatureOnInterval()
        {
            int pollCount = 0;
            int currentTemp = 64;
            PerformanceMetricsSampler sampler = new PerformanceMetricsSampler(0.5f, () =>
            {
                pollCount++;
                return currentTemp;
            });

            for (int i = 0; i < 29; i++)
            {
                Assert.IsFalse(sampler.RecordFrame(1f / 60f));
            }

            Assert.AreEqual(0, pollCount);
            Assert.IsTrue(sampler.RecordFrame(1f / 60f));
            Assert.AreEqual(1, pollCount);
            Assert.AreEqual(60, sampler.CurrentFps);
            Assert.AreEqual(64, sampler.GpuTemperatureCelsius);
            Assert.AreEqual(ThermalStatus.Normal, sampler.GpuThermalStatus);
        }

        [Test]
        public void PerformanceMetricsSampler_ClassifiesThermalThresholds()
        {
            Assert.AreEqual(ThermalStatus.Unavailable, PerformanceMetricsSampler.ClassifyTemperature(null));
            Assert.AreEqual(ThermalStatus.Normal, PerformanceMetricsSampler.ClassifyTemperature(69));
            Assert.AreEqual(ThermalStatus.Warm, PerformanceMetricsSampler.ClassifyTemperature(70));
            Assert.AreEqual(ThermalStatus.Warm, PerformanceMetricsSampler.ClassifyTemperature(79));
            Assert.AreEqual(ThermalStatus.Hot, PerformanceMetricsSampler.ClassifyTemperature(80));
            Assert.AreEqual(ThermalStatus.Hot, PerformanceMetricsSampler.ClassifyTemperature(88));
        }

        [Test]
        public void PerformanceHudController_FormatsFpsAndTemperature()
        {
            Assert.AreEqual("--", PerformanceHudController.FormatFpsText(0));
            Assert.AreEqual("--", PerformanceHudController.FormatFpsText(-5));
            Assert.AreEqual("120", PerformanceHudController.FormatFpsText(120));

            Assert.AreEqual("N/A", PerformanceHudController.FormatGpuTempText(null));
            Assert.AreEqual("58°C", PerformanceHudController.FormatGpuTempText(58));
        }
    }
}

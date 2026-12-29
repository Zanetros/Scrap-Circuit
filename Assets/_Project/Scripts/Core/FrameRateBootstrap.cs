using UnityEngine;

namespace ScrapCircuit.Core
{
    public static class FrameRateBootstrap
    {
        public const int DefaultFallbackFps = 60;
        public const int EditorTargetFps = 60;
        public const int MinTargetFps = 60;
        public const int MaxTargetFps = 144;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyDefaultFrameRateLimit()
        {
            QualitySettings.vSyncCount = 1;
#if UNITY_EDITOR
            Application.targetFrameRate = EditorTargetFps;
#else
            Application.targetFrameRate = -1;
#endif
        }

        public static int ResolveTargetFrameRate(double refreshRateHz)
        {
            if (double.IsNaN(refreshRateHz) || double.IsInfinity(refreshRateHz) || refreshRateHz <= 0d)
            {
                return DefaultFallbackFps;
            }

            int rounded = Mathf.RoundToInt((float)refreshRateHz);
            return Mathf.Clamp(rounded, MinTargetFps, MaxTargetFps);
        }
    }
}

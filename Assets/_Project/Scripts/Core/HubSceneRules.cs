using System;

namespace ScrapCircuit.Core
{
    public static class HubSceneRules
    {
        public const string MainHubSceneName = "MainHub";

        public static bool IsMainHubScene(string sceneName)
        {
            return !string.IsNullOrEmpty(sceneName)
                && string.Equals(sceneName, MainHubSceneName, StringComparison.OrdinalIgnoreCase);
        }
    }
}

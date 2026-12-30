using UnityEngine;

namespace ScrapCircuit.Core
{
    public static class PlayerLocator
    {
        public const string PlayerTag = "Player";
        private const int RetryFrameInterval = 30;

        private static Transform _cachedTransform;
        private static HealthComponent _cachedHealth;
        private static int _lastLookupFrame = int.MinValue;

        public static Transform Transform
        {
            get
            {
                if (_cachedTransform == null)
                {
                    TryRefresh();
                }

                return _cachedTransform;
            }
        }

        public static HealthComponent Health
        {
            get
            {
                if (_cachedTransform == null || _cachedHealth == null)
                {
                    TryRefresh();
                }

                return _cachedHealth;
            }
        }

        public static void ForceRefresh()
        {
            _lastLookupFrame = int.MinValue;
            TryRefresh();
        }

        private static void TryRefresh()
        {
            int frame = Time.frameCount;
            if (frame - _lastLookupFrame < RetryFrameInterval && _lastLookupFrame != int.MinValue)
            {
                return;
            }

            _lastLookupFrame = frame;
            GameObject player = GameObject.FindWithTag(PlayerTag);
            _cachedTransform = player != null ? player.transform : null;
            _cachedHealth = player != null ? player.GetComponent<HealthComponent>() : null;
            if (_cachedTransform != null)
            {
                _lastLookupFrame = int.MinValue;
            }
        }
    }
}

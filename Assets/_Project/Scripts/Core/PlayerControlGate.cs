namespace ScrapCircuit.Core
{
    public static class PlayerControlGate
    {
        private static int _lockCount;
        private static int _fireSuppressCount;

        public static bool IsLocked => _lockCount > 0;
        public static bool IsFireSuppressed => _lockCount > 0 || _fireSuppressCount > 0;

        public static void PushLock()
        {
            _lockCount++;
        }

        public static void PopLock()
        {
            if (_lockCount > 0)
            {
                _lockCount--;
            }
        }

        public static void PushFireSuppression()
        {
            _fireSuppressCount++;
        }

        public static void PopFireSuppression()
        {
            if (_fireSuppressCount > 0)
            {
                _fireSuppressCount--;
            }
        }

        public static void Reset()
        {
            _lockCount = 0;
            _fireSuppressCount = 0;
        }
    }
}

using System;
using System.Runtime.InteropServices;

namespace ScrapCircuit.Core
{
    public sealed class GpuTemperatureReader : IDisposable
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const string NvmlLibrary = "nvml.dll";
        private const int NvmlSuccess = 0;
        private const uint NvmlTemperatureGpu = 0;

        [DllImport(NvmlLibrary, EntryPoint = "nvmlInit_v2")]
        private static extern int NvmlInit();

        [DllImport(NvmlLibrary, EntryPoint = "nvmlShutdown")]
        private static extern int NvmlShutdown();

        [DllImport(NvmlLibrary, EntryPoint = "nvmlDeviceGetHandleByIndex_v2")]
        private static extern int NvmlDeviceGetHandleByIndex(uint index, out IntPtr device);

        [DllImport(NvmlLibrary, EntryPoint = "nvmlDeviceGetTemperature")]
        private static extern int NvmlDeviceGetTemperature(IntPtr device, uint sensorType, out uint temp);

        private IntPtr _deviceHandle;
        private bool _initialized;
        private bool _unavailable;
#endif
        private bool _disposed;

        public bool IsAvailable
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                EnsureInitialized();
                return _initialized && _deviceHandle != IntPtr.Zero;
#else
                return false;
#endif
            }
        }

        public int? ReadTemperatureCelsius()
        {
            if (_disposed)
            {
                return null;
            }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            EnsureInitialized();
            if (!_initialized || _deviceHandle == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                if (NvmlDeviceGetTemperature(_deviceHandle, NvmlTemperatureGpu, out uint temp) == NvmlSuccess)
                {
                    return (int)temp;
                }
            }
            catch (Exception)
            {
                _unavailable = true;
                _initialized = false;
                _deviceHandle = IntPtr.Zero;
            }
#endif
            return null;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (_initialized)
            {
                try
                {
                    NvmlShutdown();
                }
                catch (Exception)
                {
                }

                _initialized = false;
                _deviceHandle = IntPtr.Zero;
            }
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private void EnsureInitialized()
        {
            if (_initialized || _unavailable)
            {
                return;
            }

            try
            {
                if (NvmlInit() != NvmlSuccess)
                {
                    _unavailable = true;
                    return;
                }

                if (NvmlDeviceGetHandleByIndex(0, out _deviceHandle) != NvmlSuccess)
                {
                    NvmlShutdown();
                    _unavailable = true;
                    return;
                }

                _initialized = true;
            }
            catch (Exception)
            {
                _unavailable = true;
            }
        }
#endif
    }
}

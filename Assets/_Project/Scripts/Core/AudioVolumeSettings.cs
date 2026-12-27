using System;
using UnityEngine;

namespace ScrapCircuit.Core
{
    public enum AudioChannel
    {
        Player = 0,
        Enemies = 1,
        Music = 2
    }

    /// <summary>
    /// Centralized runtime audio volume settings with PlayerPrefs persistence
    /// for Master, Player, Enemies, and Music channels.
    /// </summary>
    public static class AudioVolumeSettings
    {
        private const string MasterKey = "ScrapCircuit_Vol_Master";
        private const string PlayerKey = "ScrapCircuit_Vol_Player";
        private const string EnemiesKey = "ScrapCircuit_Vol_Enemies";
        private const string MusicKey = "ScrapCircuit_Vol_Music";

        private static bool _initialized;
        private static float _master = 1f;
        private static float _player = 1f;
        private static float _enemies = 1f;
        private static float _music = 1f;

        public static event Action VolumesChanged;

        public static float Master
        {
            get { EnsureInitialized(); return _master; }
            set
            {
                EnsureInitialized();
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_master, clamped)) return;
                _master = clamped;
                AudioListener.volume = _master;
                PlayerPrefs.SetFloat(MasterKey, _master);
                VolumesChanged?.Invoke();
            }
        }

        public static float Player
        {
            get { EnsureInitialized(); return _player; }
            set
            {
                EnsureInitialized();
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_player, clamped)) return;
                _player = clamped;
                PlayerPrefs.SetFloat(PlayerKey, _player);
                VolumesChanged?.Invoke();
            }
        }

        public static float Enemies
        {
            get { EnsureInitialized(); return _enemies; }
            set
            {
                EnsureInitialized();
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_enemies, clamped)) return;
                _enemies = clamped;
                PlayerPrefs.SetFloat(EnemiesKey, _enemies);
                VolumesChanged?.Invoke();
            }
        }

        public static float Music
        {
            get { EnsureInitialized(); return _music; }
            set
            {
                EnsureInitialized();
                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_music, clamped)) return;
                _music = clamped;
                PlayerPrefs.SetFloat(MusicKey, _music);
                VolumesChanged?.Invoke();
            }
        }

        public static float GetChannelMultiplier(AudioChannel channel)
        {
            EnsureInitialized();
            switch (channel)
            {
                case AudioChannel.Player: return _player;
                case AudioChannel.Enemies: return _enemies;
                case AudioChannel.Music: return _music;
                default: return 1f;
            }
        }

        public static void Save()
        {
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _master = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
            _player = Mathf.Clamp01(PlayerPrefs.GetFloat(PlayerKey, 1f));
            _enemies = Mathf.Clamp01(PlayerPrefs.GetFloat(EnemiesKey, 1f));
            _music = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));

            AudioListener.volume = _master;
        }
    }
}

using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Routes an AudioSource through an AudioVolumeSettings channel (Player, Enemies, or Music)
    /// so pause-menu volume sliders update both looping and PlayOneShot clips immediately.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioChannelTag : MonoBehaviour
    {
        [SerializeField] private AudioChannel channel = AudioChannel.Player;
        [SerializeField, Range(0f, 1f)] private float baseVolume = 1f;

        private AudioSource _audioSource;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            ApplyVolume();
        }

        private void OnEnable()
        {
            AudioVolumeSettings.VolumesChanged += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable()
        {
            AudioVolumeSettings.VolumesChanged -= ApplyVolume;
        }

        private void ApplyVolume()
        {
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
                if (_audioSource == null) return;
            }

            _audioSource.volume = baseVolume * AudioVolumeSettings.GetChannelMultiplier(channel);
        }
    }
}

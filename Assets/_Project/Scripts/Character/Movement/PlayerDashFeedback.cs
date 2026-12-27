using UnityEngine;

namespace ScrapCircuit.Character
{
    /// <summary>
    /// Plays the whoosh sound and thruster/trail particle burst whenever PlayerMotor dashes.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerMotor))]
    public sealed class PlayerDashFeedback : MonoBehaviour
    {
        [Header("Visual")]
        [SerializeField] private ParticleSystem dashBurstParticles;

        [Header("Audio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip dashWhooshClip;
        [SerializeField, Range(0f, 1f)] private float dashVolume = 0.75f;

        private PlayerMotor _motor;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
            }
        }

        private void OnEnable()
        {
            if (_motor != null)
            {
                _motor.Dashed += OnDashed;
            }
        }

        private void OnDisable()
        {
            if (_motor != null)
            {
                _motor.Dashed -= OnDashed;
            }
        }

        private void OnDashed(Vector3 dashDirection, float _)
        {
            if (dashBurstParticles != null)
            {
                if (dashDirection.sqrMagnitude > 0.001f)
                {
                    // Emit trail opposite to dash travel direction
                    dashBurstParticles.transform.rotation = Quaternion.LookRotation(-dashDirection.normalized, Vector3.up);
                }

                dashBurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                dashBurstParticles.Play();
            }

            if (audioSource != null && dashWhooshClip != null)
            {
                audioSource.pitch = Random.Range(0.95f, 1.06f);
                audioSource.PlayOneShot(dashWhooshClip, dashVolume);
            }
        }
    }
}

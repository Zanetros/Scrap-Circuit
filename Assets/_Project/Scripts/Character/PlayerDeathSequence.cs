using ScrapCircuit.Circuit;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace ScrapCircuit.Character
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    [MovedFrom(true, "ScrapCircuit.Character", "ScrapCircuit.Character", "PlayerDeathReloader")]
    public sealed class PlayerDeathSequence : MonoBehaviour
    {
        [Header("Death Fall Animation")]
        [SerializeField] private Transform visualRoot;
        [SerializeField, Min(0.1f)] private float fallDuration = 0.75f;
        [SerializeField, Range(45f, 110f)] private float fallAngleDegrees = 90f;
        [SerializeField] private bool fallToRight = true;
        [SerializeField, Min(0f)] private float floorClearance = 0.02f;

        private HealthComponent _health;
        private PlayerMotor _motor;
        private PlayerAimController _aimController;
        private PlayerBasicAttack _basicAttack;
        private ChassisSocketSystem _socketSystem;
        private CharacterController _characterController;
        private Renderer[] _visualRenderers;

        private bool _isPlaying;
        private float _elapsed;
        private float _floorWorldY;
        private Quaternion _initialLocalRotation;
        private Vector3 _initialLocalPosition;

        public bool IsPlaying => _isPlaying;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _motor = GetComponent<PlayerMotor>();
            _aimController = GetComponent<PlayerAimController>();
            _basicAttack = GetComponent<PlayerBasicAttack>();
            _socketSystem = GetComponent<ChassisSocketSystem>();
            _characterController = GetComponent<CharacterController>();

            if (visualRoot == null)
            {
                Transform foundVisual = transform.Find("VisualRoot");
                visualRoot = foundVisual != null ? foundVisual : transform;
            }

            if (visualRoot != null)
            {
                _visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
            }
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.Died += OnPlayerDied;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Died -= OnPlayerDied;
            }
        }

        private void Update()
        {
            if (!_isPlaying || visualRoot == null)
            {
                return;
            }

            _elapsed += Time.deltaTime;
            float sideSign = fallToRight ? -1f : 1f;
            float angle = EvaluateFallAngle(_elapsed, fallDuration, fallAngleDegrees, sideSign);

            visualRoot.localPosition = _initialLocalPosition;
            visualRoot.localRotation = _initialLocalRotation * Quaternion.Euler(0f, 0f, angle);

            if (TryGetLowestBodyY(out float lowestBodyY))
            {
                float liftY = ComputeFloorLiftY(lowestBodyY, _floorWorldY, floorClearance);
                if (liftY > 0f)
                {
                    visualRoot.position += new Vector3(0f, liftY, 0f);
                }
            }

            if (_elapsed >= fallDuration)
            {
                _isPlaying = false;
            }
        }

        public static float EvaluateFallNormalized(float elapsed, float duration)
        {
            if (duration <= 0f)
            {
                return 1f;
            }

            float t = Mathf.Clamp01(elapsed / duration);
            if (t < 0.78f)
            {
                float k = t / 0.78f;
                return k * k;
            }

            float bounceT = (t - 0.78f) / 0.22f;
            float bounce = Mathf.Sin(bounceT * Mathf.PI) * 0.08f;
            return Mathf.Clamp01(1f - bounce);
        }

        public static float EvaluateFallAngle(float elapsed, float duration, float targetAngleDegrees, float sideSign)
        {
            return EvaluateFallNormalized(elapsed, duration) * targetAngleDegrees * sideSign;
        }

        public static float ComputeFloorLiftY(float currentLowestY, float floorY, float clearance)
        {
            float targetMinY = floorY + Mathf.Max(0f, clearance);
            return Mathf.Max(0f, targetMinY - currentLowestY);
        }

        private void OnPlayerDied()
        {
            if (_isPlaying)
            {
                return;
            }

            _isPlaying = true;
            _elapsed = 0f;

            DisablePlayerControl();

            if (visualRoot != null)
            {
                _visualRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
                _initialLocalRotation = visualRoot.localRotation;
                _initialLocalPosition = visualRoot.localPosition;
                _floorWorldY = TryGetLowestBodyY(out float lowestY) ? lowestY : transform.position.y;
            }
        }

        private bool TryGetLowestBodyY(out float lowestY)
        {
            lowestY = float.PositiveInfinity;
            if (_visualRenderers == null || _visualRenderers.Length == 0)
            {
                return false;
            }

            bool found = false;
            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                Renderer r = _visualRenderers[i];
                if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer)
                {
                    continue;
                }

                float minY = r.bounds.min.y;
                if (minY < lowestY)
                {
                    lowestY = minY;
                    found = true;
                }
            }

            return found;
        }

        private void DisablePlayerControl()
        {
            if (_motor != null) _motor.enabled = false;
            if (_aimController != null) _aimController.enabled = false;
            if (_basicAttack != null) _basicAttack.enabled = false;
            if (_socketSystem != null) _socketSystem.enabled = false;
            if (_characterController != null) _characterController.enabled = false;
        }
    }
}

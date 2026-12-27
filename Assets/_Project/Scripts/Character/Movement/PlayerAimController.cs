using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Character
{
    /// <summary>
    /// Resolves planar aim direction from either Mouse cursor (plane raycast)
    /// or Gamepad right stick (camera-aligned), auto-switching based on last active device.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerAimController : MonoBehaviour, IAimProvider
    {
        [Header("References")]
        [SerializeField] private IsometricCameraRig cameraRig;
        [SerializeField] private Camera targetCamera;

        [Header("Settings")]
        [SerializeField, Range(0.05f, 0.5f)] private float gamepadDeadzone = 0.2f;
        [SerializeField, Min(0.5f)] private float gamepadAimPointDistance = 4f;
        [SerializeField] private float mouseMovementThresholdPixels = 2f;

        private bool _usingGamepadAim;
        private Vector2 _lastMouseScreenPos;
        private bool _hasLastMousePos;
        private Vector3 _aimDirection = Vector3.forward;
        private Vector3 _aimWorldPoint;
        private bool _hasValidAim;

        public Vector3 AimDirection => _aimDirection;
        public Vector3 AimWorldPoint => _aimWorldPoint;
        public bool HasValidAim => _hasValidAim;
        public bool IsUsingGamepadAim => _usingGamepadAim;

        private void Awake()
        {
            if (cameraRig == null)
            {
                cameraRig = FindFirstObjectByType<IsometricCameraRig>();
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            _aimDirection = transform.forward;
            _aimWorldPoint = transform.position + _aimDirection * gamepadAimPointDistance;
        }

        private void Update()
        {
            UpdateInputMode();

            if (_usingGamepadAim)
            {
                UpdateGamepadAim();
            }
            else
            {
                UpdateMouseAim();
            }
        }

        private void UpdateInputMode()
        {
            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && gamepad.rightStick.ReadValue().sqrMagnitude >= gamepadDeadzone * gamepadDeadzone)
            {
                _usingGamepadAim = true;
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mousePos = mouse.position.ReadValue();
                if (!_hasLastMousePos)
                {
                    _lastMouseScreenPos = mousePos;
                    _hasLastMousePos = true;
                }
                else if ((mousePos - _lastMouseScreenPos).sqrMagnitude >= mouseMovementThresholdPixels * mouseMovementThresholdPixels)
                {
                    _usingGamepadAim = false;
                    _lastMouseScreenPos = mousePos;
                }
            }
        }

        private void UpdateMouseAim()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null)
                {
                    return;
                }
            }

            Vector2 screenPos = mouse.position.ReadValue();
            Ray ray = targetCamera.ScreenPointToRay(screenPos);
            Plane aimPlane = new Plane(Vector3.up, transform.position);

            if (!aimPlane.Raycast(ray, out float enter))
            {
                return;
            }

            Vector3 hitPoint = ray.GetPoint(enter);
            Vector3 toTarget = hitPoint - transform.position;
            toTarget.y = 0f;

            _aimWorldPoint = hitPoint;
            if (toTarget.sqrMagnitude > 0.0025f)
            {
                _aimDirection = toTarget.normalized;
                _hasValidAim = true;
            }
        }

        private void UpdateGamepadAim()
        {
            Gamepad gamepad = Gamepad.current;
            if (gamepad == null)
            {
                return;
            }

            Vector2 stick = gamepad.rightStick.ReadValue();
            if (stick.sqrMagnitude < gamepadDeadzone * gamepadDeadzone)
            {
                _aimWorldPoint = transform.position + _aimDirection * gamepadAimPointDistance;
                return;
            }

            Vector3 worldDir = cameraRig != null
                ? cameraRig.InputToWorldDirection(stick)
                : new Vector3(stick.x, 0f, stick.y);

            worldDir.y = 0f;
            if (worldDir.sqrMagnitude > 0.0001f)
            {
                _aimDirection = worldDir.normalized;
                _aimWorldPoint = transform.position + _aimDirection * gamepadAimPointDistance;
                _hasValidAim = true;
            }
        }
    }
}

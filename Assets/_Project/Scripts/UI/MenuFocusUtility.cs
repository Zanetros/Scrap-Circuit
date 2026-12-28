using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ScrapCircuit.UI
{
    public static class MenuFocusUtility
    {
        private const float StickDeadzoneSq = 0.16f;
        private const float MouseMoveThresholdSq = 4f;

        private static bool _hooksRegistered;
        private static bool _lastInputWasGamepad;

        public static bool IsGamepadNavigationActive =>
            ShouldAutoFocusForGamepad(Gamepad.all.Count > 0, _lastInputWasGamepad);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            _lastInputWasGamepad = false;
            EnsureHooksRegistered();
        }

        public static bool ShouldAutoFocusForGamepad(bool hasConnectedGamepad, bool lastInputWasGamepad)
        {
            return hasConnectedGamepad && lastInputWasGamepad;
        }

        public static void ApplyInitialFocus(VisualElement defaultElement, VisualElement root = null)
        {
            EnsureHooksRegistered();

            if (IsGamepadNavigationActive)
            {
                defaultElement?.Focus();
                return;
            }

            ClearFocus(defaultElement, root);
        }

        public static void ClearFocus(VisualElement element = null, VisualElement root = null)
        {
            element?.Blur();
            VisualElement scope = root ?? element?.panel?.visualTree;
            scope?.focusController?.focusedElement?.Blur();
        }

        private static void EnsureHooksRegistered()
        {
            if (_hooksRegistered)
            {
                return;
            }

            InputSystem.onDeviceChange += OnDeviceChange;
            InputSystem.onAfterUpdate += OnAfterInputUpdate;
            _hooksRegistered = true;
        }

        private static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is Gamepad &&
                (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected) &&
                Gamepad.all.Count == 0)
            {
                _lastInputWasGamepad = false;
            }
        }

        private static void OnAfterInputUpdate()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null &&
                (mouse.delta.ReadValue().sqrMagnitude > MouseMoveThresholdSq ||
                 mouse.leftButton.wasPressedThisFrame ||
                 mouse.rightButton.wasPressedThisFrame ||
                 mouse.middleButton.wasPressedThisFrame))
            {
                _lastInputWasGamepad = false;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            {
                _lastInputWasGamepad = false;
                return;
            }

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null && HasMeaningfulGamepadInput(gamepad))
            {
                _lastInputWasGamepad = true;
            }
        }

        private static bool HasMeaningfulGamepadInput(Gamepad gamepad)
        {
            return gamepad.leftStick.ReadValue().sqrMagnitude > StickDeadzoneSq ||
                   gamepad.rightStick.ReadValue().sqrMagnitude > StickDeadzoneSq ||
                   gamepad.dpad.ReadValue().sqrMagnitude > StickDeadzoneSq ||
                   gamepad.buttonSouth.wasPressedThisFrame ||
                   gamepad.buttonNorth.wasPressedThisFrame ||
                   gamepad.buttonEast.wasPressedThisFrame ||
                   gamepad.buttonWest.wasPressedThisFrame ||
                   gamepad.startButton.wasPressedThisFrame ||
                   gamepad.selectButton.wasPressedThisFrame ||
                   gamepad.leftShoulder.wasPressedThisFrame ||
                   gamepad.rightShoulder.wasPressedThisFrame ||
                   gamepad.leftTrigger.wasPressedThisFrame ||
                   gamepad.rightTrigger.wasPressedThisFrame;
        }
    }
}

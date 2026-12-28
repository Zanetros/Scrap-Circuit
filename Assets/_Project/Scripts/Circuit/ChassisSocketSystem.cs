using System;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Circuit
{
    public enum SocketFireChannel
    {
        Left = 0,
        Right = 1
    }

    [DisallowMultipleComponent]
    public sealed class ChassisSocketSystem : MonoBehaviour, IMassProvider
    {
        [Header("Weapon Sockets")]
        [SerializeField] private Transform[] weaponSocketTransforms = new Transform[2];

        [Header("Combat Input")]
        [Tooltip("Optional override for Left Socket fire. Leave empty for Left Mouse / Gamepad LB fallback.")]
        [SerializeField] private InputActionReference fireLeftActionReference;
        [Tooltip("Optional override for Right Socket fire. Leave empty for Right Mouse / Gamepad RB fallback.")]
        [SerializeField] private InputActionReference fireRightActionReference;
        [SerializeField] private Transform aimReference;
        [SerializeField] private LayerMask weaponHitMask = ~0;

        [Header("Audio")]
        [SerializeField] private AudioSource equipAudioSource;
        [SerializeField] private AudioClip socketEquipClip;
        [SerializeField, Range(0f, 1f)] private float equipVolume = 0.8f;

        private WeaponModuleBase[] _equippedModules;
        private IAimProvider _aimProvider;
        private InputAction _runtimeFallbackFireLeft;
        private InputAction _runtimeFallbackFireRight;
        private float _totalAttachedMass;

        public event Action<int, ModuleDefinition> ModuleEquipped;

        public float AdditionalMass => _totalAttachedMass;
        public int SocketCount => weaponSocketTransforms != null ? weaponSocketTransforms.Length : 0;

        public int EquippedCount
        {
            get
            {
                if (_equippedModules == null) return 0;
                int count = 0;
                for (int i = 0; i < _equippedModules.Length; i++)
                {
                    if (_equippedModules[i] != null) count++;
                }
                return count;
            }
        }

        public bool HasFreeSocket => FindFirstFreeSocketIndex() >= 0;

        private void Awake()
        {
            int count = weaponSocketTransforms != null ? weaponSocketTransforms.Length : 0;
            _equippedModules = new WeaponModuleBase[count];
            _aimProvider = GetComponent<IAimProvider>();

            if (equipAudioSource == null)
            {
                equipAudioSource = GetComponent<AudioSource>();
            }

            if (aimReference == null)
            {
                Transform visualRoot = transform.Find("VisualRoot");
                aimReference = visualRoot != null ? visualRoot : transform;
            }
        }

        private void OnEnable()
        {
            if (fireLeftActionReference != null && fireLeftActionReference.action != null)
            {
                fireLeftActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackFireLeftAction();
                _runtimeFallbackFireLeft.Enable();
            }

            if (fireRightActionReference != null && fireRightActionReference.action != null)
            {
                fireRightActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackFireRightAction();
                _runtimeFallbackFireRight.Enable();
            }
        }

        private void OnDisable()
        {
            if (fireLeftActionReference != null && fireLeftActionReference.action != null)
            {
                fireLeftActionReference.action.Disable();
            }

            if (_runtimeFallbackFireLeft != null)
            {
                _runtimeFallbackFireLeft.Disable();
            }

            if (fireRightActionReference != null && fireRightActionReference.action != null)
            {
                fireRightActionReference.action.Disable();
            }

            if (_runtimeFallbackFireRight != null)
            {
                _runtimeFallbackFireRight.Disable();
            }

            if (_equippedModules != null)
            {
                for (int i = 0; i < _equippedModules.Length; i++)
                {
                    if (_equippedModules[i] != null)
                    {
                        _equippedModules[i].TickWeapon(false, transform.forward, transform.position, 0f);
                    }
                }
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackFireLeft?.Dispose();
            _runtimeFallbackFireRight?.Dispose();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || _equippedModules == null || _equippedModules.Length == 0)
            {
                return;
            }

            bool isLeftTriggerHeld = IsFireLeftPressed();
            bool isRightTriggerHeld = IsFireRightPressed();
            Vector3 aimDir = (_aimProvider != null && _aimProvider.HasValidAim)
                ? _aimProvider.AimDirection
                : (aimReference != null ? aimReference.forward : transform.forward);
            Vector3 aimWorldPoint = (_aimProvider != null && _aimProvider.HasValidAim)
                ? _aimProvider.AimWorldPoint
                : transform.position + aimDir * 8f;
            float dt = Time.deltaTime;

            for (int i = 0; i < _equippedModules.Length; i++)
            {
                WeaponModuleBase module = _equippedModules[i];
                if (module != null)
                {
                    SocketFireChannel channel = GetSocketFireChannel(i);
                    bool isTriggerHeld = channel == SocketFireChannel.Left
                        ? isLeftTriggerHeld
                        : isRightTriggerHeld;
                    module.TickWeapon(isTriggerHeld, aimDir, aimWorldPoint, dt);
                }
            }
        }

        public static SocketFireChannel ResolveSocketFireChannel(string socketTransformName, int socketIndex)
        {
            if (!string.IsNullOrWhiteSpace(socketTransformName))
            {
                if (socketTransformName.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return SocketFireChannel.Left;
                }

                if (socketTransformName.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return SocketFireChannel.Right;
                }
            }

            return socketIndex % 2 == 0 ? SocketFireChannel.Left : SocketFireChannel.Right;
        }

        public SocketFireChannel GetSocketFireChannel(int socketIndex)
        {
            string rawName = (weaponSocketTransforms != null &&
                              socketIndex >= 0 &&
                              socketIndex < weaponSocketTransforms.Length &&
                              weaponSocketTransforms[socketIndex] != null)
                ? weaponSocketTransforms[socketIndex].name
                : null;

            return ResolveSocketFireChannel(rawName, socketIndex);
        }

        public ModuleDefinition GetEquippedDefinition(int socketIndex)
        {
            if (_equippedModules == null || socketIndex < 0 || socketIndex >= _equippedModules.Length)
            {
                return null;
            }

            WeaponModuleBase mod = _equippedModules[socketIndex];
            return mod != null ? mod.Definition : null;
        }

        public string GetSocketDisplayName(int socketIndex)
        {
            if (weaponSocketTransforms != null &&
                socketIndex >= 0 &&
                socketIndex < weaponSocketTransforms.Length &&
                weaponSocketTransforms[socketIndex] != null)
            {
                string raw = weaponSocketTransforms[socketIndex].name;
                if (raw.Contains("Left")) return "Left Socket";
                if (raw.Contains("Right")) return "Right Socket";
                return raw;
            }

            return $"Socket {socketIndex + 1}";
        }

        public bool TryEquipModule(ModuleDefinition definition)
        {
            int socketIndex = FindFirstFreeSocketIndex();
            return socketIndex >= 0 && EquipModuleAtSocket(socketIndex, definition);
        }

        public bool EquipModuleAtSocket(int socketIndex, ModuleDefinition definition)
        {
            if (definition == null || definition.equippedPrefab == null)
            {
                return false;
            }

            if (_equippedModules == null || socketIndex < 0 || socketIndex >= _equippedModules.Length)
            {
                return false;
            }

            Transform socketTransform = weaponSocketTransforms[socketIndex];
            if (socketTransform == null)
            {
                return false;
            }

            WeaponModuleBase existing = _equippedModules[socketIndex];
            if (existing != null)
            {
                existing.OnDetached();
                Destroy(existing.gameObject);
                _equippedModules[socketIndex] = null;
            }

            WeaponModuleBase instance = Instantiate(definition.equippedPrefab, socketTransform, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.Initialize(definition, transform, weaponHitMask);

            _equippedModules[socketIndex] = instance;
            RecalculateMass();

            if (equipAudioSource != null && socketEquipClip != null)
            {
                equipAudioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                equipAudioSource.PlayOneShot(socketEquipClip, equipVolume);
            }

            ModuleEquipped?.Invoke(socketIndex, definition);
            return true;
        }

        public int FindFirstFreeSocketIndex()
        {
            if (_equippedModules == null)
            {
                return -1;
            }

            for (int i = 0; i < _equippedModules.Length; i++)
            {
                if (_equippedModules[i] == null)
                {
                    return i;
                }
            }

            return -1;
        }

        private void RecalculateMass()
        {
            float sum = 0f;
            if (_equippedModules != null)
            {
                for (int i = 0; i < _equippedModules.Length; i++)
                {
                    WeaponModuleBase mod = _equippedModules[i];
                    if (mod != null && mod.Definition != null)
                    {
                        sum += Mathf.Max(0f, mod.Definition.mass);
                    }
                }
            }

            _totalAttachedMass = sum;
        }

        private bool IsFireLeftPressed()
        {
            if (fireLeftActionReference != null && fireLeftActionReference.action != null)
            {
                return fireLeftActionReference.action.IsPressed();
            }

            return _runtimeFallbackFireLeft != null && _runtimeFallbackFireLeft.IsPressed();
        }

        private bool IsFireRightPressed()
        {
            if (fireRightActionReference != null && fireRightActionReference.action != null)
            {
                return fireRightActionReference.action.IsPressed();
            }

            return _runtimeFallbackFireRight != null && _runtimeFallbackFireRight.IsPressed();
        }

        private void EnsureFallbackFireLeftAction()
        {
            if (_runtimeFallbackFireLeft != null)
            {
                return;
            }

            _runtimeFallbackFireLeft = new InputAction("FireLeftModule", InputActionType.Button);
            _runtimeFallbackFireLeft.AddBinding("<Mouse>/leftButton");
            _runtimeFallbackFireLeft.AddBinding("<Gamepad>/leftShoulder");
        }

        private void EnsureFallbackFireRightAction()
        {
            if (_runtimeFallbackFireRight != null)
            {
                return;
            }

            _runtimeFallbackFireRight = new InputAction("FireRightModule", InputActionType.Button);
            _runtimeFallbackFireRight.AddBinding("<Mouse>/rightButton");
            _runtimeFallbackFireRight.AddBinding("<Gamepad>/rightShoulder");
        }
    }
}

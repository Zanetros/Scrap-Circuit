using System;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Circuit
{
    /// <summary>
    /// Manages the player's modular weapon sockets (2 slots initially, expandable to a full graph).
    /// Implements IMassProvider so attached modules automatically affect PlayerMotor weight and inertia.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChassisSocketSystem : MonoBehaviour, IMassProvider
    {
        [Header("Weapon Sockets")]
        [SerializeField] private Transform[] weaponSocketTransforms = new Transform[2];

        [Header("Combat Input")]
        [Tooltip("Assign Player/Attack, or leave empty for Left Click / Gamepad RB & West fallback.")]
        [SerializeField] private InputActionReference fireActionReference;
        [SerializeField] private Transform aimReference;
        [SerializeField] private LayerMask weaponHitMask = ~0;

        [Header("Audio")]
        [SerializeField] private AudioSource equipAudioSource;
        [SerializeField] private AudioClip socketEquipClip;
        [SerializeField, Range(0f, 1f)] private float equipVolume = 0.8f;

        private WeaponModuleBase[] _equippedModules;
        private IAimProvider _aimProvider;
        private InputAction _runtimeFallbackFire;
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
            if (fireActionReference != null && fireActionReference.action != null)
            {
                fireActionReference.action.Enable();
            }
            else
            {
                EnsureFallbackFireAction();
                _runtimeFallbackFire.Enable();
            }
        }

        private void OnDisable()
        {
            if (fireActionReference != null && fireActionReference.action != null)
            {
                fireActionReference.action.Disable();
            }

            if (_runtimeFallbackFire != null)
            {
                _runtimeFallbackFire.Disable();
            }
        }

        private void OnDestroy()
        {
            _runtimeFallbackFire?.Dispose();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || _equippedModules == null || _equippedModules.Length == 0)
            {
                return;
            }

            bool isTriggerHeld = IsFirePressed();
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
                    module.TickWeapon(isTriggerHeld, aimDir, aimWorldPoint, dt);
                }
            }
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
                if (raw.Contains("Left")) return "Socket Esquerdo";
                if (raw.Contains("Right")) return "Socket Direito";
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

            // Replace existing module cleanly if this socket is already occupied.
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

        private bool IsFirePressed()
        {
            if (fireActionReference != null && fireActionReference.action != null)
            {
                return fireActionReference.action.IsPressed();
            }

            return _runtimeFallbackFire != null && _runtimeFallbackFire.IsPressed();
        }

        private void EnsureFallbackFireAction()
        {
            if (_runtimeFallbackFire != null)
            {
                return;
            }

            _runtimeFallbackFire = new InputAction("FireModules", InputActionType.Button);
            _runtimeFallbackFire.AddBinding("<Mouse>/leftButton");
            _runtimeFallbackFire.AddBinding("<Gamepad>/rightShoulder");
            _runtimeFallbackFire.AddBinding("<Gamepad>/buttonWest");
        }
    }
}

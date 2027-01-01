using System;
using ScrapCircuit.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ScrapCircuit.Circuit
{
    [DisallowMultipleComponent]
    public sealed class ChassisSocketSystem : MonoBehaviour, IMassProvider, IMoveSpeedModifierProvider, IDashModifierProvider
    {
        [Header("Weapon Sockets")]
        [SerializeField] private Transform[] weaponSocketTransforms = new Transform[2];

        [Header("Passive Sockets")]
        [SerializeField] private Transform backSocketTransform;
        [SerializeField] private Transform feetSocketTransform;
        [SerializeField] private Vector3 backSocketLocalOffset = new Vector3(0f, 1.0f, -0.45f);
        [SerializeField] private Vector3 feetSocketLocalOffset = new Vector3(0f, 0.1f, 0f);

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

        private Transform[] _socketTransforms;
        private WeaponModuleBase[] _equippedModules;
        private IAimProvider _aimProvider;
        private InputAction _runtimeFallbackFireLeft;
        private InputAction _runtimeFallbackFireRight;
        private float _totalAttachedMass;
        private float _totalMoveSpeedMultiplier = 1f;
        private float _totalDashCooldownMultiplier = 1f;
        private float _totalDashDurationMultiplier = 1f;
        private int _equippedWeaponCount;

        public event Action<int, ModuleDefinition> ModuleEquipped;

        public float AdditionalMass => _totalAttachedMass;
        public float MoveSpeedMultiplier => _totalMoveSpeedMultiplier;
        public float DashCooldownMultiplier => _totalDashCooldownMultiplier;
        public float DashDurationMultiplier => _totalDashDurationMultiplier;
        public int EquippedWeaponCount => _equippedWeaponCount;
        public bool IsFiring { get; private set; }
        public bool IsLeftChannelFiring { get; private set; }
        public bool IsRightChannelFiring { get; private set; }
        public int SocketCount => _socketTransforms != null
            ? _socketTransforms.Length
            : (weaponSocketTransforms != null ? weaponSocketTransforms.Length : 0);

        public int EquippedCount
        {
            get
            {
                if (_equippedModules == null) return 0;
                int count = 0;
                for (int i = 0; i < _equippedModules.Length; i++) if (_equippedModules[i] != null) count++;
                return count;
            }
        }

        public bool HasFreeSocket => FindFirstFreeSocketIndex() >= 0;

        private void Awake()
        {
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

            InitializeSocketTransforms();
            _equippedModules = new WeaponModuleBase[_socketTransforms.Length];
            if (!TryGetComponent<ModularChassisPartController>(out _)) gameObject.AddComponent<ModularChassisPartController>();
        }

        private void OnEnable()
        {
            if (fireLeftActionReference != null && fireLeftActionReference.action != null) fireLeftActionReference.action.Enable();
            else { EnsureFallbackFireLeftAction(); _runtimeFallbackFireLeft.Enable(); }

            if (fireRightActionReference != null && fireRightActionReference.action != null) fireRightActionReference.action.Enable();
            else { EnsureFallbackFireRightAction(); _runtimeFallbackFireRight.Enable(); }
        }

        private void OnDisable()
        {
            if (fireLeftActionReference != null && fireLeftActionReference.action != null) fireLeftActionReference.action.Disable();
            _runtimeFallbackFireLeft?.Disable();
            if (fireRightActionReference != null && fireRightActionReference.action != null) fireRightActionReference.action.Disable();
            _runtimeFallbackFireRight?.Disable();

            IsFiring = false;
            IsLeftChannelFiring = false;
            IsRightChannelFiring = false;
            if (_equippedModules != null)
            {
                for (int i = 0; i < _equippedModules.Length; i++)
                {
                    if (_equippedModules[i] != null) _equippedModules[i].TickWeapon(false, transform.forward, transform.position, 0f);
                }
            }
        }

        private void OnDestroy() { _runtimeFallbackFireLeft?.Dispose(); _runtimeFallbackFireRight?.Dispose(); }

        private void Update()
        {
            if (Time.timeScale <= 0f || _equippedModules == null || _equippedModules.Length == 0)
            {
                IsFiring = false;
                IsLeftChannelFiring = false;
                IsRightChannelFiring = false;
                return;
            }

            bool isLeftTriggerHeld = !PlayerControlGate.IsFireSuppressed && !HubSceneRules.IsMainHubScene(gameObject.scene.name) && IsFireLeftPressed();
            bool isRightTriggerHeld = !PlayerControlGate.IsFireSuppressed && !HubSceneRules.IsMainHubScene(gameObject.scene.name) && IsFireRightPressed();
            Vector3 aimDir = (_aimProvider != null && _aimProvider.HasValidAim)
                ? _aimProvider.AimDirection
                : (aimReference != null ? aimReference.forward : transform.forward);
            Vector3 aimWorldPoint = (_aimProvider != null && _aimProvider.HasValidAim)
                ? _aimProvider.AimWorldPoint
                : transform.position + aimDir * 8f;
            float dt = Time.deltaTime;
            bool leftFiring = false;
            bool rightFiring = false;

            for (int i = 0; i < _equippedModules.Length; i++)
            {
                WeaponModuleBase module = _equippedModules[i];
                if (module != null)
                {
                    SocketFireChannel channel = GetSocketFireChannel(i);
                    bool activeFire = channel == SocketFireChannel.Left ? isLeftTriggerHeld : (channel == SocketFireChannel.Right && isRightTriggerHeld);
                    if (activeFire)
                    {
                        if (channel == SocketFireChannel.Left) leftFiring = true;
                        else if (channel == SocketFireChannel.Right) rightFiring = true;
                    }
                    module.TickWeapon(channel == SocketFireChannel.Passive || activeFire, aimDir, aimWorldPoint, dt);
                }
            }

            IsLeftChannelFiring = leftFiring;
            IsRightChannelFiring = rightFiring;
            IsFiring = leftFiring || rightFiring;
        }

        public static ChassisSocketType ResolveSocketType(string socketTransformName, int socketIndex)
        {
            return ChassisSocketRules.ResolveSocketType(socketTransformName, socketIndex);
        }

        public static SocketFireChannel ResolveSocketFireChannel(string socketTransformName, int socketIndex)
        {
            return ChassisSocketRules.ResolveSocketFireChannel(socketTransformName, socketIndex);
        }

        public ChassisSocketType GetSocketType(int socketIndex)
        {
            Transform socket = GetSocketTransform(socketIndex);
            return ResolveSocketType(socket != null ? socket.name : null, socketIndex);
        }

        public SocketFireChannel GetSocketFireChannel(int socketIndex)
        {
            Transform socket = GetSocketTransform(socketIndex);
            return ResolveSocketFireChannel(socket != null ? socket.name : null, socketIndex);
        }

        public bool CanEquipInSocket(int socketIndex, ModuleDefinition definition)
        {
            if (definition == null || GetSocketTransform(socketIndex) == null)
            {
                return false;
            }

            return definition.CanEquipInSocket(GetSocketType(socketIndex));
        }

        public ModuleDefinition GetEquippedDefinition(int socketIndex)
        {
            WeaponModuleBase mod = GetEquippedModule(socketIndex);
            return mod != null ? mod.Definition : null;
        }

        public WeaponModuleBase GetEquippedModule(int socketIndex)
        {
            if (_equippedModules == null || socketIndex < 0 || socketIndex >= _equippedModules.Length) return null;
            return _equippedModules[socketIndex];
        }

        public bool SetSocketTransformOverride(ChassisSocketType socketType, Transform newSocket)
        {
            if (newSocket == null || _socketTransforms == null) return false;
            for (int i = 0; i < _socketTransforms.Length; i++)
            {
                if (GetSocketType(i) != socketType) continue;
                _socketTransforms[i] = newSocket;
                if (_equippedModules != null && i < _equippedModules.Length && _equippedModules[i] != null)
                {
                    Transform modTf = _equippedModules[i].transform;
                    modTf.SetParent(newSocket, false);
                    modTf.localPosition = Vector3.zero;
                    modTf.localRotation = Quaternion.identity;
                }
                return true;
            }
            return false;
        }

        public string GetSocketDisplayName(int socketIndex)
        {
            Transform socket = GetSocketTransform(socketIndex);
            return socket != null
                ? ChassisSocketRules.GetDisplayName(socket.name, socketIndex)
                : $"Socket {socketIndex + 1}";
        }

        public bool TryEquipModule(ModuleDefinition definition)
        {
            int socketIndex = FindFirstFreeSocketIndex(definition);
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

            if (!CanEquipInSocket(socketIndex, definition))
            {
                return false;
            }

            Transform socketTransform = GetSocketTransform(socketIndex);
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
            RecalculateStats();

            if (equipAudioSource != null && socketEquipClip != null)
            {
                equipAudioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                equipAudioSource.PlayOneShot(socketEquipClip, equipVolume);
            }

            ModuleEquipped?.Invoke(socketIndex, definition);
            return true;
        }

        public int FindFirstFreeSocketIndex(ModuleDefinition definition = null)
        {
            if (_equippedModules == null)
            {
                return -1;
            }

            for (int i = 0; i < _equippedModules.Length; i++)
            {
                if (_equippedModules[i] != null)
                {
                    continue;
                }

                if (definition == null || CanEquipInSocket(i, definition))
                {
                    return i;
                }
            }

            return -1;
        }

        private Transform GetSocketTransform(int socketIndex)
        {
            Transform[] activeSockets = _socketTransforms ?? weaponSocketTransforms;
            if (activeSockets == null || socketIndex < 0 || socketIndex >= activeSockets.Length)
            {
                return null;
            }

            return activeSockets[socketIndex];
        }

        private void InitializeSocketTransforms()
        {
            Transform socketParent = aimReference != null ? aimReference : transform;
            var resolved = new System.Collections.Generic.List<Transform>(4);

            bool hasBack = false;
            bool hasFeet = false;

            if (weaponSocketTransforms != null)
            {
                for (int i = 0; i < weaponSocketTransforms.Length; i++)
                {
                    Transform socket = weaponSocketTransforms[i];
                    if (socket == null)
                    {
                        continue;
                    }

                    resolved.Add(socket);
                    ChassisSocketType type = ResolveSocketType(socket.name, i);
                    if (type == ChassisSocketType.Back) hasBack = true;
                    if (type == ChassisSocketType.Feet) hasFeet = true;
                }
            }

            if (!hasBack)
            {
                if (backSocketTransform == null)
                {
                    backSocketTransform = EnsureChildSocket(socketParent, "ModuleSocket_Back", backSocketLocalOffset);
                }

                resolved.Add(backSocketTransform);
            }

            if (!hasFeet)
            {
                if (feetSocketTransform == null)
                {
                    feetSocketTransform = EnsureChildSocket(socketParent, "ModuleSocket_Feet", feetSocketLocalOffset);
                }

                resolved.Add(feetSocketTransform);
            }

            _socketTransforms = resolved.ToArray();
        }

        private static Transform EnsureChildSocket(Transform parent, string socketName, Vector3 localOffset)
        {
            Transform existing = parent.Find(socketName);
            if (existing != null)
            {
                return existing;
            }

            GameObject socketObject = new GameObject(socketName);
            Transform socketTransform = socketObject.transform;
            socketTransform.SetParent(parent, false);
            socketTransform.localPosition = localOffset;
            socketTransform.localRotation = Quaternion.identity;
            return socketTransform;
        }

        private void RecalculateStats()
        {
            float sum = 0f, speedMult = 1f, dashCdMult = 1f, dashDurMult = 1f;
            int weaponCount = 0;
            if (_equippedModules != null)
            {
                for (int i = 0; i < _equippedModules.Length; i++)
                {
                    if (_equippedModules[i] == null) continue;
                    if (GetSocketFireChannel(i) != SocketFireChannel.Passive) weaponCount++;
                    ModuleDefinition def = _equippedModules[i].Definition;
                    if (def == null) continue;
                    sum += Mathf.Max(0f, def.mass);
                    speedMult *= Mathf.Max(0.1f, def.moveSpeedMultiplier);
                    dashCdMult *= Mathf.Max(0.1f, def.dashCooldownMultiplier);
                    dashDurMult *= Mathf.Max(0.1f, def.dashDurationMultiplier);
                }
            }

            _equippedWeaponCount = weaponCount;
            _totalAttachedMass = sum;
            _totalMoveSpeedMultiplier = speedMult;
            _totalDashCooldownMultiplier = dashCdMult;
            _totalDashDurationMultiplier = dashDurMult;
        }

        private bool IsFireLeftPressed() =>
            (fireLeftActionReference != null && fireLeftActionReference.action != null)
                ? fireLeftActionReference.action.IsPressed()
                : (_runtimeFallbackFireLeft != null && _runtimeFallbackFireLeft.IsPressed());

        private bool IsFireRightPressed() =>
            (fireRightActionReference != null && fireRightActionReference.action != null)
                ? fireRightActionReference.action.IsPressed()
                : (_runtimeFallbackFireRight != null && _runtimeFallbackFireRight.IsPressed());

        private void EnsureFallbackFireLeftAction()
        {
            if (_runtimeFallbackFireLeft != null) return;
            _runtimeFallbackFireLeft = new InputAction("FireLeftModule", InputActionType.Button);
            _runtimeFallbackFireLeft.AddBinding("<Mouse>/leftButton");
            _runtimeFallbackFireLeft.AddBinding("<Gamepad>/leftShoulder");
        }

        private void EnsureFallbackFireRightAction()
        {
            if (_runtimeFallbackFireRight != null) return;
            _runtimeFallbackFireRight = new InputAction("FireRightModule", InputActionType.Button);
            _runtimeFallbackFireRight.AddBinding("<Mouse>/rightButton");
            _runtimeFallbackFireRight.AddBinding("<Gamepad>/rightShoulder");
        }
    }
}

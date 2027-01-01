using System;
using UnityEngine;

namespace ScrapCircuit.Circuit
{
    public enum PartHideMode
    {
        DeactivateGameObject = 0,
        DisableRenderers = 1
    }

    [Serializable]
    public struct SocketPartBinding
    {
        public ChassisSocketType socketType;
        public string defaultPartName;
        public GameObject defaultPartObject;
        public bool hideWhenEquipped;
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(ChassisSocketSystem))]
    public sealed class ModularChassisPartController : MonoBehaviour
    {
        private const int SocketTypeCount = 4;

        [Header("References")]
        [SerializeField] private ChassisSocketSystem socketSystem;
        [SerializeField] private Transform visualRoot;

        [Header("Behavior")]
        [SerializeField] private PartHideMode hideMode = PartHideMode.DisableRenderers;
        [SerializeField] private SocketPartBinding[] partBindings =
        {
            new SocketPartBinding { socketType = ChassisSocketType.LeftArm, defaultPartName = "Arm_Left", hideWhenEquipped = true },
            new SocketPartBinding { socketType = ChassisSocketType.RightArm, defaultPartName = "Arm_Right", hideWhenEquipped = true },
            new SocketPartBinding { socketType = ChassisSocketType.Back, defaultPartName = "Backpack", hideWhenEquipped = true },
            new SocketPartBinding { socketType = ChassisSocketType.Feet, defaultPartName = "Feet", hideWhenEquipped = true }
        };

        private readonly GameObject[] _resolvedObjects = new GameObject[SocketTypeCount];
        private readonly Renderer[][] _resolvedRenderers = new Renderer[SocketTypeCount][];
        private readonly bool[] _hideWhenEquipped = new bool[SocketTypeCount];
        private readonly bool[] _isVisible = { true, true, true, true };
        private readonly bool[] _hasBinding = new bool[SocketTypeCount];
        private bool _isInitialized;

        public event Action<ChassisSocketType, bool> DefaultPartVisibilityChanged;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnEnable()
        {
            InitializeIfNeeded();
            if (socketSystem != null)
            {
                socketSystem.ModuleEquipped += HandleModuleEquipped;
            }

            RefreshAllSockets();
        }

        private void Start()
        {
            RefreshAllSockets();
        }

        private void OnDisable()
        {
            if (socketSystem != null)
            {
                socketSystem.ModuleEquipped -= HandleModuleEquipped;
            }
        }

        public void ConfigureRuntime(
            ChassisSocketSystem targetSocketSystem,
            Transform targetVisualRoot,
            SocketPartBinding[] customBindings = null,
            PartHideMode mode = PartHideMode.DisableRenderers)
        {
            if (socketSystem != null && isActiveAndEnabled)
            {
                socketSystem.ModuleEquipped -= HandleModuleEquipped;
            }

            socketSystem = targetSocketSystem;
            visualRoot = targetVisualRoot;
            hideMode = mode;
            if (customBindings != null)
            {
                partBindings = customBindings;
            }

            _isInitialized = false;
            InitializeIfNeeded();

            if (socketSystem != null && isActiveAndEnabled)
            {
                socketSystem.ModuleEquipped += HandleModuleEquipped;
            }

            RefreshAllSockets();
        }

        public void RefreshAllSockets()
        {
            InitializeIfNeeded();
            if (socketSystem == null)
            {
                return;
            }

            Span<bool> shouldHide = stackalloc bool[SocketTypeCount];
            int count = socketSystem.SocketCount;
            for (int i = 0; i < count; i++)
            {
                ChassisSocketType type = socketSystem.GetSocketType(i);
                int idx = (int)type;
                if ((uint)idx >= SocketTypeCount || !_hasBinding[idx])
                {
                    continue;
                }

                ModuleDefinition def = socketSystem.GetEquippedDefinition(i);
                if (ShouldHideDefaultPart(def, _hideWhenEquipped[idx]))
                {
                    shouldHide[idx] = true;
                }
            }

            for (int idx = 0; idx < SocketTypeCount; idx++)
            {
                if (_hasBinding[idx])
                {
                    ApplyVisibility(idx, !shouldHide[idx]);
                }
            }
        }

        public void SetDefaultPartVisible(ChassisSocketType socketType, bool visible)
        {
            InitializeIfNeeded();
            int idx = (int)socketType;
            if ((uint)idx >= SocketTypeCount || !_hasBinding[idx])
            {
                return;
            }

            ApplyVisibility(idx, visible);
        }

        public bool IsDefaultPartVisible(ChassisSocketType socketType)
        {
            int idx = (int)socketType;
            return (uint)idx >= SocketTypeCount || _isVisible[idx];
        }

        public bool TryGetDefaultPart(ChassisSocketType socketType, out GameObject partObject)
        {
            InitializeIfNeeded();
            int idx = (int)socketType;
            if ((uint)idx < SocketTypeCount && _resolvedObjects[idx] != null)
            {
                partObject = _resolvedObjects[idx];
                return true;
            }

            partObject = null;
            return false;
        }

        public static string GetDefaultPartName(ChassisSocketType socketType)
        {
            switch (socketType)
            {
                case ChassisSocketType.LeftArm:
                    return "Arm_Left";
                case ChassisSocketType.RightArm:
                    return "Arm_Right";
                case ChassisSocketType.Back:
                    return "Backpack";
                case ChassisSocketType.Feet:
                    return "Feet";
                default:
                    return string.Empty;
            }
        }

        public static bool ShouldHideDefaultPart(ModuleDefinition definition, bool hideWhenEquipped)
        {
            return hideWhenEquipped && definition != null && !definition.keepDefaultSocketPartVisible;
        }

        private void HandleModuleEquipped(int socketIndex, ModuleDefinition definition)
        {
            if (socketSystem == null)
            {
                return;
            }

            ChassisSocketType socketType = socketSystem.GetSocketType(socketIndex);
            int idx = (int)socketType;
            if ((uint)idx >= SocketTypeCount || !_hasBinding[idx])
            {
                return;
            }

            bool shouldHide = ShouldHideDefaultPart(definition, _hideWhenEquipped[idx]);
            ApplyVisibility(idx, !shouldHide);
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized)
            {
                return;
            }

            _isInitialized = true;

            if (socketSystem == null)
            {
                socketSystem = GetComponent<ChassisSocketSystem>();
            }

            if (visualRoot == null)
            {
                Transform foundRoot = transform.Find("VisualRoot");
                visualRoot = foundRoot != null ? foundRoot : transform;
            }

            Array.Clear(_resolvedObjects, 0, SocketTypeCount);
            Array.Clear(_resolvedRenderers, 0, SocketTypeCount);
            Array.Clear(_hideWhenEquipped, 0, SocketTypeCount);
            Array.Clear(_hasBinding, 0, SocketTypeCount);

            if (partBindings == null)
            {
                return;
            }

            for (int i = 0; i < partBindings.Length; i++)
            {
                SocketPartBinding binding = partBindings[i];
                int idx = (int)binding.socketType;
                if ((uint)idx >= SocketTypeCount)
                {
                    continue;
                }

                string targetName = !string.IsNullOrWhiteSpace(binding.defaultPartName)
                    ? binding.defaultPartName
                    : GetDefaultPartName(binding.socketType);

                GameObject partObj = binding.defaultPartObject != null
                    ? binding.defaultPartObject
                    : FindChildRecursive(visualRoot, targetName);

                _hasBinding[idx] = true;
                _hideWhenEquipped[idx] = binding.hideWhenEquipped;
                _resolvedObjects[idx] = partObj;
                Renderer[] renderers = partObj != null
                    ? partObj.GetComponentsInChildren<Renderer>(true)
                    : Array.Empty<Renderer>();
                _resolvedRenderers[idx] = renderers;
                _isVisible[idx] = ResolveCurrentVisibility(partObj, renderers);
            }
        }

        private bool ResolveCurrentVisibility(GameObject partObj, Renderer[] renderers)
        {
            if (partObj == null)
            {
                return true;
            }

            if (hideMode == PartHideMode.DeactivateGameObject)
            {
                return partObj.activeSelf;
            }

            return renderers == null || renderers.Length == 0 || renderers[0] == null || renderers[0].enabled;
        }

        private void ApplyVisibility(int idx, bool visible)
        {
            GameObject partObj = _resolvedObjects[idx];
            if (partObj == null)
            {
                _isVisible[idx] = visible;
                return;
            }

            if (_isVisible[idx] == visible)
            {
                return;
            }

            _isVisible[idx] = visible;

            if (hideMode == PartHideMode.DeactivateGameObject)
            {
                if (partObj.activeSelf != visible)
                {
                    partObj.SetActive(visible);
                }
            }
            else
            {
                Renderer[] renderers = _resolvedRenderers[idx];
                if (renderers != null)
                {
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        if (renderers[i] != null)
                        {
                            renderers[i].enabled = visible;
                        }
                    }
                }
            }

            DefaultPartVisibilityChanged?.Invoke((ChassisSocketType)idx, visible);
        }

        private static GameObject FindChildRecursive(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName))
            {
                return null;
            }

            if (string.Equals(root.name, targetName, StringComparison.Ordinal))
            {
                return root.gameObject;
            }

            int childCount = root.childCount;
            for (int i = 0; i < childCount; i++)
            {
                GameObject found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}

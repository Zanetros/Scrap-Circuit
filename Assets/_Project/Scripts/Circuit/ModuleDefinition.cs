using UnityEngine;

namespace ScrapCircuit.Circuit
{
    public enum ModuleRangeCategory
    {
        Short = 0,
        Medium = 1,
        Long = 2
    }

    public enum ChassisSocketType
    {
        LeftArm = 0,
        RightArm = 1,
        Back = 2,
        Feet = 3
    }

    public enum ModuleSlotCategory
    {
        Arms = 0,
        Back = 1,
        Feet = 2,
        Any = 3
    }

    [CreateAssetMenu(
        fileName = "ModuleDefinition",
        menuName = "Scrap Circuit/Modules/Module Definition")]
    public sealed class ModuleDefinition : ScriptableObject
    {
        [Header("Identity & UI")]
        public string moduleId = "torch_welder";
        public string displayName = "Cutting Torch";
        public Sprite icon;

        [Header("Socket Compatibility")]
        public ModuleSlotCategory allowedSlotCategory = ModuleSlotCategory.Arms;

        [Header("Display Stats")]
        [Min(0f)]
        public float displayDamage = 25f;
        public string damageUnitLabel = "/s";
        public ModuleRangeCategory rangeCategory = ModuleRangeCategory.Short;

        [Header("Physical Stats")]
        [Min(0f)]
        public float mass = 4f;

        [Header("Passive Bonuses")]
        [Min(0.1f)]
        public float moveSpeedMultiplier = 1f;
        [Min(0.1f)]
        public float dashCooldownMultiplier = 1f;
        [Min(0.1f)]
        public float dashDurationMultiplier = 1f;

        [Header("Prefabs")]
        public WeaponModuleBase equippedPrefab;
        public ModulePickup pickupPrefab;

        [Header("Modular Body Visibility")]
        public bool keepDefaultSocketPartVisible;

        public string GetRangeDisplayName()
        {
            switch (rangeCategory)
            {
                case ModuleRangeCategory.Short:
                    return "Short";
                case ModuleRangeCategory.Medium:
                    return "Medium";
                case ModuleRangeCategory.Long:
                    return "Long";
                default:
                    return "Short";
            }
        }

        public bool CanEquipInSocket(ChassisSocketType socketType)
        {
            return IsCompatible(allowedSlotCategory, socketType);
        }

        public static bool IsCompatible(ModuleSlotCategory category, ChassisSocketType socketType)
        {
            switch (category)
            {
                case ModuleSlotCategory.Arms:
                    return socketType == ChassisSocketType.LeftArm || socketType == ChassisSocketType.RightArm;
                case ModuleSlotCategory.Back:
                    return socketType == ChassisSocketType.Back;
                case ModuleSlotCategory.Feet:
                    return socketType == ChassisSocketType.Feet;
                case ModuleSlotCategory.Any:
                    return true;
                default:
                    return false;
            }
        }
    }
}

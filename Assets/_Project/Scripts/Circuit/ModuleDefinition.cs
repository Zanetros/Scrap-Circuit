using UnityEngine;

namespace ScrapCircuit.Circuit
{
    public enum ModuleRangeCategory
    {
        Short = 0,
        Medium = 1,
        Long = 2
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

        [Header("Display Stats")]
        [Min(0f)]
        public float displayDamage = 25f;
        public string damageUnitLabel = "/s";
        public ModuleRangeCategory rangeCategory = ModuleRangeCategory.Short;

        [Header("Physical Stats")]
        [Min(0f)]
        public float mass = 4f;

        [Header("Prefabs")]
        public WeaponModuleBase equippedPrefab;
        public ModulePickup pickupPrefab;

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
    }
}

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
        public string displayName = "Maçarico de Corte";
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
                    return "Curto";
                case ModuleRangeCategory.Medium:
                    return "Médio";
                case ModuleRangeCategory.Long:
                    return "Longo";
                default:
                    return "Curto";
            }
        }
    }
}

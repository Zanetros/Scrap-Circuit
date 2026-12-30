using UnityEngine;

namespace ScrapCircuit.Core
{
    public enum CircuitBusType
    {
        None = 0,
        HighVoltage = 1,
        Hydraulic = 2,
        Workshop = 3
    }

    public readonly struct CircuitBusProfile
    {
        public readonly CircuitBusType BusType;
        public readonly string DisplayName;
        public readonly string EffectSummary;
        public readonly string OverloadSummary;
        public readonly string BossInfluenceSummary;
        public readonly Color AccentColor;
        public readonly float NormalBudgetMultiplier;
        public readonly float OverloadBudgetMultiplier;
        public readonly float NormalSpeedMultiplier;
        public readonly float OverloadSpeedMultiplier;
        public readonly float BossSpeedMultiplier;
        public readonly float BossCooldownMultiplier;
        public readonly float BossChargeDamageMultiplier;
        public readonly float BossChargeRadiusMultiplier;
        public readonly bool SpawnsHydraulicHazards;
        public readonly bool SpawnsRepairStation;
        public readonly bool DropsBonusModuleOnOverload;
        public readonly bool DropsBonusModuleOnBoss;

        public CircuitBusProfile(
            CircuitBusType busType,
            string displayName,
            string effectSummary,
            string overloadSummary,
            string bossInfluenceSummary,
            Color accentColor,
            float normalBudgetMultiplier,
            float overloadBudgetMultiplier,
            float normalSpeedMultiplier,
            float overloadSpeedMultiplier,
            float bossSpeedMultiplier,
            float bossCooldownMultiplier,
            float bossChargeDamageMultiplier,
            float bossChargeRadiusMultiplier,
            bool spawnsHydraulicHazards,
            bool spawnsRepairStation,
            bool dropsBonusModuleOnOverload,
            bool dropsBonusModuleOnBoss)
        {
            BusType = busType;
            DisplayName = displayName;
            EffectSummary = effectSummary;
            OverloadSummary = overloadSummary;
            BossInfluenceSummary = bossInfluenceSummary;
            AccentColor = accentColor;
            NormalBudgetMultiplier = normalBudgetMultiplier;
            OverloadBudgetMultiplier = overloadBudgetMultiplier;
            NormalSpeedMultiplier = normalSpeedMultiplier;
            OverloadSpeedMultiplier = overloadSpeedMultiplier;
            BossSpeedMultiplier = bossSpeedMultiplier;
            BossCooldownMultiplier = bossCooldownMultiplier;
            BossChargeDamageMultiplier = bossChargeDamageMultiplier;
            BossChargeRadiusMultiplier = bossChargeRadiusMultiplier;
            SpawnsHydraulicHazards = spawnsHydraulicHazards;
            SpawnsRepairStation = spawnsRepairStation;
            DropsBonusModuleOnOverload = dropsBonusModuleOnOverload;
            DropsBonusModuleOnBoss = dropsBonusModuleOnBoss;
        }

        public float GetBudgetMultiplier(bool isOverloaded) => isOverloaded ? OverloadBudgetMultiplier : NormalBudgetMultiplier;
        public float GetSpeedMultiplier(bool isOverloaded) => isOverloaded ? OverloadSpeedMultiplier : NormalSpeedMultiplier;
    }

    public static class CircuitBusInfo
    {
        public static readonly CircuitBusType[] Routable =
        {
            CircuitBusType.HighVoltage,
            CircuitBusType.Hydraulic,
            CircuitBusType.Workshop
        };

        private static readonly CircuitBusProfile[] Profiles =
        {
            new CircuitBusProfile(
                CircuitBusType.None,
                "Neutra",
                "Circuito neutro",
                string.Empty,
                "Circuito neutro",
                new Color(0.78f, 0.82f, 0.9f, 1f),
                1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f,
                false, false, false, false),
            new CircuitBusProfile(
                CircuitBusType.HighVoltage,
                "Alta Voltagem",
                "Inimigos acelerados · mais módulos",
                "SOBRECARGA: módulo garantido",
                "Supervisor em OVERCLOCK · dropa um módulo extra",
                new Color(0.2f, 0.85f, 1f, 1f),
                1.2f, 1.35f, 1.18f, 1.3f, 1.25f, 0.78f, 1f, 1f,
                false, false, true, true),
            new CircuitBusProfile(
                CircuitBusType.Hydraulic,
                "Hidráulica",
                "Prensas ativas · esmague os inimigos",
                "SOBRECARGA: prensas extras e mais fortes",
                "Prensas na arena · atraia o Supervisor para elas",
                new Color(1f, 0.55f, 0.12f, 1f),
                1.1f, 1.1f, 1f, 1f, 1f, 1f, 1.25f, 1.3f,
                true, false, false, false),
            new CircuitBusProfile(
                CircuitBusType.Workshop,
                "Oficina",
                "Menos inimigos · estação de reparo",
                "SOBRECARGA: reparo reforçado",
                "Estação de reparo de emergência (1 uso)",
                new Color(0.3f, 0.95f, 0.45f, 1f),
                0.8f, 0.8f, 0.94f, 0.94f, 1f, 1f, 1f, 1f,
                false, true, false, false)
        };

        public static CircuitBusProfile GetProfile(CircuitBusType bus)
        {
            int index = (int)bus;
            return (uint)index < (uint)Profiles.Length ? Profiles[index] : Profiles[0];
        }

        public static string GetDisplayName(CircuitBusType bus) => GetProfile(bus).DisplayName;
        public static string GetEffectSummary(CircuitBusType bus) => GetProfile(bus).EffectSummary;
        public static string GetOverloadSummary(CircuitBusType bus) => GetProfile(bus).OverloadSummary;
        public static string GetBossInfluenceSummary(CircuitBusType dominantBus) => GetProfile(dominantBus).BossInfluenceSummary;
        public static Color GetColor(CircuitBusType bus) => GetProfile(bus).AccentColor;
    }
}

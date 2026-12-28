namespace ScrapCircuit.Core
{
    public interface IDashModifierProvider
    {
        float DashCooldownMultiplier { get; }
        float DashDurationMultiplier { get; }
    }
}

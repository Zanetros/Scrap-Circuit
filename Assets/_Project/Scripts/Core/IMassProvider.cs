namespace ScrapCircuit.Core
{
    /// <summary>
    /// Provides additional attached mass (e.g. from modular chassis parts)
    /// without coupling movement directly to the chassis graph assembly.
    /// </summary>
    public interface IMassProvider
    {
        float AdditionalMass { get; }
    }
}

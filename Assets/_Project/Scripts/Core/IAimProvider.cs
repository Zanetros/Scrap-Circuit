using UnityEngine;

namespace ScrapCircuit.Core
{
    /// <summary>
    /// Exposes planar aim direction and world aim point so modular weapons
    /// can converge shots toward the cursor without coupling Circuit to Character.
    /// </summary>
    public interface IAimProvider
    {
        Vector3 AimDirection { get; }
        Vector3 AimWorldPoint { get; }
        bool HasValidAim { get; }
    }
}

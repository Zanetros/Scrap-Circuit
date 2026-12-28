using UnityEngine;

namespace ScrapCircuit.Core
{
    public interface IAimProvider
    {
        Vector3 AimDirection { get; }
        Vector3 AimWorldPoint { get; }
        bool HasValidAim { get; }
    }
}

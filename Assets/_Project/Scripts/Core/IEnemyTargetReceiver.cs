using UnityEngine;

namespace ScrapCircuit.Core
{
    public interface IEnemyTargetReceiver
    {
        void SetTarget(Transform newTarget);
    }
}

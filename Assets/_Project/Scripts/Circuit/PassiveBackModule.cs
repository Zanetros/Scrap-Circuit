using UnityEngine;

namespace ScrapCircuit.Circuit
{
    [DisallowMultipleComponent]
    public sealed class PassiveBackModule : WeaponModuleBase
    {
        public override void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime)
        {
        }
    }
}

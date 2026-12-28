using UnityEngine;

namespace ScrapCircuit.Circuit
{
    [DisallowMultipleComponent]
    public sealed class PassiveFeetModule : WeaponModuleBase
    {
        public override void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime)
        {
        }
    }
}

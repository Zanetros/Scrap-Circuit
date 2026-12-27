using UnityEngine;

namespace ScrapCircuit.Circuit
{
    /// <summary>
    /// Base class for all modular weapons attachable to chassis sockets.
    /// Each equipped module operates independently so stacking multiple modules
    /// (including duplicates) naturally combines their effects and damage.
    /// </summary>
    public abstract class WeaponModuleBase : MonoBehaviour
    {
        protected Transform OwnerRoot { get; private set; }
        protected LayerMask HitMask { get; private set; }
        public ModuleDefinition Definition { get; private set; }

        public virtual void Initialize(ModuleDefinition definition, Transform ownerRoot, LayerMask hitMask)
        {
            Definition = definition;
            OwnerRoot = ownerRoot;
            HitMask = hitMask;
        }

        public abstract void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime);

        public virtual void OnDetached()
        {
        }
    }
}

using UnityEngine;

namespace ScrapCircuit.Circuit
{
    public abstract class WeaponModuleBase : MonoBehaviour
    {
        protected Transform OwnerRoot { get; private set; }
        protected LayerMask HitMask { get; private set; }
        public ModuleDefinition Definition { get; private set; }
        public bool IsAimPoseReady { get; private set; } = true;
        public virtual bool HasReadyCarryStance => false;

        public virtual void Initialize(ModuleDefinition definition, Transform ownerRoot, LayerMask hitMask)
        {
            Definition = definition;
            OwnerRoot = ownerRoot;
            HitMask = hitMask;
            IsAimPoseReady = true;
        }

        public void SetAimPoseReady(bool ready)
        {
            IsAimPoseReady = ready;
        }

        public abstract void TickWeapon(bool isTriggerHeld, Vector3 aimDirection, Vector3 aimWorldPoint, float deltaTime);

        public virtual void OnDetached()
        {
        }
    }
}

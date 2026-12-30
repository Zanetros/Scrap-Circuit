using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ScrapCircuit.Enemies
{
    public enum EnemyCrowdRole
    {
        Boss = 0,
        CloseRange = 1,
        MidRange = 2,
        Artillery = 3,
        MeleeChaser = 4
    }

    public static class EnemyCrowdCoordinator
    {
        private sealed class Member
        {
            public Transform Transform;
            public EnemyCrowdRole Role;
            public int InstanceId;
            public float PersonalSpace;
        }

        private static readonly List<Member> Members = new List<Member>();

        public static int ActiveCount => Members.Count;

        public static void ClearAll()
        {
            Members.Clear();
        }

        public static int Register(Transform self, EnemyCrowdRole role, float personalSpace = 1.6f)
        {
            if (self == null)
            {
                return 50;
            }

            PruneDestroyed();

            int id = self.GetInstanceID();
            for (int i = 0; i < Members.Count; i++)
            {
                if (Members[i].InstanceId == id)
                {
                    Members[i].Role = role;
                    Members[i].PersonalSpace = Mathf.Max(0.5f, personalSpace);
                    return ComputeAvoidancePriority(role, i);
                }
            }

            var member = new Member
            {
                Transform = self,
                Role = role,
                InstanceId = id,
                PersonalSpace = Mathf.Max(0.5f, personalSpace)
            };
            Members.Add(member);
            return ComputeAvoidancePriority(role, Members.Count - 1);
        }

        public static void Unregister(Transform self)
        {
            if (self == null)
            {
                return;
            }

            int id = self.GetInstanceID();
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                if (Members[i].InstanceId == id || Members[i].Transform == null)
                {
                    Members.RemoveAt(i);
                }
            }
        }

        public static int ComputeAvoidancePriority(EnemyCrowdRole role, int memberSlotIndex)
        {
            int basePriority;
            int spread;
            switch (role)
            {
                case EnemyCrowdRole.Boss:
                    basePriority = 20;
                    spread = 5;
                    break;
                case EnemyCrowdRole.CloseRange:
                    basePriority = 36;
                    spread = 16;
                    break;
                case EnemyCrowdRole.MidRange:
                    basePriority = 54;
                    spread = 14;
                    break;
                case EnemyCrowdRole.Artillery:
                    basePriority = 68;
                    spread = 12;
                    break;
                default:
                    basePriority = 78;
                    spread = 18;
                    break;
            }

            int offset = memberSlotIndex >= 0 ? (memberSlotIndex * 3) % spread : 0;
            return Mathf.Clamp(basePriority + offset, 1, 99);
        }

        public static Vector3 ComputeFlankDestination(
            Transform self,
            Vector3 targetPosition,
            EnemyCrowdRole role,
            float ringRadius,
            float separationRadius,
            float separationWeight,
            int navAreaMask)
        {
            if (self == null)
            {
                return targetPosition;
            }

            GetRoleSlot(self, role, out int slotIndex, out int roleCount);
            Vector3 desired = ComputeRingSlotPosition(
                self.position,
                targetPosition,
                slotIndex,
                roleCount,
                ringRadius);

            Vector3 separation = ComputeSeparationVector(self, separationRadius) * separationWeight;
            desired += separation;

            if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 3.0f, navAreaMask))
            {
                return hit.position;
            }

            if (NavMesh.SamplePosition(targetPosition, out NavMeshHit fallbackHit, 2.5f, navAreaMask))
            {
                return fallbackHit.position;
            }

            return targetPosition;
        }

        public static Vector3 ComputeRingSlotPosition(
            Vector3 selfPosition,
            Vector3 targetPosition,
            int slotIndex,
            int slotCount,
            float ringRadius)
        {
            if (ringRadius <= 0.05f || slotCount <= 1)
            {
                Vector3 toSelf = selfPosition - targetPosition;
                toSelf.y = 0f;
                Vector3 dir = toSelf.sqrMagnitude > 0.001f ? toSelf.normalized : Vector3.forward;
                return targetPosition + dir * Mathf.Max(0f, ringRadius);
            }

            float angleStep = (Mathf.PI * 2f) / slotCount;
            float angle = slotIndex * angleStep;
            var offset = new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius);
            return targetPosition + offset;
        }

        public static Vector3 ComputeSeparationVector(Transform self, float separationRadius)
        {
            if (self == null || separationRadius <= 0.01f)
            {
                return Vector3.zero;
            }

            Vector3 selfPos = self.position;
            int selfId = self.GetInstanceID();
            Vector3 push = Vector3.zero;
            int neighbors = 0;

            for (int i = Members.Count - 1; i >= 0; i--)
            {
                Member other = Members[i];
                if (other.Transform == null)
                {
                    Members.RemoveAt(i);
                    continue;
                }

                if (other.InstanceId == selfId || !other.Transform.gameObject.activeInHierarchy)
                {
                    continue;
                }

                float combinedRadius = Mathf.Max(separationRadius, other.PersonalSpace);
                Vector3 delta = selfPos - other.Transform.position;
                delta.y = 0f;
                float sqrDist = delta.sqrMagnitude;
                if (sqrDist >= combinedRadius * combinedRadius)
                {
                    continue;
                }

                float dist = Mathf.Sqrt(sqrDist);
                Vector3 dir = dist > 0.001f
                    ? delta / dist
                    : DeterministicFallbackDir(selfId, other.InstanceId);

                float strength = (combinedRadius - dist) / combinedRadius;
                push += dir * strength;
                neighbors++;
            }

            if (neighbors > 1)
            {
                push /= neighbors;
            }

            return Vector3.ClampMagnitude(push, 1.5f);
        }

        public static void ApplySoftSeparationMove(
            NavMeshAgent agent,
            Transform self,
            float separationRadius,
            float pushSpeed,
            float dt)
        {
            if (agent == null || !agent.isOnNavMesh || self == null || dt <= 0f)
            {
                return;
            }

            Vector3 sep = ComputeSeparationVector(self, separationRadius);
            if (sep.sqrMagnitude > 0.0025f)
            {
                agent.Move(sep * (pushSpeed * dt));
            }
        }

        public static bool NeedsLateralReposition(
            Transform self,
            Vector3 targetPosition,
            float crowdRadius,
            out Vector3 strafeDestination,
            float strafeDistance,
            int navAreaMask)
        {
            strafeDestination = self != null ? self.position : targetPosition;
            if (self == null)
            {
                return false;
            }

            Vector3 selfPos = self.position;
            Vector3 toTarget = targetPosition - selfPos;
            toTarget.y = 0f;
            float targetDist = toTarget.magnitude;
            if (targetDist < 0.25f)
            {
                return false;
            }

            Vector3 forward = toTarget / targetDist;
            int selfId = self.GetInstanceID();
            bool crowdedOrBlocked = false;

            for (int i = Members.Count - 1; i >= 0; i--)
            {
                Member other = Members[i];
                if (other.Transform == null)
                {
                    Members.RemoveAt(i);
                    continue;
                }

                if (other.InstanceId == selfId || !other.Transform.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Vector3 toAlly = other.Transform.position - selfPos;
                toAlly.y = 0f;
                float allyDist = toAlly.magnitude;
                if (allyDist <= crowdRadius)
                {
                    crowdedOrBlocked = true;
                    break;
                }

                if (allyDist < targetDist - 0.5f)
                {
                    float along = Vector3.Dot(toAlly, forward);
                    if (along > 0.35f)
                    {
                        float lateral = (toAlly - forward * along).magnitude;
                        if (lateral < 1.15f)
                        {
                            crowdedOrBlocked = true;
                            break;
                        }
                    }
                }
            }

            if (!crowdedOrBlocked)
            {
                return false;
            }

            float sign = (selfId & 1) == 0 ? 1f : -1f;
            Vector3 right = new Vector3(-forward.z, 0f, forward.x) * sign;
            Vector3 sep = ComputeSeparationVector(self, crowdRadius * 1.15f);
            Vector3 candidate = selfPos + (right + sep * 0.75f).normalized * strafeDistance;

            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, navAreaMask))
            {
                strafeDestination = hit.position;
                return true;
            }

            Vector3 opposite = selfPos - right * strafeDistance;
            if (NavMesh.SamplePosition(opposite, out NavMeshHit altHit, 2.5f, navAreaMask))
            {
                strafeDestination = altHit.position;
                return true;
            }

            return false;
        }

        private static void GetRoleSlot(Transform self, EnemyCrowdRole role, out int slotIndex, out int roleCount)
        {
            int selfId = self.GetInstanceID();
            slotIndex = 0;
            roleCount = 0;

            for (int i = Members.Count - 1; i >= 0; i--)
            {
                Member m = Members[i];
                if (m.Transform == null)
                {
                    Members.RemoveAt(i);
                    continue;
                }

                if (m.Role != role || !m.Transform.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (m.InstanceId == selfId)
                {
                    slotIndex = roleCount;
                }

                roleCount++;
            }

            if (roleCount == 0)
            {
                roleCount = 1;
                slotIndex = 0;
            }
        }

        private static void PruneDestroyed()
        {
            for (int i = Members.Count - 1; i >= 0; i--)
            {
                if (Members[i].Transform == null)
                {
                    Members.RemoveAt(i);
                }
            }
        }

        private static Vector3 DeterministicFallbackDir(int idA, int idB)
        {
            float angle = ((idA ^ idB) & 31) * (Mathf.PI * 2f / 32f);
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
    }
}

using UnityEngine;

namespace ScrapCircuit.Enemies
{
    public static class EnemyTargetingUtility
    {
        private static readonly RaycastHit[] SharedLosBuffer = new RaycastHit[16];

        public static void FaceDirection(Transform self, Vector3 planarDir, float turnSpeed, float dt)
        {
            if (self == null)
            {
                return;
            }

            planarDir.y = 0f;
            if (planarDir.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Quaternion targetRot = Quaternion.LookRotation(planarDir.normalized, Vector3.up);
            self.rotation = Quaternion.Slerp(self.rotation, targetRot, 1f - Mathf.Exp(-turnSpeed * dt));
        }

        public static bool HasLineOfSight(Transform self, Transform target, float height, LayerMask lineOfSightMask)
        {
            if (self == null || target == null)
            {
                return false;
            }

            Vector3 origin = self.position + Vector3.up * height;
            Vector3 destination = target.position + Vector3.up * height;
            Vector3 delta = destination - origin;
            float dist = delta.magnitude;
            if (dist <= 0.05f)
            {
                return true;
            }

            int rayHits = Physics.RaycastNonAlloc(
                origin,
                delta / dist,
                SharedLosBuffer,
                dist,
                lineOfSightMask,
                QueryTriggerInteraction.Ignore);

            float nearestObstacle = float.MaxValue;
            float targetHitDist = dist;

            for (int i = 0; i < rayHits; i++)
            {
                Transform hitTf = SharedLosBuffer[i].transform;
                if (hitTf == self || hitTf.IsChildOf(self))
                {
                    continue;
                }

                if (hitTf == target || hitTf.IsChildOf(target))
                {
                    if (SharedLosBuffer[i].distance < targetHitDist)
                    {
                        targetHitDist = SharedLosBuffer[i].distance;
                    }
                    continue;
                }

                if (SharedLosBuffer[i].distance < nearestObstacle)
                {
                    nearestObstacle = SharedLosBuffer[i].distance;
                }
            }

            return nearestObstacle > targetHitDist;
        }
    }
}

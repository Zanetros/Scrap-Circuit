using UnityEngine;

namespace ScrapCircuit.Editor
{
    internal static class PlayerRoboticIdleCurves
    {
        public const float LoopDuration = 5.0f;

        public static float EvaluateRootHeightDelta(float t)
        {
            return 0f;
        }

        public static float EvaluateMuscleDelta(string prop, float t)
        {
            float headRight = EvaluateMotorizedPulse(t, 0.55f, 2.15f, 0.28f, 0.30f);
            float headLeft = EvaluateMotorizedPulse(t, 2.75f, 4.35f, 0.28f, 0.30f);
            float turretScan = headRight - headLeft;
            float rightArmPulse = EvaluateMotorizedPulse(t, 1.05f, 1.75f, 0.24f, 0.24f);
            float leftArmPulse = EvaluateMotorizedPulse(t, 3.25f, 3.95f, 0.24f, 0.24f);

            switch (prop)
            {
                case "Spine Twist Left-Right":
                    return 0.035f * turretScan;

                case "Head Turn Left-Right":
                    return 0.20f * turretScan;

                case "Neck Turn Left-Right":
                    return 0.07f * turretScan;

                case "Head Tilt Left-Right":
                    return -0.025f * turretScan;

                case "Right Forearm Stretch":
                    return -0.065f * rightArmPulse;

                case "Right Arm Front-Back":
                    return 0.045f * rightArmPulse;

                case "Right Arm Twist In-Out":
                    return 0.040f * rightArmPulse;

                case "Right Hand Down-Up":
                    return 0.055f * rightArmPulse;

                case "Left Forearm Stretch":
                    return -0.065f * leftArmPulse;

                case "Left Arm Front-Back":
                    return 0.045f * leftArmPulse;

                case "Left Arm Twist In-Out":
                    return 0.040f * leftArmPulse;

                case "Left Hand Down-Up":
                    return 0.055f * leftArmPulse;

                default:
                    return 0f;
            }
        }

        public static bool IsRoboticAnimatedMuscle(string prop)
        {
            switch (prop)
            {
                case "Spine Twist Left-Right":
                case "Head Turn Left-Right":
                case "Neck Turn Left-Right":
                case "Head Tilt Left-Right":
                case "Right Forearm Stretch":
                case "Right Arm Front-Back":
                case "Right Arm Twist In-Out":
                case "Right Hand Down-Up":
                case "Left Forearm Stretch":
                case "Left Arm Front-Back":
                case "Left Arm Twist In-Out":
                case "Left Hand Down-Up":
                    return true;
                default:
                    return false;
            }
        }

        public static float EvaluateMotorizedPulse(
            float t,
            float startTime,
            float endTime,
            float rampInDuration,
            float rampOutDuration)
        {
            if (t <= startTime || t >= endTime)
            {
                return 0f;
            }

            float holdStart = startTime + rampInDuration;
            float holdEnd = endTime - rampOutDuration;

            if (t < holdStart)
            {
                float u = (t - startTime) / rampInDuration;
                return EvaluateTrapezoidalServoRamp(u);
            }

            if (t <= holdEnd)
            {
                return 1f;
            }

            float outU = (t - holdEnd) / rampOutDuration;
            return 1f - EvaluateTrapezoidalServoRamp(outU);
        }

        private static float EvaluateTrapezoidalServoRamp(float u)
        {
            float clamped = Mathf.Clamp01(u);
            const float accel = 0.18f;
            const float cruiseVelocity = 1f / (1f - accel);

            if (clamped < accel)
            {
                return 0.5f * cruiseVelocity * (clamped * clamped) / accel;
            }

            if (clamped <= 1f - accel)
            {
                return 0.5f * cruiseVelocity * accel + cruiseVelocity * (clamped - accel);
            }

            float rem = 1f - clamped;
            return 1f - 0.5f * cruiseVelocity * (rem * rem) / accel;
        }
    }
}

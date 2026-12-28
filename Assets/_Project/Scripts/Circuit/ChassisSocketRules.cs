using System;

namespace ScrapCircuit.Circuit
{
    public enum SocketFireChannel
    {
        Left = 0,
        Right = 1,
        Passive = 2
    }

    public static class ChassisSocketRules
    {
        public static ChassisSocketType ResolveSocketType(string socketTransformName, int socketIndex)
        {
            if (!string.IsNullOrWhiteSpace(socketTransformName))
            {
                if (socketTransformName.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ChassisSocketType.Back;
                }

                if (socketTransformName.IndexOf("Feet", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    socketTransformName.IndexOf("Foot", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    socketTransformName.IndexOf("Leg", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ChassisSocketType.Feet;
                }

                if (socketTransformName.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ChassisSocketType.LeftArm;
                }

                if (socketTransformName.IndexOf("Right", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return ChassisSocketType.RightArm;
                }
            }

            switch (socketIndex)
            {
                case 0:
                    return ChassisSocketType.LeftArm;
                case 1:
                    return ChassisSocketType.RightArm;
                case 2:
                    return ChassisSocketType.Back;
                case 3:
                    return ChassisSocketType.Feet;
                default:
                    return socketIndex % 2 == 0 ? ChassisSocketType.LeftArm : ChassisSocketType.RightArm;
            }
        }

        public static SocketFireChannel ResolveSocketFireChannel(string socketTransformName, int socketIndex)
        {
            switch (ResolveSocketType(socketTransformName, socketIndex))
            {
                case ChassisSocketType.LeftArm:
                    return SocketFireChannel.Left;
                case ChassisSocketType.RightArm:
                    return SocketFireChannel.Right;
                default:
                    return SocketFireChannel.Passive;
            }
        }

        public static string GetDisplayName(string socketTransformName, int socketIndex)
        {
            switch (ResolveSocketType(socketTransformName, socketIndex))
            {
                case ChassisSocketType.LeftArm:
                    return "Left Socket";
                case ChassisSocketType.RightArm:
                    return "Right Socket";
                case ChassisSocketType.Back:
                    return "Back Socket";
                case ChassisSocketType.Feet:
                    return "Feet Socket";
                default:
                    return !string.IsNullOrWhiteSpace(socketTransformName)
                        ? socketTransformName
                        : $"Socket {socketIndex + 1}";
            }
        }
    }
}

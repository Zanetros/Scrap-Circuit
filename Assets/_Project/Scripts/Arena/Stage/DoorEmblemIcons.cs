using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public enum DoorEmblemKind
    {
        Locked = 0,
        HighVoltage = 1,
        Hydraulic = 2,
        Workshop = 3,
        Boss = 4
    }

    internal static class DoorEmblemIcons
    {
        private const int Size = 64;
        private static readonly Dictionary<DoorEmblemKind, Sprite> Cache = new Dictionary<DoorEmblemKind, Sprite>();

        public static DoorEmblemKind FromBus(CircuitBusType busType)
        {
            switch (busType)
            {
                case CircuitBusType.HighVoltage: return DoorEmblemKind.HighVoltage;
                case CircuitBusType.Hydraulic: return DoorEmblemKind.Hydraulic;
                case CircuitBusType.Workshop: return DoorEmblemKind.Workshop;
                default: return DoorEmblemKind.Locked;
            }
        }

        public static Sprite GetSprite(DoorEmblemKind kind)
        {
            if (Cache.TryGetValue(kind, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Sprite created = BuildSprite(kind);
            Cache[kind] = created;
            return created;
        }

        private static Sprite BuildSprite(DoorEmblemKind kind)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color32[Size * Size];
            Color32 white = new Color32(255, 255, 255, 255);
            Color32 clear = new Color32(0, 0, 0, 0);

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / Size;
                    float v = (y + 0.5f) / Size;
                    bool filled = EvaluatePixel(kind, u, v);
                    pixels[y * Size + x] = filled ? white : clear;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        }

        private static bool EvaluatePixel(DoorEmblemKind kind, float u, float v)
        {
            switch (kind)
            {
                case DoorEmblemKind.Locked: return EvaluatePadlock(u, v);
                case DoorEmblemKind.HighVoltage: return EvaluateLightning(u, v);
                case DoorEmblemKind.Hydraulic: return EvaluateHydraulicPress(u, v);
                case DoorEmblemKind.Workshop: return EvaluateWorkshopCross(u, v);
                case DoorEmblemKind.Boss: return EvaluateBossCrown(u, v);
                default: return false;
            }
        }

        private static bool EvaluatePadlock(float u, float v)
        {
            bool body = u >= 0.22f && u <= 0.78f && v >= 0.14f && v <= 0.56f;
            if (body)
            {
                float dx = u - 0.5f;
                float dy = v - 0.39f;
                bool keyholeTop = dx * dx + dy * dy <= 0.065f * 0.065f;
                bool keyholeStem = Mathf.Abs(dx) <= 0.035f && v >= 0.23f && v <= 0.39f;
                return !(keyholeTop || keyholeStem);
            }

            float sx = u - 0.5f;
            float sy = v - 0.56f;
            if (v >= 0.56f)
            {
                float dist = Mathf.Sqrt(sx * sx + sy * sy);
                return dist >= 0.14f && dist <= 0.24f;
            }

            return false;
        }

        private static bool EvaluateLightning(float u, float v)
        {
            if (v >= 0.46f && v <= 0.9f)
            {
                float t = (v - 0.46f) / 0.44f;
                float left = Mathf.Lerp(0.24f, 0.48f, t);
                float right = Mathf.Lerp(0.56f, 0.72f, t);
                return u >= left && u <= right;
            }

            if (v >= 0.1f && v < 0.46f)
            {
                float t = (v - 0.1f) / 0.36f;
                float left = Mathf.Lerp(0.32f, 0.46f, t);
                float right = Mathf.Lerp(0.44f, 0.76f, t);
                return u >= left && u <= right;
            }

            return false;
        }

        private static bool EvaluateHydraulicPress(float u, float v)
        {
            bool piston = Mathf.Abs(u - 0.5f) <= 0.09f && v >= 0.62f && v <= 0.9f;
            bool pressHead = u >= 0.18f && u <= 0.82f && v >= 0.46f && v <= 0.64f;
            bool anvilBase = u >= 0.16f && u <= 0.84f && v >= 0.12f && v <= 0.26f;

            bool arrow = false;
            if (v >= 0.30f && v <= 0.43f)
            {
                float halfW = Mathf.Lerp(0.02f, 0.16f, (v - 0.30f) / 0.13f);
                arrow = Mathf.Abs(u - 0.5f) <= halfW;
            }

            return piston || pressHead || anvilBase || arrow;
        }

        private static bool EvaluateWorkshopCross(float u, float v)
        {
            float dx = u - 0.5f;
            float dy = v - 0.5f;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            bool ring = dist >= 0.35f && dist <= 0.44f;
            bool verticalBar = Mathf.Abs(dx) <= 0.095f && Mathf.Abs(dy) <= 0.25f;
            bool horizontalBar = Mathf.Abs(dy) <= 0.095f && Mathf.Abs(dx) <= 0.25f;
            return ring || verticalBar || horizontalBar;
        }

        private static bool EvaluateBossCrown(float u, float v)
        {
            bool baseBand = u >= 0.16f && u <= 0.84f && v >= 0.18f && v <= 0.34f;
            if (baseBand)
            {
                return true;
            }

            if (v > 0.34f && v <= 0.78f)
            {
                float t = (v - 0.34f) / 0.44f;
                bool centerSpike = Mathf.Abs(u - 0.5f) <= Mathf.Lerp(0.16f, 0.02f, t);
                bool leftSpike = v <= 0.70f && Mathf.Abs(u - Mathf.Lerp(0.24f, 0.18f, t)) <= Mathf.Lerp(0.11f, 0.02f, t / 0.82f);
                bool rightSpike = v <= 0.70f && Mathf.Abs(u - Mathf.Lerp(0.76f, 0.82f, t)) <= Mathf.Lerp(0.11f, 0.02f, t / 0.82f);
                return centerSpike || leftSpike || rightSpike;
            }

            return false;
        }
    }
}

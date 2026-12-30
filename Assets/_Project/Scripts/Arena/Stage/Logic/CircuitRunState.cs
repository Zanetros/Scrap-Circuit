using System.Collections.Generic;
using ScrapCircuit.Core;
using UnityEngine;

namespace ScrapCircuit.Arena
{
    public sealed class CircuitRunState
    {
        public const int OverloadThreshold = 2;

        private readonly List<CircuitBusType> _routedHistory = new List<CircuitBusType>();

        public CircuitRunState(int normalRoomCount, int runSeed)
        {
            NormalRoomCount = Mathf.Max(1, normalRoomCount);
            RunSeed = runSeed;
            CurrentRoomIndex = 0;
            CurrentBus = CircuitBusType.None;
        }

        public int NormalRoomCount { get; }
        public int RunSeed { get; }
        public int CurrentRoomIndex { get; private set; }
        public CircuitBusType CurrentBus { get; private set; }
        public IReadOnlyList<CircuitBusType> RoutedHistory => _routedHistory;
        public bool IsBossRoom => CurrentRoomIndex >= NormalRoomCount;
        public bool IsFinalNormalRoom => CurrentRoomIndex == NormalRoomCount - 1;
        public bool IsOverloaded => OverloadStreak >= OverloadThreshold;

        public int OverloadStreak
        {
            get
            {
                if (CurrentBus == CircuitBusType.None || IsBossRoom)
                {
                    return 0;
                }

                int streak = 0;
                for (int i = _routedHistory.Count - 1; i >= 0 && _routedHistory[i] == CurrentBus; i--)
                {
                    streak++;
                }

                return streak;
            }
        }

        public static int ComputeRoomSeed(int runSeed, int roomIndex)
        {
            unchecked
            {
                int hash = (runSeed * 397) ^ 0x2F6B1D3;
                hash = (hash * 31) + (roomIndex + 1) * 7919;
                hash ^= hash >> 13;
                return hash * 104729;
            }
        }

        public int GetRoomSeed(int roomIndex)
        {
            return ComputeRoomSeed(RunSeed, roomIndex);
        }

        public void GetRouteOptions(int fromRoomIndex, out CircuitBusType optionA, out CircuitBusType optionB)
        {
            var rng = new System.Random(GetRoomSeed(fromRoomIndex) ^ 0x5A17);
            CircuitBusType[] buses = CircuitBusInfo.Routable;
            int firstIndex = rng.Next(0, buses.Length);
            int offset = rng.Next(1, buses.Length);
            optionA = buses[firstIndex];
            optionB = buses[(firstIndex + offset) % buses.Length];
        }

        public bool AdvanceToNextRoom(CircuitBusType chosenBus)
        {
            if (IsBossRoom || IsFinalNormalRoom || chosenBus == CircuitBusType.None)
            {
                return false;
            }

            _routedHistory.Add(chosenBus);
            CurrentBus = chosenBus;
            CurrentRoomIndex++;
            return true;
        }

        public bool EnterBossRoom()
        {
            if (!IsFinalNormalRoom)
            {
                return false;
            }

            CurrentRoomIndex = NormalRoomCount;
            CurrentBus = CircuitBusType.None;
            return true;
        }

        public int CountRouted(CircuitBusType bus)
        {
            int count = 0;
            for (int i = 0; i < _routedHistory.Count; i++)
            {
                if (_routedHistory[i] == bus)
                {
                    count++;
                }
            }

            return count;
        }

        public CircuitBusType GetDominantBus()
        {
            CircuitBusType best = CircuitBusType.None;
            int bestCount = 0;
            int bestLastIndex = -1;

            CircuitBusType[] buses = CircuitBusInfo.Routable;
            for (int i = 0; i < buses.Length; i++)
            {
                int count = CountRouted(buses[i]);
                if (count == 0)
                {
                    continue;
                }

                int lastIndex = _routedHistory.LastIndexOf(buses[i]);
                if (count > bestCount || (count == bestCount && lastIndex > bestLastIndex))
                {
                    best = buses[i];
                    bestCount = count;
                    bestLastIndex = lastIndex;
                }
            }

            return best;
        }
    }
}

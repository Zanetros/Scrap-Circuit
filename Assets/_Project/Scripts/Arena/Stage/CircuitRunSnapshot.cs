using System.Collections.Generic;
using ScrapCircuit.Core;

namespace ScrapCircuit.Arena
{
    public struct CircuitRunSnapshot
    {
        public string StageDisplayName;
        public int CurrentRoomIndex;
        public int NormalRoomCount;
        public bool IsBossRoom;
        public bool IsRoomCleared;
        public bool IsBossDefeated;
        public bool IsKeyCollected;
        public CircuitBusType ActiveBus;
        public bool IsOverloaded;
        public CircuitBusType BossDominantBus;
        public CircuitBusType OptionA;
        public CircuitBusType OptionB;
        public bool OptionAOverloads;
        public bool OptionBOverloads;
        public int RemainingEnemies;
        public int ScrapBalance;
        public IReadOnlyList<CircuitBusType> RoutedHistory;
    }
}

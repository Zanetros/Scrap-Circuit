using System;
using System.Collections.Generic;

namespace ScrapCircuit.Arena
{
    public sealed class RoomPoolSelector
    {
        private readonly int _poolSize;
        private readonly System.Random _rng;
        private readonly List<int> _deck = new List<int>();
        private int _lastDrawn = -1;

        public int PoolSize => _poolSize;

        public RoomPoolSelector(int poolSize, int seed)
        {
            _poolSize = Math.Max(0, poolSize);
            _rng = new System.Random(seed ^ 0x51A7);
            if (_poolSize > 0)
            {
                RefillDeck();
            }
        }

        public int DrawNextIndex()
        {
            if (_poolSize <= 0)
            {
                return -1;
            }

            if (_poolSize == 1)
            {
                _lastDrawn = 0;
                return 0;
            }

            if (_deck.Count == 0)
            {
                RefillDeck();
            }

            int lastIndex = _deck.Count - 1;
            int chosen = _deck[lastIndex];
            _deck.RemoveAt(lastIndex);
            _lastDrawn = chosen;
            return chosen;
        }

        public static int[] PickDistinctIndices(int totalCount, int desiredCount, int seed)
        {
            if (totalCount <= 0 || desiredCount <= 0)
            {
                return Array.Empty<int>();
            }

            int count = Math.Min(totalCount, desiredCount);
            var indices = new int[totalCount];
            for (int i = 0; i < totalCount; i++)
            {
                indices[i] = i;
            }

            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                int swapIndex = rng.Next(i, totalCount);
                (indices[i], indices[swapIndex]) = (indices[swapIndex], indices[i]);
            }

            var result = new int[count];
            Array.Copy(indices, result, count);
            return result;
        }

        private void RefillDeck()
        {
            _deck.Clear();
            for (int i = 0; i < _poolSize; i++)
            {
                _deck.Add(i);
            }

            for (int i = _deck.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(0, i + 1);
                (_deck[i], _deck[j]) = (_deck[j], _deck[i]);
            }

            int topIndex = _deck.Count - 1;
            if (_poolSize > 1 && _deck[topIndex] == _lastDrawn)
            {
                (_deck[topIndex], _deck[0]) = (_deck[0], _deck[topIndex]);
            }
        }
    }
}

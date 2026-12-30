using System;

namespace ScrapCircuit.Core
{
    public sealed class ScrapWallet
    {
        private int _balance;

        public event Action<int> BalanceChanged;

        public int Balance => _balance;

        public int Add(int amount)
        {
            if (amount <= 0)
            {
                return _balance;
            }

            _balance += amount;
            BalanceChanged?.Invoke(_balance);
            return _balance;
        }

        public bool TrySpend(int amount)
        {
            if (amount <= 0 || _balance < amount)
            {
                return false;
            }

            _balance -= amount;
            BalanceChanged?.Invoke(_balance);
            return true;
        }

        public void Reset()
        {
            if (_balance == 0)
            {
                return;
            }

            _balance = 0;
            BalanceChanged?.Invoke(_balance);
        }
    }
}

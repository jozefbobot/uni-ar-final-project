using System;
using System.Collections.Generic;

namespace CasinoAR
{
    public enum SlotSymbol
    {
        Cherry = 0,
        Lemon = 1,
        Plum = 2,
        Bell = 3,
        Seven = 4
    }

    /// <summary>Three-reel game using the casino's shared virtual-credit wallet.</summary>
    public sealed class SlotMachineGame : IDisposable
    {
        static readonly IReadOnlyList<int> s_Stakes = Array.AsReadOnly(new[] { 10, 20, 50, 100, 200 });
        static readonly int[] s_TripleMultipliers = { 4, 7, 12, 22, 60 };

        readonly CasinoWallet m_Wallet;
        readonly Random m_Random;
        IReadOnlyList<SlotSymbol> m_PendingSymbols;
        IReadOnlyList<SlotSymbol> m_LastSymbols = Array.Empty<SlotSymbol>();
        int m_StakeIndex;
        int m_ReservedStake;
        string m_ResultMessage;
        bool m_UpdatingWallet;
        bool m_Disposed;

        public static IReadOnlyList<int> Stakes => s_Stakes;
        public int Stake => s_Stakes[m_StakeIndex];
        public int Credits => m_Wallet.Credits;
        public bool IsSpinning => m_PendingSymbols != null;
        bool CanInteract => !m_Disposed && !IsSpinning && !m_UpdatingWallet;
        public bool CanSpin => CanInteract && Credits >= Stake;
        public bool CanDecreaseStake => CanInteract && m_StakeIndex > 0;
        public bool CanIncreaseStake => CanInteract && m_StakeIndex < s_Stakes.Count - 1;
        public int LastPayout { get; private set; }
        public int LastStake { get; private set; }
        public IReadOnlyList<SlotSymbol> LastSymbols => IsSpinning ? Array.Empty<SlotSymbol>() : m_LastSymbols;
        public string Message => IsSpinning ? "Valce sa točia…" : m_ResultMessage ??
            (Credits < Stake ? "Na túto stávku nemáš dosť kreditov." : "Vyber stávku a roztoč valce.");

        public event Action Changed;

        public SlotMachineGame(CasinoWallet wallet, Random random = null)
        {
            m_Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            m_Random = random ?? new Random();
        }

        /// <summary>Steps up or down one stake amount, regardless of the magnitude of direction.</summary>
        public bool AdjustStake(int direction)
        {
            if (direction == 0 || !CanInteract)
                return false;

            int index = m_StakeIndex + Math.Sign(direction);
            if (index < 0 || index >= s_Stakes.Count)
                return false;

            m_StakeIndex = index;
            m_ResultMessage = null;
            Changed?.Invoke();
            return true;
        }

        public bool TryStartSpin(out IReadOnlyList<SlotSymbol> symbols)
        {
            symbols = null;
            if (!CanSpin)
                return false;

            var outcome = Array.AsReadOnly(new[] { DrawSymbol(), DrawSymbol(), DrawSymbol() });
            m_ReservedStake = Stake;
            m_PendingSymbols = outcome;
            m_ResultMessage = null;
            m_UpdatingWallet = true;
            try
            {
                if (!m_Wallet.TrySpend(m_ReservedStake))
                {
                    m_PendingSymbols = null;
                    return false;
                }
            }
            finally
            {
                m_UpdatingWallet = false;
            }

            if (m_Disposed)
            {
                CompleteSpin();
                return false;
            }

            symbols = outcome;
            Changed?.Invoke();
            return true;
        }

        public bool CompleteSpin()
        {
            if (!IsSpinning || m_UpdatingWallet)
                return false;

            m_LastSymbols = m_PendingSymbols;
            LastStake = m_ReservedStake;
            LastPayout = Math.Min(LastStake * PayoutMultiplier(m_LastSymbols), int.MaxValue - Credits);
            m_ResultMessage = LastPayout > 0 ? $"Výhra {LastPayout} kreditov!" : "Bez výhry.";
            m_PendingSymbols = null;

            m_UpdatingWallet = true;
            try
            {
                m_Wallet.AddCredits(LastPayout);
            }
            finally
            {
                m_UpdatingWallet = false;
            }
            Changed?.Invoke();
            return true;
        }

        public void Dispose()
        {
            if (m_Disposed)
                return;

            m_Disposed = true;
            CompleteSpin();
            Changed = null;
        }

        SlotSymbol DrawSymbol()
        {
            int draw = m_Random.Next(100);
            if (draw < 35) return SlotSymbol.Cherry;
            if (draw < 61) return SlotSymbol.Lemon;
            if (draw < 81) return SlotSymbol.Plum;
            if (draw < 94) return SlotSymbol.Bell;
            return SlotSymbol.Seven;
        }

        static int PayoutMultiplier(IReadOnlyList<SlotSymbol> symbols)
        {
            if (symbols[0] == symbols[1] && symbols[1] == symbols[2])
                return s_TripleMultipliers[(int)symbols[0]];

            int cherries = 0;
            foreach (SlotSymbol symbol in symbols)
                if (symbol == SlotSymbol.Cherry)
                    cherries++;

            return cherries == 2 ? 2 : 0;
        }
    }
}

using System;
using UnityEngine;

namespace CasinoAR
{
    /// <summary>One shared, persistent balance for the casino's virtual credits.</summary>
    public sealed class CasinoWallet
    {
        public const string PlayerPrefsKey = "CasinoAR.VirtualCredits";
        public const int DefaultCredits = 500;

        static CasinoWallet s_Shared;
        readonly bool m_Persistent;

        public static CasinoWallet Shared => s_Shared ?? (s_Shared = new CasinoWallet(
            Math.Max(0, PlayerPrefs.GetInt(PlayerPrefsKey, DefaultCredits)), true));

        public int Credits { get; private set; }
        public event Action<int> CreditsChanged;

        /// <summary>Creates an isolated wallet; it never reads or writes saved credits.</summary>
        public CasinoWallet(int credits) : this(credits, false)
        {
        }

        CasinoWallet(int credits, bool persistent)
        {
            if (credits < 0)
                throw new ArgumentOutOfRangeException(nameof(credits));

            Credits = credits;
            m_Persistent = persistent;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShared()
        {
            s_Shared = null;
        }

        /// <summary>Reserves credits immediately, without changing the wallet if funds are insufficient.</summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount));
            if (Credits < amount)
                return false;

            SetCredits(Credits - amount);
            return true;
        }

        /// <summary>Adds virtual credits or a payout, capped at Int32.MaxValue.</summary>
        public void AddCredits(int amount)
        {
            if (amount < 0)
                throw new ArgumentOutOfRangeException(nameof(amount));

            SetCredits((int)Math.Min(int.MaxValue, (long)Credits + amount));
        }

        void SetCredits(int credits)
        {
            if (Credits == credits)
                return;

            Credits = credits;
            if (m_Persistent)
            {
                PlayerPrefs.SetInt(PlayerPrefsKey, Credits);
                PlayerPrefs.Save();
            }

            CreditsChanged?.Invoke(Credits);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CasinoAR
{
    /// <summary>Single-winner greyhound racing with virtual stakes and a shared wallet.</summary>
    public sealed class GreyhoundRace : IDisposable
    {
        public readonly struct Runner
        {
            public int Number { get; }
            public string Name { get; }
            public int OddsTenths { get; }
            public decimal DecimalOdds => OddsTenths / 10m;

            internal Runner(int number, string name, int oddsTenths)
            {
                Number = number;
                Name = name;
                OddsTenths = oddsTenths;
            }
        }

        static readonly ReadOnlyCollection<Runner> s_Runners = Array.AsReadOnly(new[]
        {
            new Runner(1, "Blesk", 34),
            new Runner(2, "Tajfún", 45),
            new Runner(3, "Šprint", 53),
            new Runner(4, "Iskra", 68),
            new Runner(5, "Víchr", 92),
            new Runner(6, "Kométa", 115)
        });
        static readonly ReadOnlyCollection<int> s_Stakes = Array.AsReadOnly(new[] { 10, 20, 50, 100, 200 });

        readonly CasinoWallet m_Wallet;
        readonly Random m_Random;
        IReadOnlyList<int> m_PendingOrder;
        IReadOnlyList<int> m_FinishedOrder = Array.Empty<int>();
        int m_RaceNumber;
        int m_RaceStake;
        bool m_Disposed;

        public static IReadOnlyList<Runner> Runners => s_Runners;
        public static IReadOnlyList<int> Stakes => s_Stakes;
        public int? SelectedNumber { get; private set; }
        public int Stake { get; private set; } = s_Stakes[0];
        public int Credits => m_Wallet.Credits;
        public bool IsRacing => m_PendingOrder != null;
        public bool CanStart => !m_Disposed && !IsRacing && SelectedNumber.HasValue && Credits >= Stake;
        public IReadOnlyList<int> FinishOrder => IsRacing ? Array.Empty<int>() : m_FinishedOrder;
        public int LastPayout { get; private set; }
        public int LastStake { get; private set; }
        public int LastNet => LastPayout - LastStake;
        public int PotentialPayout => SelectedNumber is int number
            ? Payout(number, Stake, (long)int.MaxValue - Credits + Stake) : 0;
        public string Message { get; private set; } = "Vyber chrta a výšku stávky.";

        public event Action Changed;

        public GreyhoundRace(CasinoWallet wallet, Random random = null)
        {
            m_Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            m_Random = random ?? new Random();
        }

        public bool SelectRunner(int number)
        {
            if (m_Disposed || IsRacing)
                return false;
            if (number < 1 || number > s_Runners.Count)
                return Reject("Vyber jedného zo šiestich chrtov.");

            SelectedNumber = number;
            NotifySelection();
            return true;
        }

        public bool SelectStake(int amount)
        {
            if (m_Disposed || IsRacing)
                return false;
            if (!s_Stakes.Contains(amount))
                return Reject("Vyber jednu z ponúkaných stávok.");

            Stake = amount;
            NotifySelection();
            return true;
        }

        public bool TryStart(out IReadOnlyList<int> finishOrder)
        {
            finishOrder = null;
            if (m_Disposed || IsRacing)
                return false;
            if (!SelectedNumber.HasValue)
                return Reject("Najprv vyber chrta.");
            if (Credits < Stake)
                return Reject("Na túto stávku nemáš dosť kreditov.");

            var order = DrawFinishOrder();
            m_RaceNumber = SelectedNumber.Value;
            m_RaceStake = Stake;
            m_PendingOrder = order;
            Message = "Preteky prebiehajú.";
            if (!m_Wallet.TrySpend(m_RaceStake))
            {
                m_PendingOrder = null;
                return Reject("Na túto stávku nemáš dosť kreditov.");
            }

            finishOrder = order;
            Changed?.Invoke();
            return true;
        }

        public bool CompleteRace()
        {
            if (!IsRacing)
                return false;

            m_FinishedOrder = m_PendingOrder;
            m_PendingOrder = null;
            int winner = m_FinishedOrder[0];
            LastStake = m_RaceStake;
            LastPayout = winner == m_RaceNumber ? Payout(winner, LastStake, int.MaxValue - Credits) : 0;
            string winnerText = $"Vyhral {s_Runners[winner - 1].Name} (č. {winner}).";
            Message = LastPayout > 0 ? $"{winnerText} Výplata {LastPayout} kreditov." : $"{winnerText} Bez výhry.";
            m_Wallet.AddCredits(LastPayout);
            Changed?.Invoke();
            return true;
        }

        public void Dispose()
        {
            if (m_Disposed)
                return;

            m_Disposed = true;
            CompleteRace();
            Changed = null;
        }

        IReadOnlyList<int> DrawFinishOrder()
        {
            var remaining = new List<Runner>(s_Runners);
            var order = new int[remaining.Count];
            for (int place = 0; place < order.Length; place++)
            {
                // Normalize the inverse quoted odds among the runners still in the draw.
                double totalWeight = 0;
                foreach (var runner in remaining)
                    totalWeight += 1d / runner.OddsTenths;

                double draw = m_Random.NextDouble() * totalWeight;
                int selected = 0;
                while (selected < remaining.Count - 1)
                {
                    draw -= 1d / remaining[selected].OddsTenths;
                    if (draw < 0)
                        break;
                    selected++;
                }

                order[place] = remaining[selected].Number;
                remaining.RemoveAt(selected);
            }
            return Array.AsReadOnly(order);
        }

        static int Payout(int number, int stake, long capacity)
        {
            int gross = stake * s_Runners[number - 1].OddsTenths / 10;
            return (int)Math.Min(gross, capacity);
        }

        void NotifySelection()
        {
            Message = SelectedNumber.HasValue ? "Stávku potvrdíš štartom pretekov." : "Vyber chrta.";
            Changed?.Invoke();
        }

        bool Reject(string message)
        {
            Message = message;
            Changed?.Invoke();
            return false;
        }
    }
}

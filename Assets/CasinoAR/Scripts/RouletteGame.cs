using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace CasinoAR
{
    public enum RouletteBetKind
    {
        Straight, Split, Street, Trio, Corner, FirstFour, SixLine,
        Dozen, Column, Red, Black, Odd, Even, Low, High
    }

    /// <summary>An immutable, validated bet on the single-zero European layout.</summary>
    public sealed class RouletteBet
    {
        readonly int[] m_Numbers;
        readonly ReadOnlyCollection<int> m_NumbersView;
        static readonly ReadOnlyCollection<RouletteBet> s_StandardBets = BuildStandardBets();

        public RouletteBetKind Kind { get; }
        public IReadOnlyList<int> Numbers => m_NumbersView;
        public int NetOdds { get; }
        public string Label { get; }
        public string Key { get; }
        public static IReadOnlyList<RouletteBet> StandardBets => s_StandardBets;

        RouletteBet(RouletteBetKind kind, List<int> numbers, int netOdds, string label)
        {
            Kind = kind;
            m_Numbers = numbers.ToArray();
            m_NumbersView = Array.AsReadOnly(m_Numbers);
            NetOdds = netOdds;
            Label = label;
            Key = kind + ":" + string.Join(",", m_Numbers);
        }

        public bool Covers(int number) => number >= 0 && number <= 36 && Array.BinarySearch(m_Numbers, number) >= 0;

        /// <summary>
        /// Inside bets use their actual pocket numbers, in any order. Column/Dozen use one group index, 1..3.
        /// Other outside bets use an empty selection. Street and Corner also accept the zero Trio/FirstFour shapes.
        /// </summary>
        public static bool TryCreate(RouletteBetKind kind, IEnumerable<int> selection,
            out RouletteBet bet, out string error)
        {
            bet = null;
            error = null;
            var numbers = selection == null ? new List<int>() : new List<int>(selection);
            numbers.Sort();
            for (int i = 0; i < numbers.Count; i++)
            {
                if (numbers[i] < 0 || numbers[i] > 36)
                    return Invalid("Vyber čísla od 0 do 36.", out error);
                if (i > 0 && numbers[i] == numbers[i - 1])
                    return Invalid("Každé číslo vyber iba raz.", out error);
            }

            int odds;
            string label;
            switch (kind)
            {
                case RouletteBetKind.Straight:
                    if (numbers.Count != 1)
                        return Invalid("Priama stávka vyžaduje jedno číslo.", out error);
                    odds = 35;
                    label = "Číslo " + numbers[0];
                    break;
                case RouletteBetKind.Split:
                    if (numbers.Count != 2 || !IsSplit(numbers[0], numbers[1]))
                        return Invalid("Dvojica musí susediť hranou na stole; s nulou možno spojiť 1, 2 alebo 3.", out error);
                    odds = 17;
                    label = "Dvojica " + Join(numbers);
                    break;
                case RouletteBetKind.Street:
                case RouletteBetKind.Trio:
                    bool trio = IsTrio(numbers);
                    if (kind == RouletteBetKind.Trio && !trio ||
                        kind == RouletteBetKind.Street && !trio && !IsStreet(numbers))
                        return Invalid("Vyber celú ulicu z troch čísel alebo trio 0/1/2 či 0/2/3.", out error);
                    kind = trio ? RouletteBetKind.Trio : RouletteBetKind.Street;
                    odds = 11;
                    label = (trio ? "Trio " : "Ulica ") + Join(numbers);
                    break;
                case RouletteBetKind.Corner:
                case RouletteBetKind.FirstFour:
                    if (kind == RouletteBetKind.FirstFour && numbers.Count == 0)
                        numbers.AddRange(new[] { 0, 1, 2, 3 });
                    bool firstFour = Matches(numbers, 0, 1, 2, 3);
                    if (kind == RouletteBetKind.FirstFour && !firstFour ||
                        kind == RouletteBetKind.Corner && !firstFour && !IsCorner(numbers))
                        return Invalid("Roh vyžaduje štyri čísla v štvorci alebo prvé štyri 0/1/2/3.", out error);
                    kind = firstFour ? RouletteBetKind.FirstFour : RouletteBetKind.Corner;
                    odds = 8;
                    label = firstFour ? "Prvé štyri (0 / 1 / 2 / 3)" : "Roh " + Join(numbers);
                    break;
                case RouletteBetKind.SixLine:
                    if (!IsSixLine(numbers))
                        return Invalid("Dve ulice vyžadujú šesť čísel v dvoch susedných celých riadkoch.", out error);
                    odds = 5;
                    label = "Dve ulice " + numbers[0] + "–" + numbers[5];
                    break;
                case RouletteBetKind.Dozen:
                case RouletteBetKind.Column:
                    if (numbers.Count != 1 || numbers[0] < 1 || numbers[0] > 3)
                        return Invalid("Vyber index skupiny 1, 2 alebo 3.", out error);
                    int group = numbers[0];
                    numbers.Clear();
                    if (kind == RouletteBetKind.Dozen)
                    {
                        for (int n = (group - 1) * 12 + 1; n <= group * 12; n++)
                            numbers.Add(n);
                        label = group + ". tucet (" + numbers[0] + "–" + numbers[11] + ")";
                    }
                    else
                    {
                        for (int n = group; n <= 36; n += 3)
                            numbers.Add(n);
                        label = "Stĺpec " + group;
                    }
                    odds = 2;
                    break;
                case RouletteBetKind.Red:
                case RouletteBetKind.Black:
                case RouletteBetKind.Odd:
                case RouletteBetKind.Even:
                case RouletteBetKind.Low:
                case RouletteBetKind.High:
                    if (numbers.Count != 0)
                        return Invalid("Pri vonkajšej stávke nie je potrebný výber jednotlivých čísel.", out error);
                    for (int n = 1; n <= 36; n++)
                    {
                        bool include = kind == RouletteBetKind.Red ? RouletteGame.IsRed(n) :
                            kind == RouletteBetKind.Black ? RouletteGame.IsBlack(n) :
                            kind == RouletteBetKind.Odd ? n % 2 == 1 :
                            kind == RouletteBetKind.Even ? n % 2 == 0 :
                            kind == RouletteBetKind.Low ? n <= 18 : n >= 19;
                        if (include)
                            numbers.Add(n);
                    }
                    odds = 1;
                    label = kind == RouletteBetKind.Red ? "Červená" : kind == RouletteBetKind.Black ? "Čierna" :
                        kind == RouletteBetKind.Odd ? "Nepárne" : kind == RouletteBetKind.Even ? "Párne" :
                        kind == RouletteBetKind.Low ? "Nízke 1–18" : "Vysoké 19–36";
                    break;
                default:
                    return Invalid("Neznámy typ stávky.", out error);
            }

            bet = new RouletteBet(kind, numbers, odds, label);
            return true;
        }

        static bool IsSplit(int first, int second)
        {
            if (first == 0)
                return second >= 1 && second <= 3;
            return second - first == 3 || second - first == 1 && (first - 1) / 3 == (second - 1) / 3;
        }

        static bool IsStreet(List<int> numbers) => numbers.Count == 3 && numbers[0] >= 1 &&
            (numbers[0] - 1) % 3 == 0 && numbers[1] == numbers[0] + 1 && numbers[2] == numbers[0] + 2;

        static bool IsTrio(List<int> numbers) => Matches(numbers, 0, 1, 2) || Matches(numbers, 0, 2, 3);

        static bool IsCorner(List<int> numbers) => numbers.Count == 4 && numbers[0] >= 1 &&
            (numbers[0] - 1) % 3 < 2 && numbers[1] == numbers[0] + 1 &&
            numbers[2] == numbers[0] + 3 && numbers[3] == numbers[0] + 4;

        static bool IsSixLine(List<int> numbers)
        {
            if (numbers.Count != 6 || numbers[0] < 1 || (numbers[0] - 1) % 3 != 0)
                return false;
            for (int i = 1; i < numbers.Count; i++)
                if (numbers[i] != numbers[0] + i)
                    return false;
            return true;
        }

        static bool Matches(List<int> numbers, params int[] expected)
        {
            if (numbers.Count != expected.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
                if (numbers[i] != expected[i])
                    return false;
            return true;
        }

        static string Join(List<int> numbers) => string.Join(" / ", numbers);

        static bool Invalid(string message, out string error)
        {
            error = message;
            return false;
        }

        static ReadOnlyCollection<RouletteBet> BuildStandardBets()
        {
            var bets = new List<RouletteBet>(157);
            for (int n = 0; n <= 36; n++)
                Add(bets, RouletteBetKind.Straight, n);
            for (int n = 1; n <= 3; n++)
                Add(bets, RouletteBetKind.Split, 0, n);
            for (int row = 0; row < 12; row++)
                for (int column = 0; column < 2; column++)
                {
                    int n = row * 3 + column + 1;
                    Add(bets, RouletteBetKind.Split, n, n + 1);
                }
            for (int row = 0; row < 11; row++)
                for (int column = 0; column < 3; column++)
                {
                    int n = row * 3 + column + 1;
                    Add(bets, RouletteBetKind.Split, n, n + 3);
                }
            for (int n = 1; n <= 34; n += 3)
                Add(bets, RouletteBetKind.Street, n, n + 1, n + 2);
            Add(bets, RouletteBetKind.Trio, 0, 1, 2);
            Add(bets, RouletteBetKind.Trio, 0, 2, 3);
            for (int row = 0; row < 11; row++)
                for (int column = 0; column < 2; column++)
                {
                    int n = row * 3 + column + 1;
                    Add(bets, RouletteBetKind.Corner, n, n + 1, n + 3, n + 4);
                }
            Add(bets, RouletteBetKind.FirstFour);
            for (int n = 1; n <= 31; n += 3)
                Add(bets, RouletteBetKind.SixLine, n, n + 1, n + 2, n + 3, n + 4, n + 5);
            for (int index = 1; index <= 3; index++)
            {
                Add(bets, RouletteBetKind.Dozen, index);
                Add(bets, RouletteBetKind.Column, index);
            }
            foreach (var kind in new[] { RouletteBetKind.Red, RouletteBetKind.Black, RouletteBetKind.Odd,
                RouletteBetKind.Even, RouletteBetKind.Low, RouletteBetKind.High })
                Add(bets, kind);
            return bets.AsReadOnly();
        }

        static void Add(List<RouletteBet> bets, RouletteBetKind kind, params int[] selection)
        {
            if (!TryCreate(kind, selection, out var bet, out var error))
                throw new InvalidOperationException(error);
            bets.Add(bet);
        }
    }

    /// <summary>One immutable chip placement. Repeated placements on a bet remain separately undoable.</summary>
    public sealed class RouletteStake
    {
        public RouletteBet Bet { get; }
        public int Amount { get; }

        internal RouletteStake(RouletteBet bet, int amount)
        {
            Bet = bet;
            Amount = amount;
        }
    }

    /// <summary>
    /// Single-zero European roulette. Begin chooses an animation target; Complete settles exactly once.
    /// The owner must Dispose when destroyed so any unfinished placements/spin are refunded.
    /// </summary>
    public sealed class RouletteGame : IDisposable
    {
        readonly CasinoWallet m_Wallet;
        readonly Random m_Random;
        readonly List<RouletteStake> m_Bets = new List<RouletteStake>();
        readonly ReadOnlyCollection<RouletteStake> m_BetsView;
        int m_PendingNumber = -1;
        bool m_Disposed;

        public int Credits => m_Wallet.Credits;
        public IReadOnlyList<RouletteStake> Bets => m_BetsView;
        public int TotalStake { get; private set; }
        public bool IsSpinning { get; private set; }
        public bool CanSpin => !m_Disposed && !IsSpinning && m_Bets.Count > 0;
        public bool CanUndo => CanSpin;
        public bool CanClear => CanSpin;
        public int? WinningNumber { get; private set; }
        /// <summary>Credits actually returned by the last spin, including winning stakes and subject to the wallet cap.</summary>
        public int LastPayout { get; private set; }
        public int LastTotalStake { get; private set; }
        public int LastNet => LastPayout - LastTotalStake;
        public string Message { get; private set; } = "Vyber stávku, polož žetóny a roztoč ruletu.";
        public event Action Changed;

        public RouletteGame(CasinoWallet wallet, Random random = null)
        {
            m_Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            m_Random = random ?? new Random();
            m_BetsView = m_Bets.AsReadOnly();
        }

        public bool TryPlaceBet(RouletteBetKind kind, IEnumerable<int> selection, int amount)
        {
            if (!RouletteBet.TryCreate(kind, selection, out var bet, out var error))
                return Reject(error);
            return TryPlaceBet(bet, amount);
        }

        public bool TryPlaceBet(RouletteBet bet, int amount)
        {
            if (m_Disposed)
                return Reject("Tento stôl už nie je aktívny.");
            if (IsSpinning)
                return Reject("Počas točenia už nemožno meniť stávky.");
            if (bet == null || amount <= 0)
                return Reject("Vyber platnú stávku a kladnú hodnotu žetónu.");
            if (amount > int.MaxValue - TotalStake)
                return Reject("Celková stávka je príliš vysoká.");
            if (!m_Wallet.TrySpend(amount))
                return Reject("Na tento žetón nemáš dosť kreditov.");

            if (m_Bets.Count == 0)
            {
                WinningNumber = null;
                LastPayout = 0;
                LastTotalStake = 0;
            }
            m_Bets.Add(new RouletteStake(bet, amount));
            TotalStake += amount;
            Message = "Stávka prijatá: " + bet.Label + " · " + amount + " kreditov.";
            Changed?.Invoke();
            return true;
        }

        public bool UndoLastBet()
        {
            if (!CanUndo)
                return Reject(IsSpinning ? "Počas točenia nemožno vrátiť žetón." : "Nie je čo vrátiť.");

            var stake = m_Bets[m_Bets.Count - 1];
            m_Bets.RemoveAt(m_Bets.Count - 1);
            TotalStake -= stake.Amount;
            m_Wallet.AddCredits(stake.Amount);
            Message = "Posledný žetón bol vrátený.";
            Changed?.Invoke();
            return true;
        }

        public bool ClearBets()
        {
            if (!CanClear)
                return Reject(IsSpinning ? "Počas točenia nemožno zrušiť stávky." : "Nie sú položené žiadne žetóny.");
            return RefundPending("Stávky boli zrušené a kredity sa vrátili.");
        }

        public bool TryBeginSpin(out int number)
        {
            number = -1;
            if (!CanSpin)
                return Reject(IsSpinning ? "Ruleta sa už točí." : "Najprv polož aspoň jeden žetón.");

            number = m_Random.Next(37);
            if (number < 0 || number > 36)
                throw new InvalidOperationException("The random source returned an invalid roulette number.");
            m_PendingNumber = number;
            IsSpinning = true;
            WinningNumber = null;
            LastPayout = 0;
            LastTotalStake = 0;
            Message = "Ruleta sa točí. Stávky sú uzavreté.";
            Changed?.Invoke();
            return true;
        }

        public bool CompleteSpin()
        {
            if (m_Disposed || !IsSpinning)
                return false;

            int number = m_PendingNumber;
            long grossPayout = 0;
            foreach (var stake in m_Bets)
                if (stake.Bet.Covers(number))
                    grossPayout += (long)stake.Amount * (stake.Bet.NetOdds + 1);

            LastTotalStake = TotalStake;
            LastPayout = (int)Math.Min(grossPayout, (long)int.MaxValue - m_Wallet.Credits);
            WinningNumber = number;
            m_Bets.Clear();
            TotalStake = 0;
            IsSpinning = false;
            m_PendingNumber = -1;
            m_Wallet.AddCredits(LastPayout);
            string color = number == 0 ? "zelená" : IsRed(number) ? "červená" : "čierna";
            Message = "Padlo " + number + " (" + color + "). " +
                (grossPayout > 0 ? "Vyplatené " + LastPayout + " kreditov." : "Bez výhry.");
            Changed?.Invoke();
            return true;
        }

        /// <summary>Lifecycle cancellation, including an interrupted animation; normal UI uses ClearBets before spinning.</summary>
        public bool CancelAndRefund()
        {
            if (m_Disposed)
                return false;
            return RefundPending("Nedokončené kolo bolo zrušené. Stávky sa vrátili.");
        }

        public void Dispose()
        {
            if (m_Disposed)
                return;
            m_Disposed = true;
            if (!RefundPending("Nedokončené kolo bolo zrušené. Stávky sa vrátili."))
                Changed?.Invoke();
            Changed = null;
        }

        bool RefundPending(string message)
        {
            if (m_Bets.Count == 0)
                return false;
            int refund = TotalStake;
            m_Bets.Clear();
            TotalStake = 0;
            IsSpinning = false;
            m_PendingNumber = -1;
            WinningNumber = null;
            LastPayout = 0;
            LastTotalStake = 0;
            m_Wallet.AddCredits(refund);
            Message = message;
            Changed?.Invoke();
            return true;
        }

        bool Reject(string message)
        {
            Message = message;
            Changed?.Invoke();
            return false;
        }

        public static bool IsRed(int number)
        {
            switch (number)
            {
                case 1: case 3: case 5: case 7: case 9: case 12: case 14: case 16: case 18:
                case 19: case 21: case 23: case 25: case 27: case 30: case 32: case 34: case 36:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsBlack(int number) => number >= 1 && number <= 36 && !IsRed(number);
    }
}

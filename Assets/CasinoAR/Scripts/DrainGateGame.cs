using System;
using System.Collections.Generic;

namespace CasinoAR
{
    public enum DrainGateSymbol
    {
        Valve,
        Gear,
        Gauge,
        Barrel,
        Fuse,
        PressureTwo,
        PressureThree,
        Core
    }

    /// <summary>One paid cluster clear and its gravity/refill transition.</summary>
    public sealed class DrainGateStep
    {
        public IReadOnlyList<DrainGateSymbol> Before { get; }
        public IReadOnlyList<DrainGateSymbol> After { get; }
        public uint ClearMask { get; }
        /// <summary>For each destination, its source index or -1 when newly spawned.</summary>
        public IReadOnlyList<int> SourceIndices { get; }
        public int BaseAward { get; }
        public int Multiplier { get; }
        public int Award => BaseAward * Multiplier;

        internal DrainGateStep(IReadOnlyList<DrainGateSymbol> before, IReadOnlyList<DrainGateSymbol> after,
            uint clearMask, int[] sourceIndices, int baseAward, int multiplier)
        {
            Before = before;
            After = after;
            ClearMask = clearMask;
            SourceIndices = Array.AsReadOnly(sourceIndices);
            BaseAward = baseAward;
            Multiplier = multiplier;
        }
    }

    /// <summary>An immutable outcome for animation and later settlement.</summary>
    public sealed class DrainGateSpin
    {
        public IReadOnlyList<DrainGateSymbol> InitialBoard { get; }
        public IReadOnlyList<DrainGateSymbol> FinalBoard { get; }
        public IReadOnlyList<DrainGateStep> Steps { get; }
        public bool IsFreeTurn { get; }
        public int Stake { get; }
        public int Payout { get; }
        public int NewCores { get; }
        public int FreeTurnsAwarded { get; }

        internal DrainGateSpin(IReadOnlyList<DrainGateSymbol> initialBoard, IReadOnlyList<DrainGateSymbol> finalBoard,
            List<DrainGateStep> steps, bool isFreeTurn, int stake, int payout, int newCores, int freeTurnsAwarded)
        {
            InitialBoard = initialBoard;
            FinalBoard = finalBoard;
            Steps = steps.AsReadOnly();
            IsFreeTurn = isFreeTurn;
            Stake = stake;
            Payout = payout;
            NewCores = newCores;
            FreeTurnsAwarded = freeTurnsAwarded;
        }
    }

    /// <summary>Original cluster game using the casino's shared virtual credits.</summary>
    public sealed class DrainGateGame : IDisposable
    {
        public const int Columns = 5;
        public const int Rows = 4;
        public const int CoreTarget = 4;
        public const int BonusTurns = 3;
        public const int MinimumCluster = 4;
        public const int MaxCascades = 8;

        const int BoardSize = Columns * Rows;
        const int RegularSymbolCount = (int)DrainGateSymbol.PressureTwo;
        static readonly int[] s_Stakes = { 10, 20, 50, 100, 200 };
        // Each point pays one tenth of the current stake.
        static readonly int[] s_BasePoints = { 3, 4, 5, 6, 8 };
        static readonly int[] s_ExtraPoints = { 1, 1, 2, 2, 2 };
        static readonly IReadOnlyList<DrainGateSymbol> s_Preview = Array.AsReadOnly(new[]
        {
            DrainGateSymbol.Valve, DrainGateSymbol.Gauge, DrainGateSymbol.Barrel, DrainGateSymbol.Fuse, DrainGateSymbol.Gear,
            DrainGateSymbol.Gear, DrainGateSymbol.Barrel, DrainGateSymbol.Fuse, DrainGateSymbol.Valve, DrainGateSymbol.Gauge,
            DrainGateSymbol.Gauge, DrainGateSymbol.Valve, DrainGateSymbol.PressureTwo, DrainGateSymbol.Gear, DrainGateSymbol.Barrel,
            DrainGateSymbol.Fuse, DrainGateSymbol.Gear, DrainGateSymbol.Valve, DrainGateSymbol.Barrel, DrainGateSymbol.Core
        });

        readonly CasinoWallet m_Wallet;
        readonly Random m_Random;
        DrainGateSpin m_PendingSpin;
        int m_StakeIndex;
        bool m_Transitioning;
        bool m_Disposed;
        string m_ResultMessage;

        public int Stake => s_Stakes[m_StakeIndex];
        public int Credits => m_Wallet.Credits;
        public int CoreCount { get; private set; }
        public int FreeTurns { get; private set; }
        public int LastPayout { get; private set; }
        public IReadOnlyList<DrainGateSymbol> Board { get; private set; } = s_Preview;
        public bool IsSpinning => m_PendingSpin != null;
        bool CanInteract => !m_Disposed && !m_Transitioning && !IsSpinning;
        bool CanAdjustStake => CanInteract && FreeTurns == 0;
        public bool CanSpin => CanInteract && (FreeTurns > 0 || Credits >= Stake);
        public bool CanDecreaseStake => CanAdjustStake && m_StakeIndex > 0;
        public bool CanIncreaseStake => CanAdjustStake && m_StakeIndex < s_Stakes.Length - 1;
        public string Message => IsSpinning ? "Symboly padajú…" : m_ResultMessage ??
            (Credits < Stake ? "Na túto stávku nemáš dosť kreditov." : "Hľadaj aspoň štyri rovnaké vedľa seba.");

        public event Action Changed;

        public DrainGateGame(CasinoWallet wallet, Random random = null)
        {
            m_Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            m_Random = random ?? new Random();
        }

        public bool AdjustStake(int direction)
        {
            if (direction == 0 || (direction < 0 ? !CanDecreaseStake : !CanIncreaseStake))
                return false;

            m_StakeIndex += Math.Sign(direction);
            m_ResultMessage = null;
            Changed?.Invoke();
            return true;
        }

        public bool TryStartSpin(out DrainGateSpin spin)
        {
            spin = null;
            if (!CanSpin)
                return false;

            DrainGateSpin outcome;
            m_Transitioning = true;
            try
            {
                outcome = CreateSpin(Stake, FreeTurns > 0);
                if (m_Disposed)
                    return false;

                m_PendingSpin = outcome;
                if (outcome.IsFreeTurn)
                    FreeTurns--;
                else if (!m_Wallet.TrySpend(outcome.Stake))
                {
                    m_PendingSpin = null;
                    return false;
                }
                LastPayout = 0;
                m_ResultMessage = null;
            }
            finally
            {
                m_Transitioning = false;
            }

            if (m_Disposed)
            {
                CompleteSpin();
                return false;
            }

            Changed?.Invoke();
            if (m_PendingSpin != outcome)
                return false;

            spin = outcome;
            return true;
        }

        public bool CompleteSpin()
        {
            if (!IsSpinning || m_Transitioning)
                return false;

            var spin = m_PendingSpin;
            m_PendingSpin = null;
            Board = spin.FinalBoard;
            LastPayout = Math.Min(spin.Payout, int.MaxValue - Credits);
            CoreCount = (CoreCount + spin.NewCores) % CoreTarget;
            FreeTurns += spin.FreeTurnsAwarded;

            m_ResultMessage = LastPayout > 0 ? $"Výhra {LastPayout} kreditov!" : "Bez výhry.";
            if (spin.FreeTurnsAwarded > 0)
                m_ResultMessage = $"{m_ResultMessage} Voľné otočenia +{spin.FreeTurnsAwarded}.";

            m_Transitioning = true;
            try
            {
                m_Wallet.AddCredits(LastPayout);
            }
            finally
            {
                m_Transitioning = false;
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

        DrainGateSpin CreateSpin(int stake, bool isFreeTurn)
        {
            int newCores = 0;
            var board = new DrainGateSymbol[BoardSize];
            for (int i = 0; i < board.Length; i++)
                board[i] = DrawSymbol(isFreeTurn, ref newCores);

            IReadOnlyList<DrainGateSymbol> initialBoard = Array.AsReadOnly(board);
            var view = initialBoard;
            var steps = new List<DrainGateStep>();
            int payout = 0;
            for (int cascade = 0; cascade < MaxCascades; cascade++)
            {
                uint clear = FindClearMask(board, out int points);
                if (clear == 0)
                    break;

                int multiplier = 1;
                for (int i = 0; i < board.Length; i++)
                {
                    if (board[i] == DrainGateSymbol.PressureTwo)
                        multiplier += 1;
                    else if (board[i] == DrainGateSymbol.PressureThree)
                        multiplier += 2;
                    else
                        continue;
                    clear |= 1u << i;
                }

                var before = view;
                board = DropAndRefill(board, clear, isFreeTurn, ref newCores, out var sources);
                view = Array.AsReadOnly(board);
                var step = new DrainGateStep(before, view, clear, sources, stake * points / 10, multiplier);
                steps.Add(step);
                payout += step.Award;
            }

            int freeTurnsAwarded = (CoreCount + newCores) / CoreTarget * BonusTurns;
            return new DrainGateSpin(initialBoard, view, steps, isFreeTurn, stake, payout, newCores, freeTurnsAwarded);
        }

        DrainGateSymbol[] DropAndRefill(DrainGateSymbol[] before, uint clear, bool isFreeTurn, ref int cores,
            out int[] sources)
        {
            var board = new DrainGateSymbol[BoardSize];
            sources = new int[BoardSize];
            for (int column = 0; column < Columns; column++)
            {
                int destinationRow = Rows - 1;
                for (int row = Rows - 1; row >= 0; row--)
                {
                    int source = row * Columns + column;
                    if ((clear & (1u << source)) != 0)
                        continue;

                    int destination = destinationRow * Columns + column;
                    board[destination] = before[source];
                    sources[destination] = source;
                    destinationRow--;
                }

                for (int row = 0; row <= destinationRow; row++)
                {
                    int destination = row * Columns + column;
                    board[destination] = DrawSymbol(isFreeTurn, ref cores);
                    sources[destination] = -1;
                }
            }
            return board;
        }

        static uint FindClearMask(DrainGateSymbol[] board, out int points)
        {
            points = 0;
            uint visited = 0;
            uint clear = 0;
            var stack = new int[BoardSize];
            int size = 0;
            for (int i = 0; i < board.Length; i++)
            {
                var symbol = board[i];
                if ((uint)symbol >= RegularSymbolCount || (visited & (1u << i)) != 0)
                    continue;

                uint cluster = 0;
                int count = 0;
                Push(i, symbol);
                while (size > 0)
                {
                    int cell = stack[--size];
                    cluster |= 1u << cell;
                    count++;
                    int column = cell % Columns;
                    if (column > 0) Push(cell - 1, symbol);
                    if (column < Columns - 1) Push(cell + 1, symbol);
                    if (cell >= Columns) Push(cell - Columns, symbol);
                    if (cell < BoardSize - Columns) Push(cell + Columns, symbol);
                }

                if (count < MinimumCluster)
                    continue;

                clear |= cluster;
                points += s_BasePoints[(int)symbol] + (count - MinimumCluster) * s_ExtraPoints[(int)symbol];
            }
            return clear;

            void Push(int cell, DrainGateSymbol symbol)
            {
                uint bit = 1u << cell;
                if ((visited & bit) != 0 || board[cell] != symbol)
                    return;

                visited |= bit;
                stack[size++] = cell;
            }
        }

        DrainGateSymbol DrawSymbol(bool isFreeTurn, ref int cores)
        {
            // These original weights keep rare effects visible without overpowering the regular clusters.
            int draw = m_Random.Next(isFreeTurn ? 1948 : 2000);
            if (draw < 490) return DrainGateSymbol.Valve;
            if (draw < 926) return DrainGateSymbol.Gear;
            if (draw < 1302) return DrainGateSymbol.Gauge;
            if (draw < 1618) return DrainGateSymbol.Barrel;
            if (draw < 1894) return DrainGateSymbol.Fuse;
            if (draw < 1936) return DrainGateSymbol.PressureTwo;
            if (draw < 1948) return DrainGateSymbol.PressureThree;
            cores++;
            return DrainGateSymbol.Core;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace CasinoAR
{
    public enum DartsPhase
    {
        Idle,
        PlayerThrowing,
        PlayerCollecting,
        BotThrowing,
        BotCollecting,
        Won
    }

    public enum DartsWinner
    {
        Player,
        Bot
    }

    /// <summary>Scoring and visit state for a 301 or 501 double-out match.</summary>
    public sealed class DartsRound
    {
        public const int MaxDarts = 3;
        public const int SectorCount = 20;
        public const float BoardRadius = .245f;
        public const float DoubleInnerRatio = .952f;
        public const float TripleInnerRatio = .582f;
        public const float TripleOuterRatio = .629f;
        public const float InnerBullRatio = .037f;
        public const float OuterBullRatio = .094f;

        const float SectorDegrees = 360f / SectorCount;
        static readonly IReadOnlyList<int> s_SectorNumbers = Array.AsReadOnly(new[]
        {
            20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5
        });

        int m_VisitStartingScore;

        public static IReadOnlyList<int> SectorNumbers => s_SectorNumbers;
        public DartsPhase Phase { get; private set; }
        public bool IsActive => Phase != DartsPhase.Idle;
        public bool IsInFlight { get; private set; }
        public int PlayerRemaining { get; private set; }
        public int BotRemaining { get; private set; }
        public int PlayerScore { get; private set; }
        public int BotScore { get; private set; }
        public bool VersusBot { get; private set; }
        public int LastPoints { get; private set; }
        public bool LastThrowBust { get; private set; }
        public DartsWinner? Winner { get; private set; }

        public bool Start(int startingScore, bool versusBot)
        {
            if ((Phase != DartsPhase.Idle && Phase != DartsPhase.Won) ||
                (startingScore != 301 && startingScore != 501))
                return false;

            VersusBot = versusBot;
            PlayerScore = startingScore;
            BotScore = versusBot ? startingScore : 0;
            Winner = null;
            BeginPlayerVisit();
            return true;
        }

        public bool Stop()
        {
            if (!IsActive)
                return false;

            Phase = DartsPhase.Idle;
            IsInFlight = false;
            PlayerRemaining = 0;
            BotRemaining = 0;
            PlayerScore = 0;
            BotScore = 0;
            VersusBot = false;
            Winner = null;
            m_VisitStartingScore = 0;
            ResetLastThrow();
            return true;
        }

        public bool TryThrow()
        {
            if (Phase != DartsPhase.PlayerThrowing || IsInFlight || PlayerRemaining == 0)
                return false;

            PlayerRemaining--;
            IsInFlight = true;
            return true;
        }

        /// <summary>Settles a pending dart. A null point represents a miss.</summary>
        public bool CompleteThrow(Vector2? hit)
        {
            if (!IsInFlight)
                return false;

            IsInFlight = false;
            PlayerScore = ScoreThrow(PlayerScore, hit);
            if (PlayerScore == 0)
                Finish(DartsWinner.Player);
            else if (LastThrowBust || PlayerRemaining == 0)
            {
                PlayerRemaining = 0;
                Phase = DartsPhase.PlayerCollecting;
            }
            return true;
        }

        public bool CollectPlayerDarts()
        {
            if (Phase != DartsPhase.PlayerCollecting)
                return false;

            if (VersusBot)
            {
                Phase = DartsPhase.BotThrowing;
                BotRemaining = MaxDarts;
                m_VisitStartingScore = BotScore;
                ResetLastThrow();
            }
            else
                BeginPlayerVisit();
            return true;
        }

        public bool ThrowBot(Vector2? hit)
        {
            if (Phase != DartsPhase.BotThrowing)
                return false;

            BotRemaining--;
            BotScore = ScoreThrow(BotScore, hit);
            if (BotScore == 0)
                Finish(DartsWinner.Bot);
            else if (LastThrowBust || BotRemaining == 0)
            {
                BotRemaining = 0;
                Phase = DartsPhase.BotCollecting;
            }
            return true;
        }

        public bool CompleteBotTurn()
        {
            if (Phase != DartsPhase.BotCollecting)
                return false;

            BeginPlayerVisit();
            return true;
        }

        void BeginPlayerVisit()
        {
            Phase = DartsPhase.PlayerThrowing;
            PlayerRemaining = MaxDarts;
            BotRemaining = 0;
            m_VisitStartingScore = PlayerScore;
            ResetLastThrow();
        }

        void ResetLastThrow()
        {
            LastPoints = 0;
            LastThrowBust = false;
        }

        int ScoreThrow(int score, Vector2? hit)
        {
            bool isDouble = false;
            LastPoints = hit is Vector2 impact ? ScoreHit(impact, out isDouble) : 0;
            int remaining = score - LastPoints;
            LastThrowBust = remaining < 0 || remaining == 1 || (remaining == 0 && !isDouble);
            return LastThrowBust ? m_VisitStartingScore : remaining;
        }

        void Finish(DartsWinner winner)
        {
            Winner = winner;
            Phase = DartsPhase.Won;
            PlayerRemaining = 0;
            BotRemaining = 0;
        }

        /// <summary>Scores coordinates in meters on the face as viewed by the player, with +X right and +Y up.</summary>
        public static int ScoreHit(Vector2 hit) => ScoreHit(hit, out _);

        static int ScoreHit(Vector2 hit, out bool isDouble)
        {
            isDouble = false;
            float distanceSquared = hit.sqrMagnitude;
            if (float.IsNaN(distanceSquared) || distanceSquared > BoardRadius * BoardRadius)
                return 0;
            if (distanceSquared <= SquaredRadius(InnerBullRatio))
            {
                isDouble = true;
                return 50;
            }
            if (distanceSquared <= SquaredRadius(OuterBullRatio))
                return 25;

            float clockwiseAngle = Mathf.Atan2(hit.x, hit.y) * Mathf.Rad2Deg;
            float shiftedAngle = Mathf.Repeat(clockwiseAngle + SectorDegrees * .5f, 360f);
            int sector = Mathf.FloorToInt(shiftedAngle / SectorDegrees) % SectorCount;
            int number = s_SectorNumbers[sector];
            if (distanceSquared >= SquaredRadius(DoubleInnerRatio))
            {
                isDouble = true;
                return 2 * number;
            }
            if (distanceSquared >= SquaredRadius(TripleInnerRatio) && distanceSquared <= SquaredRadius(TripleOuterRatio))
                return 3 * number;

            return number;
        }

        static float SquaredRadius(float ratio)
        {
            float radius = BoardRadius * ratio;
            return radius * radius;
        }
    }
}

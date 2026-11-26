using System;
using UnityEngine;
using Random = System.Random;

namespace CasinoAR
{
    public enum DartsBotDifficulty
    {
        Easy,
        Medium,
        Hard
    }

    /// <summary>Chooses a checkout or setup shot, then applies difficulty-dependent aim error.</summary>
    public static class DartsBot
    {
        const int MaximumCheckout = 170;

        enum Ring
        {
            Single,
            Double,
            Triple,
            OuterBull,
            InnerBull
        }

        readonly struct Target
        {
            public int Sector { get; }
            public Ring Ring { get; }
            public bool IsDouble => Ring == Ring.Double || Ring == Ring.InnerBull;
            public int Points => Ring switch
            {
                Ring.InnerBull => 50,
                Ring.OuterBull => 25,
                Ring.Triple => 3 * DartsRound.SectorNumbers[Sector],
                Ring.Double => 2 * DartsRound.SectorNumbers[Sector],
                _ => DartsRound.SectorNumbers[Sector]
            };

            public Target(int sector, Ring ring)
            {
                Sector = sector;
                Ring = ring;
            }
        }

        static readonly int[] s_PreferredDoubles =
        {
            40, 32, 36, 24, 20, 16, 12, 8, 4, 2, 38, 34, 30, 28, 26, 22, 18, 14, 10, 6, 50
        };
        static readonly Target[] s_Targets = BuildTargets();
        static readonly Target?[,] s_Checkouts = BuildCheckouts();

        public static Vector2? ChooseHit(int score, int remainingDarts, DartsBotDifficulty difficulty, Random random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (score < 2 || remainingDarts < 1)
                return null;

            Target intended = ChooseTarget(score, Math.Min(remainingDarts, DartsRound.MaxDarts));
            (double accuracy, double missChance) = difficulty switch
            {
                DartsBotDifficulty.Easy => (.35d, .25d),
                DartsBotDifficulty.Hard => (.85d, .08d),
                _ => (.60d, .16d)
            };
            if (random.NextDouble() < accuracy)
                return PointIn(intended, random);
            if (random.NextDouble() < missChance)
                return null;

            return ImperfectHit(intended, random);
        }

        static Target ChooseTarget(int score, int remainingDarts)
        {
            if (score <= MaximumCheckout && s_Checkouts[remainingDarts, score] is Target checkout)
                return checkout;

            if (score <= 100)
            {
                foreach (int preferred in s_PreferredDoubles)
                    if (TryFindSetup(score - preferred, out var setup))
                        return setup;
            }

            foreach (Target target in s_Targets)
                if (score - target.Points >= 2)
                    return target;

            return s_Targets[s_Targets.Length - 1];
        }

        static bool TryFindSetup(int points, out Target setup)
        {
            foreach (Target target in s_Targets)
            {
                if (target.Points != points)
                    continue;

                setup = target;
                return true;
            }
            setup = default;
            return false;
        }

        static Target[] BuildTargets()
        {
            var targets = new Target[DartsRound.SectorCount * 3 + 2];
            for (int sector = 0; sector < DartsRound.SectorCount; sector++)
            {
                targets[sector * 3] = new Target(sector, Ring.Single);
                targets[sector * 3 + 1] = new Target(sector, Ring.Double);
                targets[sector * 3 + 2] = new Target(sector, Ring.Triple);
            }
            targets[targets.Length - 2] = new Target(0, Ring.OuterBull);
            targets[targets.Length - 1] = new Target(0, Ring.InnerBull);
            Array.Sort(targets, CompareTargets);
            return targets;
        }

        static int CompareTargets(Target first, Target second)
        {
            int byPoints = second.Points.CompareTo(first.Points);
            return byPoints != 0 ? byPoints : first.Ring.CompareTo(second.Ring);
        }

        static Target?[,] BuildCheckouts()
        {
            var routes = new Target?[DartsRound.MaxDarts + 1, MaximumCheckout + 1];
            foreach (Target target in s_Targets)
                if (target.IsDouble)
                    for (int darts = 1; darts <= DartsRound.MaxDarts; darts++)
                        routes[darts, target.Points] = target;

            for (int darts = 2; darts <= DartsRound.MaxDarts; darts++)
            {
                for (int score = 2; score <= MaximumCheckout; score++)
                {
                    if (routes[darts, score].HasValue)
                        continue;

                    foreach (Target target in s_Targets)
                    {
                        int remaining = score - target.Points;
                        if (remaining < 2 || !routes[darts - 1, remaining].HasValue)
                            continue;

                        routes[darts, score] = target;
                        break;
                    }
                }
            }
            return routes;
        }

        static Vector2 ImperfectHit(Target intended, Random random)
        {
            if (intended.Ring == Ring.InnerBull || intended.Ring == Ring.OuterBull)
            {
                if (random.NextDouble() < .5d)
                {
                    Ring otherBull = intended.Ring == Ring.InnerBull ? Ring.OuterBull : Ring.InnerBull;
                    return PointIn(new Target(0, otherBull), random);
                }
                return Polar(.12f + (float)random.NextDouble() * .15f, (float)random.NextDouble() * 360f);
            }

            bool wrongRing = random.NextDouble() < (intended.Ring == Ring.Single ? .2d : .65d);
            if (wrongRing)
            {
                Ring ring = intended.Ring == Ring.Single ? Ring.Triple : Ring.Single;
                return PointIn(new Target(intended.Sector, ring), random);
            }

            int direction = random.NextDouble() < .5d ? -1 : 1;
            int neighbor = (intended.Sector + direction + DartsRound.SectorCount) % DartsRound.SectorCount;
            return PointIn(new Target(neighbor, intended.Ring), random);
        }

        static Vector2 PointIn(Target target, Random random)
        {
            (float inner, float outer) = target.Ring switch
            {
                Ring.Double => (DartsRound.DoubleInnerRatio, 1f),
                Ring.Triple => (DartsRound.TripleInnerRatio, DartsRound.TripleOuterRatio),
                Ring.OuterBull => (DartsRound.InnerBullRatio, DartsRound.OuterBullRatio),
                Ring.InnerBull => (0f, DartsRound.InnerBullRatio),
                _ => (DartsRound.TripleOuterRatio, DartsRound.DoubleInnerRatio)
            };
            float radius = Mathf.Lerp(inner, outer, .2f + (float)random.NextDouble() * .6f);
            float angle = target.Ring == Ring.InnerBull || target.Ring == Ring.OuterBull
                ? (float)random.NextDouble() * 360f
                : target.Sector * (360f / DartsRound.SectorCount) + ((float)random.NextDouble() - .5f) * 8f;
            return Polar(radius, angle);
        }

        static Vector2 Polar(float radiusRatio, float angle)
        {
            float direction = angle * Mathf.Deg2Rad;
            float radius = radiusRatio * DartsRound.BoardRadius;
            return new Vector2(Mathf.Sin(direction) * radius, Mathf.Cos(direction) * radius);
        }
    }
}

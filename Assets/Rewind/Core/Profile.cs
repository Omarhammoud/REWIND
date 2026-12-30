using System;
using System.Collections.Generic;

namespace Rewind.Core
{
    /// <summary>Everything that is remembered between sessions. Plain fields, stored as JSON.</summary>
    [Serializable]
    public class Profile
    {
        public int Version = 1;
        public int Shards; // to spend

        // Records
        public int BestScore, BestMetres, BestStreak, BestMultiplier = 1;
        public int LongestRunWithoutShards; // metres

        // Lifetime totals
        public int Runs, Metres, Obstacles, Rewinds, ObstaclesUndone, Perfects, Clutches, ShardsCollected;
        public float SecondsPlayed, SecondsRewound;

        // Daily challenge
        public int DailyDay, DailyBest, DailyRuns, DailyDaysPlayed;

        public List<string> Milestones = new List<string>();
        public List<string> Owned = new List<string>();
        public List<string> Equipped = new List<string>(); // one id per cosmetic slot, "" for the default

        // Worded so that the default, false, is the normal setting.
        public bool MusicOff, SoundOff, VibrationOff, ReduceMotion;

        public int BestOnDay(int day) => DailyDay == day ? DailyBest : 0;

        public string EquippedIn(int slot) => slot < Equipped.Count ? Equipped[slot] : "";

        public void Equip(int slot, string id)
        {
            while (Equipped.Count <= slot) Equipped.Add("");
            Equipped[slot] = id;
        }

        public bool Owns(string id, int price) => price == 0 || Owned.Contains(id);

        public bool TryBuy(string id, int price)
        {
            if (Owns(id, price) || Shards < price) return false;
            Shards -= price;
            Owned.Add(id);
            return true;
        }
    }

    /// <summary>What one finished run contributed.</summary>
    public struct RunResult
    {
        public int Score, Metres, Shards, Obstacles, ObstaclesUndone, Perfects, Clutches, Rewinds, BestStreak, BestMultiplier;
        public float Seconds, SecondsRewound;
        public int Day; // 0 for a normal run, otherwise the daily challenge it belongs to
    }

    /// <summary>Counts the things a run does that rewinding does not take back.</summary>
    public sealed class RunTally
    {
        int _rewinds, _undone;
        float _seconds, _rewound;

        public void Reset()
        {
            _rewinds = _undone = 0;
            _seconds = _rewound = 0f;
        }

        public void Count(RunEvents events, bool rewinding)
        {
            _seconds += RunSimulation.TickDelta;
            if (rewinding) _rewound += RunSimulation.TickDelta;
            if ((events & RunEvents.RewindStarted) != 0) _rewinds++;
            if ((events & RunEvents.ObstacleUndone) != 0) _undone++;
        }

        public RunResult Finish(RunSimulation run, int day) => new RunResult
        {
            Score = run.Score, Metres = (int)run.BestY, Shards = run.State.Shards, Obstacles = run.State.ObstaclesPassed,
            Perfects = run.State.Perfects, Clutches = run.State.Clutches, BestStreak = run.BestStreak,
            BestMultiplier = run.Config.MultiplierFor(run.BestStreak),
            Rewinds = _rewinds, ObstaclesUndone = _undone, Seconds = _seconds, SecondsRewound = _rewound, Day = day
        };
    }

    public sealed class Milestone
    {
        public readonly string Id, Text;
        public readonly int Target, Reward;
        readonly Func<Profile, int> _progress;

        Milestone(string id, string text, int target, int reward, Func<Profile, int> progress)
        {
            Id = id; Text = text; Target = target; Reward = reward; _progress = progress;
        }

        public int Progress(Profile p) => Math.Min(Target, _progress(p));

        public static readonly Milestone[] All =
        {
            new Milestone("undo10", "REWIND THROUGH 10 OBSTACLES", 10, 20, p => p.ObstaclesUndone),
            new Milestone("clutch10", "10 CLUTCH SAVES", 10, 25, p => p.Clutches),
            new Milestone("perfect25", "25 PERFECT PASSES", 25, 30, p => p.Perfects),
            new Milestone("shards100", "COLLECT 100 SHARDS", 100, 40, p => p.ShardsCollected),
            new Milestone("empty100", "100 M WITHOUT A SHARD", 100, 40, p => p.LongestRunWithoutShards),
            new Milestone("dist500", "500 M IN ONE RUN", 500, 75, p => p.BestMetres),
            new Milestone("daily5", "PLAY 5 DAILY CHALLENGES", 5, 50, p => p.DailyDaysPlayed),
            new Milestone("mult10", "REACH A *10 MULTIPLIER", 10, 100, p => p.BestMultiplier),
            new Milestone("dist1000", "1000 M IN ONE RUN", 1000, 150, p => p.BestMetres),
        };
    }

    public static class Progression
    {
        /// <summary>Adds a run to the profile. Returns whether it set a record; fills newly reached milestones.</summary>
        public static bool Apply(Profile p, in RunResult r, List<Milestone> reached)
        {
            p.Runs++;
            p.Metres += r.Metres;
            p.Obstacles += r.Obstacles;
            p.Rewinds += r.Rewinds;
            p.ObstaclesUndone += r.ObstaclesUndone;
            p.Perfects += r.Perfects;
            p.Clutches += r.Clutches;
            p.Shards += r.Shards;
            p.ShardsCollected += r.Shards;
            p.SecondsPlayed += r.Seconds;
            p.SecondsRewound += r.SecondsRewound;
            p.BestMetres = Math.Max(p.BestMetres, r.Metres);
            p.BestStreak = Math.Max(p.BestStreak, r.BestStreak);
            p.BestMultiplier = Math.Max(p.BestMultiplier, r.BestMultiplier);
            if (r.Shards == 0) p.LongestRunWithoutShards = Math.Max(p.LongestRunWithoutShards, r.Metres);

            bool record;
            if (r.Day == 0)
            {
                record = r.Score > p.BestScore;
                if (record) p.BestScore = r.Score;
            }
            else
            {
                if (p.DailyDay != r.Day)
                {
                    p.DailyDay = r.Day;
                    p.DailyBest = p.DailyRuns = 0;
                    p.DailyDaysPlayed++;
                }
                p.DailyRuns++;
                record = r.Score > p.DailyBest;
                if (record) p.DailyBest = r.Score;
            }

            reached.Clear();
            foreach (Milestone m in Milestone.All)
            {
                if (p.Milestones.Contains(m.Id) || m.Progress(p) < m.Target) continue;
                p.Milestones.Add(m.Id);
                p.Shards += m.Reward;
                reached.Add(m);
            }
            return record;
        }
    }

    /// <summary>A way to play. Add one by deriving from this and offering it in the menu.</summary>
    public abstract class GameMode
    {
        /// <summary>Day of the daily challenge the current run belongs to, 0 for any other mode.</summary>
        public virtual int Day => 0;
        /// <summary>Called at the start of every run.</summary>
        public abstract uint NextSeed();
        public abstract int Best(Profile profile);
    }

    public sealed class ClassicMode : GameMode
    {
        uint _seed;
        public ClassicMode(uint seed) => _seed = seed;
        public override uint NextSeed() => ++_seed;
        public override int Best(Profile p) => p.BestScore;
    }

    /// <summary>One course per calendar day (UTC), the same for everyone.</summary>
    public sealed class DailyMode : GameMode
    {
        static readonly DateTime Epoch = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        readonly Func<DateTime> _now;
        int _day;

        public DailyMode(Func<DateTime> utcNow)
        {
            _now = utcNow;
            _day = DayOf(utcNow());
        }

        public static int DayOf(DateTime utc) => (int)(utc - Epoch).TotalDays;
        public static uint SeedOf(int day) => (uint)day * 2246822519u + 3266489917u;

        /// <summary>Fixed when a run starts, so playing past midnight still counts for the day it began.</summary>
        public override int Day => _day;
        public override uint NextSeed() => SeedOf(_day = DayOf(_now()));
        public override int Best(Profile p) => p.BestOnDay(_day);
    }
}

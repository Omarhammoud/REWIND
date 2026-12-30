using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rewind.Core;

namespace Rewind.Tests
{
    public class ProgressionTests
    {
        // Tests may run in parallel, so each thread gets its own list.
        [ThreadStatic] static List<Milestone> t_reached;
        static List<Milestone> _reached => t_reached ??= new List<Milestone>();

        [Test]
        public void Runs_add_up_and_records_only_rise()
        {
            var p = new Profile();
            Assert.IsTrue(Progression.Apply(p, new RunResult { Score = 300, Metres = 120, Shards = 7, BestStreak = 6 }, _reached));
            Assert.IsFalse(Progression.Apply(p, new RunResult { Score = 200, Metres = 90, Shards = 3, BestStreak = 2 }, _reached));
            Assert.AreEqual((2, 210, 120, 300, 10, 6), (p.Runs, p.Metres, p.BestMetres, p.BestScore, p.Shards, p.BestStreak));
        }

        [Test]
        public void Milestones_pay_once()
        {
            var p = new Profile();
            var run = new RunResult { Metres = 510, Shards = 1 };
            Progression.Apply(p, run, _reached);
            Assert.AreEqual("dist500", _reached.Single().Id);
            Assert.AreEqual(76, p.Shards);
            Progression.Apply(p, run, _reached);
            Assert.IsEmpty(_reached);
            Assert.AreEqual(77, p.Shards);
        }

        [Test]
        public void Every_milestone_can_be_reached_and_has_a_unique_id()
        {
            var p = new Profile();
            var all = new List<string>();
            for (int day = 1; day <= 5; day++)
            {
                Progression.Apply(p, new RunResult { Metres = 1000, Shards = day == 1 ? 0 : 50, Perfects = 5, Clutches = 2, ObstaclesUndone = 2, BestMultiplier = 10, Day = day }, _reached);
                all.AddRange(_reached.Select(m => m.Id));
            }
            CollectionAssert.AreEquivalent(Milestone.All.Select(m => m.Id), all);
            Assert.AreEqual(all.Count, all.Distinct().Count());
        }

        [Test]
        public void Daily_scores_are_separate_and_reset_each_day()
        {
            var p = new Profile { BestScore = 50 };
            Assert.IsTrue(Progression.Apply(p, new RunResult { Score = 900, Day = 10 }, _reached));
            Assert.AreEqual(50, p.BestScore);
            Assert.AreEqual(900, p.BestOnDay(10));
            Assert.AreEqual(0, p.BestOnDay(11));
            Progression.Apply(p, new RunResult { Score = 100, Day = 11 }, _reached);
            Assert.AreEqual((100, 1, 2), (p.DailyBest, p.DailyRuns, p.DailyDaysPlayed));
        }

        [Test]
        public void Daily_course_is_shared_within_a_day_and_changes_at_midnight_utc()
        {
            var now = new DateTime(2026, 12, 28, 23, 59, 0, DateTimeKind.Utc);
            var mode = new DailyMode(() => now);
            uint first = mode.NextSeed();
            Assert.AreEqual(first, new DailyMode(() => now.AddHours(-23)).NextSeed());
            int day = mode.Day;
            now = now.AddMinutes(2);
            Assert.AreEqual(day, mode.Day, "a run in progress keeps its day");
            Assert.AreNotEqual(first, mode.NextSeed());
            Assert.AreEqual(day + 1, mode.Day);

            var a = new ObstacleCourse(new SimConfig(), first);
            var b = new ObstacleCourse(new SimConfig(), first);
            for (int i = 0; i < 100; i++) Assert.AreEqual((a.Get(i).Kind, a.Get(i).Y, a.Get(i).Phase), (b.Get(i).Kind, b.Get(i).Y, b.Get(i).Phase));
        }

        [Test]
        public void Next_90_daily_courses_are_beatable([Values(0, 1, 2)] int month)
        {
            for (int day = 2553 + month * 30; day < 2583 + month * 30; day++)
            {
                var sim = new RunSimulation(new SimConfig(), DailyMode.SeedOf(day));
                var pilot = AutoPilot.Expert();
                while (!sim.IsDead && sim.BestY < 800f) sim.Tick(pilot.Decide(sim));
                Assert.GreaterOrEqual(sim.BestY, 800f, $"day {day}");
            }
        }

        [Test]
        public void Buying_costs_shards_once_and_needs_enough()
        {
            var p = new Profile { Shards = 100 };
            Assert.IsFalse(p.TryBuy("a", 101));
            Assert.IsTrue(p.TryBuy("a", 60));
            Assert.IsFalse(p.TryBuy("a", 40), "already owned");
            Assert.AreEqual(40, p.Shards);
            Assert.IsTrue(p.Owns("a", 60));
            Assert.IsTrue(p.Owns("free", 0));
            p.Equip(2, "a");
            Assert.AreEqual(("", "a", ""), (p.EquippedIn(0), p.EquippedIn(2), p.EquippedIn(3)));
        }

        [Test]
        public void Perfect_passes_are_undone_by_rewinding()
        {
            var config = new SimConfig { PerfectWindow = 5f }; // everything counts as perfect
            var sim = new RunSimulation(config, 3);
            var pilot = AutoPilot.Expert();
            while (sim.State.Perfects < 2) sim.Tick(pilot.Decide(sim));
            for (int i = 0; i < 30; i++) sim.Tick(true);
            Assert.AreEqual(1, sim.State.Perfects);
        }
    }
}

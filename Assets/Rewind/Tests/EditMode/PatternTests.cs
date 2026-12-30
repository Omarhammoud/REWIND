using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rewind.Core;

namespace Rewind.Tests
{
    public class PatternTests
    {
        static IEnumerable<string> Names => PatternLibrary.CreateDefault().Select(p => p.Name);

        static ObstaclePattern Pattern(string name) => PatternLibrary.CreateDefault().First(p => p.Name == name);

        /// <summary>All kinds known from the start, full difficulty.</summary>
        static SimConfig Hard() => new SimConfig { UnlockAt = new float[ObstacleCourse.KindCount], DifficultyDistance = 1f };

        /// <summary>First obstacle index where the pattern begins, given that it is the whole library.</summary>
        static int FirstUse(ObstacleCourse course)
        {
            int i = 1;
            while (course.GetPattern(i) == null) i++;
            return i;
        }

        [Test]
        public void Default_patterns_follow_the_rules_and_have_unique_names()
        {
            foreach (var p in PatternLibrary.CreateDefault()) Assert.IsNull(p.Problem(), p.Name);
            Assert.AreEqual(Names.Count(), Names.Distinct().Count());
        }

        [Test]
        public void Broken_patterns_are_rejected_with_a_reason()
        {
            var tight = new ObstaclePattern { Steps = new[] { new PatternStep(), new PatternStep { Space = 0.4f } } };
            StringAssert.Contains("Flow", tight.Problem());
            Assert.Throws<ArgumentException>(() => new ObstacleCourse(new SimConfig(), 1, new[] { tight }));
            Assert.IsNotNull(new ObstaclePattern { Steps = new PatternStep[0] }.Problem());
        }

        [TestCaseSource(nameof(Names))]
        public void Pattern_is_beatable_back_to_back_at_full_difficulty(string name)
        {
            Assert.IsNull(PatternTrial.FindProblem(new SimConfig(), Pattern(name), 8));
        }

        [Test]
        public void Trial_notices_an_impossible_pattern()
        {
            var config = new SimConfig { SliderGapHard = 0.1f, SliderGapEasy = 0.1f };
            Assert.IsNotNull(PatternTrial.FindProblem(config, Pattern("Gate"), 1));
        }

        [Test]
        public void Placing_an_obstacle_is_too_quick_to_cause_a_hitch()
        {
            var course = new ObstacleCourse(new SimConfig(), 5);
            course.Get(200); // warm up
            var times = new List<double>();
            var watch = new System.Diagnostics.Stopwatch();
            for (int i = 201; i < 1200; i++)
            {
                watch.Restart();
                course.Get(i);
                times.Add(watch.Elapsed.TotalMilliseconds);
            }
            times.Sort();
            TestContext.WriteLine($"carry: placement median {times[500]:0.00} ms, 99th percentile {times[989]:0.00} ms");
            Assert.Less(times[989], 5); // the single worst sample measures the machine, not the code
        }

        /// <summary>Share of entries that clear step 1 and then also clear step 2 without any rewind.</summary>
        static float CarriedThrough(ObstacleCourse course, SimConfig config, int index)
        {
            Obstacle a = course.Get(index), b = course.Get(index + 1);
            int through = 0, both = 0;
            for (int k = 0; k < 200; k++)
            {
                double time = 100 + k * 0.05;
                var orb = new OrbState { Y = a.Bottom - 1f, VelY = config.CruiseSpeed };
                if (!Forecast.Clears(config, a, orb, time, 1f, config.OrbRadius)) continue;
                through++;
                orb.Y = b.Bottom - 1f;
                if (Forecast.Clears(config, b, orb, time + (b.Bottom - a.Bottom) / config.CruiseSpeed, 1f, config.OrbRadius)) both++;
            }
            return both / (float)through;
        }

        [Test]
        public void Break_forces_a_rewind_and_flow_rewards_good_timing()
        {
            foreach (var pattern in PatternLibrary.CreateDefault().Where(p => p.Steps.Length > 1))
            {
                pattern.MinDistance = 0f;
                float sum = 0f;
                for (uint seed = 1; seed <= 10; seed++)
                {
                    SimConfig config = Hard();
                    var course = new ObstacleCourse(config, seed, new[] { pattern });
                    sum += CarriedThrough(course, config, FirstUse(course)) / 10f;
                }
                TestContext.WriteLine($"{pattern.Name}: {pattern.Steps[1].Sync}, {sum * 100:0}% of good entries carry through step 2");
                if (pattern.Steps[1].Sync == StepSync.Break) Assert.Less(sum, 0.2f, pattern.Name);
                else Assert.Greater(sum, 0.5f, pattern.Name);
            }
        }

        [Test]
        public void A_run_uses_the_whole_library_without_repeating_itself()
        {
            var used = new HashSet<string>();
            for (uint seed = 1; seed <= 20; seed++)
            {
                var config = new SimConfig();
                var course = new ObstacleCourse(config, seed);
                ObstaclePattern previous = null;
                int stepsLeft = 0;
                for (int i = 0; i < 250; i++)
                {
                    ObstaclePattern p = course.GetPattern(i);
                    if (p == null) { stepsLeft = 0; continue; }
                    if (stepsLeft > 0) { Assert.AreSame(previous, p); stepsLeft--; continue; }
                    // Early on there may be too few patterns to choose from.
                    if (course.Get(i).Y > 100f) Assert.AreNotSame(previous, p, $"seed {seed} repeats {p.Name}");
                    Assert.GreaterOrEqual(course.Get(i).Y, p.MinDistance);
                    used.Add(p.Name);
                    previous = p;
                    stepsLeft = p.Steps.Length - 1;
                }
            }
            CollectionAssert.IsEmpty(Names.Except(used));
        }

        [Test]
        public void Intensity_climbs_over_a_run_but_leaves_room_to_breathe()
        {
            var bands = new List<int>[5];
            for (int b = 0; b < 5; b++) bands[b] = new List<int>();
            for (uint seed = 1; seed <= 60; seed++)
            {
                var course = new ObstacleCourse(new SimConfig(), seed);
                for (int i = 0; course.Get(i).Y < 1000f; i++)
                    if (course.GetPattern(i) != null) bands[(int)(course.Get(i).Y / 200f)].Add(course.GetPattern(i).Intensity);
            }
            for (int b = 0; b < 5; b++)
            {
                TestContext.WriteLine($"{b * 200}-{b * 200 + 200} m: average intensity {bands[b].Average():0.0}, calm share {bands[b].Count(x => x <= 2) * 100 / bands[b].Count}%");
                if (b > 0) Assert.Greater(bands[b].Average(), bands[b - 1].Average());
                Assert.Greater(bands[b].Count(x => x <= 2), 0);
            }
        }

        [Test]
        public void Expert_can_play_far_beyond_the_hardest_point([Values(0, 1, 2, 3)] int batch)
        {
            for (uint seed = 1; seed <= 8; seed++)
            {
                var sim = new RunSimulation(new SimConfig(), (uint)(1000 + batch * 8 + seed));
                var pilot = AutoPilot.Expert();
                while (!sim.IsDead && sim.BestY < 3000f && sim.HazardTime < 3000) sim.Tick(pilot.Decide(sim));
                Assert.GreaterOrEqual(sim.BestY, 3000f, $"seed {1000 + batch * 8 + seed}: {sim.Course.GetPattern(sim.State.ObstaclesPassed)?.Name}, energy {sim.Energy:0.00}");
            }
        }

        [Test]
        public void Report_which_patterns_end_imperfect_runs()
        {
            var met = new Dictionary<string, int>();
            var fatal = new Dictionary<string, int>();
            for (uint seed = 1; seed <= 150; seed++)
            {
                var sim = new RunSimulation(new SimConfig(), seed);
                var pilot = new AutoPilot(0.2f, (int)seed);
                for (int t = 0; t < 120 * 400 && !sim.IsDead; t++)
                    if ((sim.Tick(pilot.Decide(sim)) & RunEvents.ObstaclePassed) != 0) Count(met, sim, -1);
                if (sim.IsDead) { Count(fatal, sim, 0); Count(met, sim, 0); }
            }
            foreach (var pair in met.OrderByDescending(m => fatal.GetValueOrDefault(m.Key) / (float)m.Value))
                TestContext.WriteLine($"risk {fatal.GetValueOrDefault(pair.Key) * 100f / pair.Value:0.0}% per obstacle: {pair.Key} (met {pair.Value})");

            static void Count(Dictionary<string, int> d, RunSimulation sim, int offset)
            {
                var p = sim.Course.GetPattern(sim.State.ObstaclesPassed + offset);
                string key = p == null ? "(first meeting)" : p.Intensity + " " + p.Name;
                d[key] = d.GetValueOrDefault(key) + 1;
            }
        }
    }
}

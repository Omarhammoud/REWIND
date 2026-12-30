using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rewind.Core;

namespace Rewind.Tests
{
    public class SimulationTests
    {
        /// <summary>A course whose first gate is too far away to matter.</summary>
        static SimConfig OpenShaft() => new SimConfig { FirstObstacleY = 100000f, EnergySeconds = 1000f, WeaveStart = 2f, WeaveFadeIn = 5f };

        static void Run(RunSimulation sim, float seconds, bool held)
        {
            for (int i = 0; i < (int)Math.Round(seconds / RunSimulation.TickDelta); i++) sim.Tick(held);
        }

        [Test]
        public void Rewind_retraces_the_recorded_path_and_velocity()
        {
            var sim = new RunSimulation(OpenShaft(), 1);
            var path = new List<OrbState> { sim.State };
            for (int i = 0; i < 420; i++) { sim.Tick(false); path.Add(sim.State); }

            int checkedSamples = 0;
            while (true)
            {
                var e = sim.Tick(true);
                OrbState s = sim.State;
                int hi = path.FindIndex(p => p.Time >= s.Time);
                OrbState b = path[hi], a = path[Math.Max(0, hi - 1)];
                float t = b.Time > a.Time ? (s.Time - a.Time) / (b.Time - a.Time) : 1f;
                OrbState expected = OrbState.Lerp(a, b, t);
                Assert.AreEqual(expected.X, s.X, 0.002f);
                Assert.AreEqual(expected.Y, s.Y, 0.002f);
                Assert.AreEqual(expected.VelY, s.VelY, 0.01f);
                checkedSamples++;
                if ((e & RunEvents.HistoryExhausted) != 0) break;
            }
            Assert.Greater(checkedSamples, 200);
        }

        [Test]
        public void Resuming_after_rewind_follows_the_same_path()
        {
            var sim = new RunSimulation(OpenShaft(), 1);
            var reference = new RunSimulation(OpenShaft(), 1);
            Run(sim, 3f, false);
            Run(sim, 1f, true);
            Run(sim, 2f, false);
            while (reference.State.Y < sim.State.Y) reference.Tick(false);
            Assert.AreEqual(reference.State.VelY, sim.State.VelY, 0.01f);
            Assert.AreEqual(reference.State.Time, sim.State.Time, 0.02f);
        }

        [Test]
        public void Input_acts_on_the_next_tick_in_both_directions()
        {
            var sim = new RunSimulation(OpenShaft(), 1);
            Run(sim, 2f, false);
            float y = sim.State.Y;
            sim.Tick(true);
            Assert.Less(sim.State.Y, y, "must already be moving back on the first held tick");
            Run(sim, 0.5f, true);
            y = sim.State.Y;
            sim.Tick(false);
            Assert.Greater(sim.State.Y, y, "must already be moving forward on the first released tick");
        }

        [Test]
        public void Cannot_rewind_past_recorded_history_or_hover_there()
        {
            var config = OpenShaft();
            var sim = new RunSimulation(config, 1);
            Run(sim, 10f, false);
            float before = sim.State.Time;
            float earliest = before;
            for (int i = 0; i < 120 * 6; i++) { sim.Tick(true); earliest = Math.Min(earliest, sim.State.Time); }
            Assert.AreEqual(config.MaxHistory, before - earliest, 0.05f);
            Assert.IsFalse(sim.IsRewinding, "holding on must not stall time");
            Assert.Greater(sim.State.Time, earliest + 1f);
        }

        [Test]
        public void Hazards_that_reverse_in_lockstep_would_make_rewinding_pointless()
        {
            // Design proof: why hazards are anchored. Same seed, same press, two hazard clocks.
            float ArrivalPhaseShift(float hazardRate)
            {
                var c = OpenShaft();
                c.HazardRateWhileRewinding = hazardRate;
                c.RewindRamp = 0f; c.ResumeRamp = 0f;
                var sim = new RunSimulation(c, 1);
                Run(sim, 3f, false); Run(sim, 1f, true); Run(sim, 2f, false);
                return (float)(sim.HazardTime - sim.State.Time);
            }
            Assert.AreEqual(0f, ArrivalPhaseShift(-1.7f), 0.03f);
            Assert.AreEqual(2.7f, ArrivalPhaseShift(1f), 0.03f);
        }

        [Test]
        public void Progress_is_undone_by_rewinding()
        {
            var sim = new RunSimulation(Only(ObstacleKind.Slider, new SimConfig { SliderGapEasy = 50f, SliderGapHard = 50f }), 3);
            while (sim.State.ObstaclesPassed < 2) sim.Tick(false);
            RunEvents seen = RunEvents.None;
            for (int i = 0; i < 60; i++) seen |= sim.Tick(true);
            Assert.AreEqual(1, sim.State.ObstaclesPassed);
            Assert.IsTrue((seen & RunEvents.ObstacleUndone) != 0);
        }

        [Test]
        public void Doing_nothing_dies_at_the_first_gate()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var sim = new RunSimulation(new SimConfig(), seed);
                for (int i = 0; i < 1200 && !sim.IsDead; i++) sim.Tick(false);
                Assert.IsTrue(sim.IsDead, $"seed {seed}");
                Assert.AreEqual(0, sim.State.ObstaclesPassed, $"seed {seed}");
            }
        }

        [Test]
        public void Orb_never_dies_while_rewinding_and_never_resumes_into_a_wall()
        {
            // Mash the input at random. Every death must happen while moving forward, and never
            // on the very tick the finger lifts.
            var random = new Random(5);
            int deaths = 0;
            for (uint seed = 1; seed <= 400; seed++)
            {
                var sim = new RunSimulation(new SimConfig(), seed);
                bool held = false; int left = 0;
                for (int i = 0; i < 120 * 60 && !sim.IsDead; i++)
                {
                    if (left-- <= 0) { held = !held; left = random.Next(1, held ? 90 : 200); }
                    var e = sim.Tick(held);
                    if ((e & RunEvents.Died) == 0) continue;
                    deaths++;
                    Assert.IsFalse(sim.IsRewinding);
                    Assert.AreEqual(RunEvents.None, e & RunEvents.RewindEnded, $"seed {seed} died on release");
                }
            }
            Assert.Greater(deaths, 100);
        }

        [Test]
        public void Tapping_cannot_smuggle_the_orb_through_a_shut_gate()
        {
            var c = new SimConfig { SliderGapEasy = 0.01f, SliderGapHard = 0.01f };
            for (int on = 1; on < 12; on++)
            for (int off = 1; off < 12; off++)
            {
                var sim = new RunSimulation(c, 1);
                for (int i = 0; i < 120 * 20 && !sim.IsDead; i++)
                {
                    bool near = sim.State.Y > c.FirstObstacleY - 1.2f;
                    sim.Tick(near && i % (on + off) < on);
                    Assert.AreEqual(0, sim.State.ObstaclesPassed, $"slipped through with {on} on / {off} off");
                }
            }
        }

        static SimConfig Only(ObstacleKind kind, SimConfig config = null)
        {
            config ??= new SimConfig();
            for (int i = 0; i < config.UnlockAt.Length; i++) config.UnlockAt[i] = i == (int)kind ? 0f : float.MaxValue;
            return config;
        }

        static RunSimulation PlayPerfectly(SimConfig config, uint seed, int obstacles)
        {
            var sim = new RunSimulation(config, seed);
            var pilot = AutoPilot.Expert();
            for (int t = 0; t < 120 * 1200 && !sim.IsDead && sim.State.ObstaclesPassed < obstacles; t++) sim.Tick(pilot.Decide(sim));
            return sim;
        }

        [Test]
        public void Every_course_is_beatable_on_the_energy_available([Values(0, 1, 2, 3)] int batch)
        {
            for (uint seed = 1; seed <= 25; seed++)
            {
                var sim = PlayPerfectly(new SimConfig(), (uint)batch * 25 + seed, 100);
                Assert.AreEqual(100, sim.State.ObstaclesPassed,
                    $"seed {batch * 25 + seed}: {sim.Course.Get(sim.State.ObstaclesPassed).Kind} at {sim.State.Y:0} m, energy {sim.Energy:0.00}");
            }
        }

        [Test]
        public void Every_kind_is_beatable_at_full_difficulty([Values] ObstacleKind kind)
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                SimConfig config = Only(kind);
                config.DifficultyDistance = 1f;
                var sim = PlayPerfectly(config, seed, 40);
                Assert.AreEqual(40, sim.State.ObstaclesPassed, $"seed {seed}, energy {sim.Energy:0.00}");
            }
        }

        [Test]
        public void Every_kind_is_a_real_obstacle_with_a_humane_opening([Values] ObstacleKind kind, [Values(1f, 100000f)] float difficultyDistance)
        {
            // Slide the arrival moment through one cycle and measure when the orb gets through.
            SimConfig config = Only(kind);
            config.DifficultyDistance = difficultyDistance;
            float shortest = float.MaxValue, open = 0f;
            int samples = 0;
            var course = new ObstacleCourse(config, 11);
            for (int i = 1; i <= 25; i++)
            {
                Obstacle o = course.Get(i);
                var start = new OrbState { Y = o.Bottom - 1f, VelY = config.CruiseSpeed };
                const float dt = 0.01f;
                float longest = 0f, run = 0f;
                for (float t = 0f; t < 2f * o.Period; t += dt)
                {
                    bool clears = Forecast.Clears(config, o, start, t, 1f, config.OrbRadius);
                    run = clears ? run + dt : 0f;
                    longest = Math.Max(longest, run);
                    if (clears) open += 1f;
                    samples++;
                }
                shortest = Math.Min(shortest, longest);
            }
            open /= samples;
            TestContext.WriteLine($"{kind} (hard={difficultyDistance == 1f}): opening {shortest * 1000:0} ms, passable {open * 100:0}% of the time");
            Assert.Greater(shortest, 0.25f);
            Assert.Less(open, 0.75f, "a gate that is nearly always open is not a challenge");
        }

        [Test]
        public void Kinds_appear_gradually_and_all_of_them_turn_up()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var config = new SimConfig();
                var course = new ObstacleCourse(config, seed);
                int seen = 0;
                for (int i = 0; i < 60; i++)
                {
                    Obstacle o = course.Get(i);
                    seen |= 1 << (int)o.Kind;
                    Assert.GreaterOrEqual(o.Y, config.UnlockAt[(int)o.Kind]);
                    if (i > 0) Assert.GreaterOrEqual(o.Bottom - course.Get(i - 1).Top, config.ClearSpaceHard * 0.3f);
                }
                Assert.AreEqual((1 << ObstacleCourse.KindCount) - 1, seen, $"seed {seed}");
            }
        }

        [Test]
        public void Energy_drains_while_rewinding_and_refills_while_moving()
        {
            var config = OpenShaft();
            config.EnergySeconds = 2f;
            var sim = new RunSimulation(config, 1);
            Run(sim, 4f, false);
            Assert.AreEqual(1f, sim.Energy, 0.001f);
            Run(sim, 1f, true);
            Assert.AreEqual(0.5f, sim.Energy, 0.01f);
            Run(sim, 1.75f, false);
            Assert.AreEqual(0.5f + 1.67f / config.EnergyRefill, sim.Energy, 0.02f);
        }

        [Test]
        public void Running_dry_ends_the_rewind_and_the_streak()
        {
            var config = Only(ObstacleKind.Slider, new SimConfig { SliderGapEasy = 50f, SliderGapHard = 50f, EnergySeconds = 0.5f, MaxHistory = 6f });
            var sim = new RunSimulation(config, 3);
            while (sim.State.ObstaclesPassed < 5) sim.Tick(false);
            Assert.AreEqual(3, sim.Multiplier);
            RunEvents seen = RunEvents.None;
            for (int i = 0; i < 90; i++) seen |= sim.Tick(true);
            Assert.IsTrue((seen & RunEvents.EnergyEmpty) != 0);
            Assert.IsFalse(sim.IsRewinding);
            Assert.AreEqual(1, sim.Multiplier);
        }

        [Test]
        public void Rewinding_over_and_over_cannot_stall_forever()
        {
            var sim = new RunSimulation(OpenShaft(), 1);
            sim.Config.EnergySeconds = 2f;
            Run(sim, 5f, false);
            float line = sim.State.Y;
            float stalled = 0f;
            while (sim.State.Y < line + 3f && stalled < 120f)
            {
                sim.Tick(sim.State.Y > line - 1f || (sim.IsRewinding && sim.State.Y > line - 3f));
                stalled += RunSimulation.TickDelta;
            }
            TestContext.WriteLine($"longest stall {stalled:0.0}s");
            Assert.Less(stalled, 25f);
        }

        [Test]
        public void Shards_and_points_are_undone_by_rewinding_and_can_be_earned_again()
        {
            var config = Only(ObstacleKind.Slider, new SimConfig { SliderGapEasy = 50f, SliderGapHard = 50f, ShardRadius = 3f });
            var sim = new RunSimulation(config, 3);
            RunEvents e;
            do { e = sim.Tick(false); } while ((e & RunEvents.ShardCollected) == 0);
            int shards = sim.State.Shards, points = sim.State.Points, award = sim.LastAward;
            Assert.Greater(shards, 0);
            do { e = sim.Tick(true); } while ((e & RunEvents.ShardUndone) == 0);
            Assert.AreEqual(0, sim.State.Shards);
            Assert.AreEqual(points - award, sim.State.Points);
            do { e = sim.Tick(false); } while ((e & RunEvents.ShardCollected) == 0);
            Assert.AreEqual(shards, sim.State.Shards);
            Assert.AreEqual(points, sim.State.Points);
        }

        [Test]
        public void Multiplier_follows_the_streak()
        {
            var c = new SimConfig();
            Assert.AreEqual(1, c.MultiplierFor(2));
            Assert.AreEqual(2, c.MultiplierFor(3));
            Assert.AreEqual(3, c.MultiplierFor(5));
            Assert.AreEqual(10, c.MultiplierFor(26));
            Assert.AreEqual(10, c.MultiplierFor(500));
        }

        [Test]
        public void Last_instant_rewinds_count_as_clutch_but_early_ones_do_not()
        {
            bool Clutch(float distance)
            {
                var sim = new RunSimulation(new SimConfig(), 9);
                Obstacle first = sim.Course.Get(0);
                while (sim.State.Y < first.Bottom - distance) sim.Tick(false);
                var pilot = new AutoPilot();
                bool forced = true, clutch = false;
                while (!sim.IsDead && sim.State.ObstaclesPassed == 0)
                {
                    bool held = pilot.Decide(sim);
                    clutch |= (sim.Tick(forced || held) & RunEvents.Clutch) != 0;
                    forced = false;
                }
                return clutch;
            }
            Assert.IsTrue(Clutch(0.6f));
            Assert.IsFalse(Clutch(3f));
        }

        [Test]
        public void Same_seed_and_inputs_give_the_same_run()
        {
            RunSimulation Play()
            {
                var sim = new RunSimulation(new SimConfig(), 42);
                for (int i = 0; i < 3000; i++) sim.Tick(i % 200 > 150);
                return sim;
            }
            RunSimulation a = Play(), b = Play();
            Assert.AreEqual(a.State.Y, b.State.Y);
            Assert.AreEqual(a.HazardTime, b.HazardTime);
        }

        [Test]
        public void Ticking_does_not_allocate()
        {
            var sim = new RunSimulation(new SimConfig(), 7);
            var pilot = new AutoPilot();
            for (int i = 0; i < 2000; i++) sim.Tick(pilot.Decide(sim));
            // The runtime itself may allocate once (JIT), so a clean window proves the point:
            // a leak in Tick would show up in every one of them.
            long least = long.MaxValue;
            for (int window = 0; window < 5; window++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 5000; i++) sim.Tick(pilot.Decide(sim));
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            Assert.IsFalse(sim.IsDead);
            Assert.AreEqual(0, least);
        }

        [Test]
        public void Report_difficulty_for_imperfect_players()
        {
            foreach (float error in new[] { 0.08f, 0.15f, 0.25f, 0.35f })
            {
                var passed = new List<int>();
                var killers = new int[ObstacleCourse.KindCount];
                float points = 0f, metres = 0f, shards = 0f;
                for (uint seed = 1; seed <= 60; seed++)
                {
                    var sim = new RunSimulation(new SimConfig(), seed);
                    var pilot = new AutoPilot(error, (int)seed);
                    for (int t = 0; t < 120 * 600 && !sim.IsDead; t++) sim.Tick(pilot.Decide(sim));
                    passed.Add(sim.State.ObstaclesPassed);
                    killers[(int)sim.Course.Get(sim.State.ObstaclesPassed).Kind]++;
                    points += sim.State.Points / 60f; metres += sim.BestY / 60f; shards += sim.State.Shards / 60f;
                }
                passed.Sort();
                TestContext.WriteLine($"up to {error * 1000:0} ms late: obstacles p25={passed[15]} median={passed[30]} p75={passed[45]}; averages {metres:0} m + {points:0} points, {shards:0} shards; killers [{string.Join(" ", killers)}]");
            }
        }

        [Test]
        public void Doing_nothing_always_ends_in_a_crash()
        {
            // With and without one short rewind at the start, which gets past the first gate.
            foreach (float back in new[] { 0f, 1.2f })
            {
                int lucky = 0;
                float longest = 0f;
                for (uint seed = 1; seed <= 1000; seed++)
                {
                    var sim = new RunSimulation(new SimConfig(), seed);
                    while (!sim.IsDead && sim.State.Y < 4.2f) sim.Tick(false);
                    float target = sim.State.Y - back;
                    while (back > 0f && sim.State.Y > target) sim.Tick(true);
                    float played = 0f;
                    for (; !sim.IsDead && played < 90f; played += RunSimulation.TickDelta) sim.Tick(false);
                    Assert.IsTrue(sim.IsDead, $"seed {seed} survives 90 seconds untouched");
                    if (played > 10f) lucky++;
                    longest = System.Math.Max(longest, played);
                }
                TestContext.WriteLine($"average luck after rewinding {back} m: {lucky / 10f}% last over 10s, longest {longest:0.0}s");
            }
        }
    }
}

using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rewind.Core;

namespace Rewind.Tests
{
    public class SimulationTests
    {
        /// <summary>A course whose first gate is too far away to matter.</summary>
        static SimConfig OpenShaft() => new SimConfig { FirstGateY = 100000f, WeaveStart = 2f, WeaveFadeIn = 5f };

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
        public void Gate_progress_is_undone_by_rewinding()
        {
            var sim = new RunSimulation(new SimConfig { GapWidthEasy = 50f, GapWidthHard = 50f }, 3);
            while (sim.State.GatesPassed < 2) sim.Tick(false);
            RunEvents seen = RunEvents.None;
            for (int i = 0; i < 60; i++) seen |= sim.Tick(true);
            Assert.AreEqual(1, sim.State.GatesPassed);
            Assert.IsTrue((seen & RunEvents.GateUndone) != 0);
        }

        [Test]
        public void Doing_nothing_dies_at_the_first_gate()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var sim = new RunSimulation(new SimConfig(), seed);
                for (int i = 0; i < 1200 && !sim.IsDead; i++) sim.Tick(false);
                Assert.IsTrue(sim.IsDead, $"seed {seed}");
                Assert.AreEqual(0, sim.State.GatesPassed, $"seed {seed}");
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
            var c = new SimConfig { GapWidthEasy = 0.01f, GapWidthHard = 0.01f };
            for (int on = 1; on < 12; on++)
            for (int off = 1; off < 12; off++)
            {
                var sim = new RunSimulation(c, 1);
                for (int i = 0; i < 120 * 20 && !sim.IsDead; i++)
                {
                    bool near = sim.State.Y > c.FirstGateY - 1.2f;
                    sim.Tick(near && i % (on + off) < on);
                    Assert.AreEqual(0, sim.State.GatesPassed, $"slipped through with {on} on / {off} off");
                }
            }
        }

        [Test]
        public void Every_course_is_beatable()
        {
            for (uint seed = 1; seed <= 100; seed++)
            {
                var sim = new RunSimulation(new SimConfig(), seed);
                var pilot = new AutoPilot();
                int ticks = 0;
                while (!sim.IsDead && sim.State.GatesPassed < 100 && ticks++ < 120 * 1200) sim.Tick(pilot.Decide(sim));
                Assert.AreEqual(100, sim.State.GatesPassed, $"seed {seed} dead={sim.IsDead} y={sim.State.Y}");
            }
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
                var gates = new List<int>();
                for (uint seed = 1; seed <= 60; seed++)
                {
                    var sim = new RunSimulation(new SimConfig(), seed);
                    var pilot = new AutoPilot(error, (int)seed);
                    for (int t = 0; t < 120 * 600 && !sim.IsDead; t++) sim.Tick(pilot.Decide(sim));
                    gates.Add(sim.State.GatesPassed);
                }
                gates.Sort();
                TestContext.WriteLine($"up to {error * 1000:0} ms late: gates p25={gates[15]} median={gates[30]} p75={gates[45]}");
            }
        }
    }
}

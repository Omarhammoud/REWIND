namespace Rewind.Core
{
    /// <summary>
    /// Turns "is the screen held" into a signed time rate.
    /// Both directions snap to a standstill first and then ramp, so input acts on the very
    /// next tick and the orb never creeps forward after a press or backward after a release.
    /// </summary>
    public sealed class RewindController
    {
        readonly SimConfig _config;

        public RewindController(SimConfig config) => _config = config;

        public bool IsRewinding { get; private set; }
        /// <summary>World seconds per real second. 1 = normal, negative = rewinding.</summary>
        public float Rate { get; private set; }
        /// <summary>True after history or energy ran out; the finger must lift before rewinding again.</summary>
        public bool NeedsRelease { get; private set; }

        public void Reset()
        {
            IsRewinding = false;
            NeedsRelease = false;
            Rate = 1f;
        }

        /// <param name="mustKeepRewinding">Release is postponed while the orb is inside a barrier.</param>
        public void Tick(bool held, bool canStart, bool mustKeepRewinding, float dt)
        {
            if (!held) NeedsRelease = false;

            if (IsRewinding)
            {
                if ((!held || NeedsRelease) && !mustKeepRewinding) Stop();
            }
            else if (held && !NeedsRelease && canStart)
            {
                IsRewinding = true;
                Rate = 0f;
            }

            float target = IsRewinding ? -_config.RewindSpeed : 1f;
            float ramp = IsRewinding ? _config.RewindRamp / _config.RewindSpeed : _config.ResumeRamp;
            Rate = MoveTowards(Rate, target, ramp > 0f ? dt / ramp : float.MaxValue);
        }

        /// <summary>Ends the rewind as soon as the orb is clear of barriers.</summary>
        public void OutOfEnergy() => NeedsRelease = true;

        public void HistoryExhausted()
        {
            NeedsRelease = true;
            Stop();
        }

        void Stop()
        {
            IsRewinding = false;
            Rate = 0f;
        }

        public static float MoveTowards(float from, float to, float maxDelta)
        {
            float d = to - from;
            if (d > maxDelta) return from + maxDelta;
            if (d < -maxDelta) return from - maxDelta;
            return to;
        }
    }
}

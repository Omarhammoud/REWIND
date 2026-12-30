using System;

namespace Rewind.Core
{
    /// <summary>
    /// Fixed-size circular buffer of past states, ordered by world time.
    /// Recording and rewinding never allocate.
    /// </summary>
    public sealed class TimeHistoryRecorder
    {
        readonly OrbState[] _buffer;
        readonly float _maxSeconds;
        int _start;

        public TimeHistoryRecorder(int capacity, float maxSeconds)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
            _buffer = new OrbState[capacity];
            _maxSeconds = maxSeconds;
        }

        public int Count { get; private set; }
        public int Capacity => _buffer.Length;
        public OrbState Newest => this[Count - 1];
        public OrbState Oldest => this[0];
        public float Duration => Count < 2 ? 0f : Newest.Time - Oldest.Time;

        /// <summary>0 is the oldest sample, Count - 1 the newest.</summary>
        public OrbState this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return _buffer[(_start + index) % _buffer.Length];
            }
        }

        public void Reset(in OrbState initial)
        {
            _start = 0;
            Count = 1;
            _buffer[0] = initial;
        }

        public void Record(in OrbState state)
        {
            if (Count == _buffer.Length) DropOldest();
            _buffer[(_start + Count) % _buffer.Length] = state;
            Count++;
            while (Count > 2 && state.Time - this[1].Time >= _maxSeconds) DropOldest();
        }

        /// <summary>
        /// Moves back by <paramref name="seconds"/> of world time, discarding the undone future.
        /// Returns false when the end of recorded history was reached.
        /// </summary>
        public bool RewindBy(float seconds, out OrbState state)
        {
            float target = Newest.Time - seconds;
            if (Count < 2 || target <= Oldest.Time)
            {
                Count = 1;
                state = Oldest;
                return false;
            }
            while (this[Count - 2].Time >= target) Count--;
            OrbState a = this[Count - 2], b = this[Count - 1];
            float span = b.Time - a.Time;
            state = OrbState.Lerp(a, b, span > 0f ? (target - a.Time) / span : 0f);
            _buffer[(_start + Count - 1) % _buffer.Length] = state;
            return true;
        }

        /// <summary>State at a past world time, clamped to the recorded range.</summary>
        public OrbState SampleAt(float time)
        {
            int lo = 0, hi = Count - 1;
            if (time <= this[lo].Time) return this[lo];
            if (time >= this[hi].Time) return this[hi];
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (this[mid].Time <= time) lo = mid; else hi = mid;
            }
            OrbState a = this[lo], b = this[hi];
            float span = b.Time - a.Time;
            return OrbState.Lerp(a, b, span > 0f ? (time - a.Time) / span : 0f);
        }

        void DropOldest()
        {
            _start = (_start + 1) % _buffer.Length;
            Count--;
        }
    }
}

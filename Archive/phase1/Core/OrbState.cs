namespace Rewind.Core
{
    /// <summary>Everything that is restored when time runs backwards.</summary>
    public struct OrbState
    {
        public float Time;      // world time: runs backwards during a rewind
        public float X, Y;
        public float VelX, VelY;
        public int GatesPassed;

        public static OrbState Lerp(in OrbState a, in OrbState b, float t) => new OrbState
        {
            Time = a.Time + (b.Time - a.Time) * t,
            X = a.X + (b.X - a.X) * t,
            Y = a.Y + (b.Y - a.Y) * t,
            VelX = a.VelX + (b.VelX - a.VelX) * t,
            VelY = a.VelY + (b.VelY - a.VelY) * t,
            GatesPassed = t >= 1f ? b.GatesPassed : a.GatesPassed
        };
    }
}

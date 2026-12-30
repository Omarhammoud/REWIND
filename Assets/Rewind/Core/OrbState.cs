namespace Rewind.Core
{
    /// <summary>Everything that is restored when time runs backwards.</summary>
    public struct OrbState
    {
        public float Time;      // world time: runs backwards during a rewind
        public float X, Y;
        public float VelX, VelY;
        public int ObstaclesPassed;
        public int Points;          // everything earned apart from distance
        public int Shards;
        public int Perfects, Clutches;
        public ulong ShardsTaken;   // one bit per course slot, modulo 64

        public static OrbState Lerp(in OrbState a, in OrbState b, float t) => new OrbState
        {
            Time = a.Time + (b.Time - a.Time) * t,
            X = a.X + (b.X - a.X) * t,
            Y = a.Y + (b.Y - a.Y) * t,
            VelX = a.VelX + (b.VelX - a.VelX) * t,
            VelY = a.VelY + (b.VelY - a.VelY) * t,
            ObstaclesPassed = t >= 1f ? b.ObstaclesPassed : a.ObstaclesPassed,
            Points = t >= 1f ? b.Points : a.Points,
            Shards = t >= 1f ? b.Shards : a.Shards,
            Perfects = t >= 1f ? b.Perfects : a.Perfects,
            Clutches = t >= 1f ? b.Clutches : a.Clutches,
            ShardsTaken = t >= 1f ? b.ShardsTaken : a.ShardsTaken
        };
    }
}

using System;

namespace Turno0313
{
    // Six distinct terminals and three cables. A wrong cable never discards validated connections.
    public sealed class CableCircuit
    {
        public enum Result { Ignored, Wrong, Connected, Solved }
        public static readonly string[] Labels = { "FUENTE +", "RELÉ · salida", "TIMBRE · salida", "TIMBRE · entrada", "RELÉ · entrada", "RETORNO −" };
        static readonly int[] mates = { 4, 3, 5, 1, 0, 2 };
        readonly bool[] connected = new bool[6];
        public int Connections { get; private set; }
        public int Errors { get; private set; }
        public bool Solved => Connections == 3;
        public bool IsConnected(int terminal) => terminal >= 0 && terminal < 6 && connected[terminal];
        public int LastPenalty { get; private set; }
        public Result Connect(int a, int b)
        {
            LastPenalty = 0;
            if (Solved || a < 0 || b < 0 || a >= 6 || b >= 6 || a == b || connected[a] || connected[b]) return Result.Ignored;
            if (mates[a] != b)
            {
                Errors++; LastPenalty = Errors == 1 ? 0 : Errors == 2 ? 5 : 10;
                return Result.Wrong;
            }
            connected[a] = connected[b] = true; Connections++;
            return Solved ? Result.Solved : Result.Connected;
        }
        public void Reset() { Array.Clear(connected, 0, connected.Length); Connections = Errors = LastPenalty = 0; }
    }
}

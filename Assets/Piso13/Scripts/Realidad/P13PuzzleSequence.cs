using System;
using System.Collections.Generic;

namespace Piso13.Realidad
{
    public enum P13PuzzleColor { Azul, Rojo, Amarillo, Verde }
    public enum P13PuzzlePressResult { Accepted, Reset, Complete, Ignored, Invalid }

    /// <summary>El orden siempre es 1, 2, 3, 4; solo cambia la correspondencia de colores.</summary>
    public sealed class P13PuzzleSequence
    {
        public int NextRequiredNumber { get; private set; } = 1;
        public bool IsComplete => NextRequiredNumber > 4;
        public void Reset() { NextRequiredNumber = 1; }
        public P13PuzzlePressResult Press(int number)
        {
            if (number < 1 || number > 4) return P13PuzzlePressResult.Invalid;
            if (IsComplete) return P13PuzzlePressResult.Ignored;
            if (number != NextRequiredNumber)
            {
                Reset();
                return P13PuzzlePressResult.Reset;
            }
            NextRequiredNumber++;
            return IsComplete ? P13PuzzlePressResult.Complete : P13PuzzlePressResult.Accepted;
        }
        public static bool IsPermutation(IReadOnlyList<int> numbers)
        {
            if (numbers == null || numbers.Count != 4) return false;
            int mask = 0;
            for (int i = 0; i < numbers.Count; i++)
            {
                int n = numbers[i];
                if (n < 1 || n > 4 || (mask & (1 << n)) != 0) return false;
                mask |= 1 << n;
            }
            return mask == 30;
        }
    }
}

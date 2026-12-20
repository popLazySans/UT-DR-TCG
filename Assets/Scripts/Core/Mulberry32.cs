// Mulberry32.cs — bit-exact port of mulberry32() in engine.js so that
// GameEngine.CreateGame(seed) deals the same decks and picks the same first
// player as createGame({ seed }) in the web prototype.
namespace UTCG.Core
{
    public sealed class Mulberry32
    {
        private uint _a;

        public Mulberry32(uint seed) { _a = seed; }

        /// <summary>Returns a double in [0, 1), identical sequence to the JS version.</summary>
        public double NextDouble()
        {
            unchecked
            {
                _a += 0x6D2B79F5u;
                uint t = (_a ^ (_a >> 15)) * (1u | _a);
                t = (t + ((t ^ (t >> 7)) * (61u | t))) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>Math.floor(rnd() * n), as used by shuffle().</summary>
        public int NextInt(int n) => (int)System.Math.Floor(NextDouble() * n);
    }
}

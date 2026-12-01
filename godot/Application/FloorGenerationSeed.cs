namespace AbyssalLegacy.Application;

internal static class FloorGenerationSeed
{
    public static int Resolve(int worldSeed, int floor, int generation, int seedScheme)
    {
        if (seedScheme < 2) return unchecked(worldSeed ^ (generation * 0x1F123BB5));

        // Avalanche mixing avoids correlated floor layouts and zero-seed fallbacks.
        unchecked
        {
            uint value = (uint)worldSeed ^ 0x9E3779B9u;
            value ^= (uint)(floor + 1) * 0x85EBCA6Bu;
            value = (value ^ (value >> 16)) * 0x7FEB352Du;
            value ^= (uint)(generation + 1) * 0xC2B2AE35u;
            value = (value ^ (value >> 15)) * 0x846CA68Bu;
            value ^= value >> 16;
            int positive = (int)(value & 0x7FFFFFFFu);
            return positive == 0 ? 1 : positive;
        }
    }
}

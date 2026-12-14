using Sim.Core;

namespace Sim.Tests;

/// <summary>Helpers for tests that fill <see cref="SimScratch"/> by hand instead of running Production.</summary>
internal static class TestScratch
{
    /// <summary>
    /// Lists every establishment as active, as if Production had run with none idle, so the
    /// systems after it walk every establishment's orders (hand-written orders included).
    /// </summary>
    public static void MarkAllActive(SimState world)
    {
        int count = world.Establishments.Count;
        for (int e = 0; e < count; e++)
            world.Scratch.Active[e] = e;
        world.Scratch.ActiveCount = count;
    }
}

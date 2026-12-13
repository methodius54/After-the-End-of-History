using Sim.Core.Data;
using Sim.Scenario;

namespace Sim.Tests;

/// <summary>The game data from <c>data/</c>, loaded once and shared by every test. Read-only: don't modify it.</summary>
internal static class TestData
{
    public static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "data");
    public static readonly StaticData Static = StaticDataCompiler.Load(Directory);
}

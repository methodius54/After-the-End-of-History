using Sim.Core;

namespace Sim.Tests;

public class ArchitectureTests
{
    // Architecture rule 1: Sim.Core must not reference Unity.
    [Fact]
    public void SimCore_DoesNotReferenceUnity()
    {
        var references = typeof(SimAssembly).Assembly.GetReferencedAssemblies();

        foreach (var reference in references)
        {
            Assert.DoesNotContain("Unity", reference.Name ?? "", StringComparison.OrdinalIgnoreCase);
        }
    }
}

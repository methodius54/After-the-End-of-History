using Sim.Core;

namespace Sim.Tests;

public class UInt128MathTests
{
    [Fact]
    public void Divide128By64_RejectsDivisorAbove2To63()
    {
        // Above 2^63 the long division would need carry handling it doesn't have.
        Assert.Throws<ArgumentOutOfRangeException>(() => UInt128Math.Divide128By64(0, 1, (1UL << 63) + 1));
        Assert.Equal(1UL, UInt128Math.Divide128By64(0, 1UL << 63, 1UL << 63)); // 2^63 itself is allowed
    }
}

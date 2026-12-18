using System;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;
using Xunit;

namespace Sim.Tests;

/// <summary>
/// The test world's calibration (plan step 3.0, STOPGAP(SG-025)): employment, the labour share and
/// the services share of jobs near their targets and real-world anchors
/// (docs/data-sources/README.md), pops able to buy the needs basket, and nothing short on day 1.
/// </summary>
public class TestWorldCalibrationTests
{
    private static readonly StaticData Data = TestData.Static;

    [Theory]
    [InlineData(2037UL)]
    [InlineData(99UL)]
    [InlineData(123456789UL)]
    public void World_MeetsTheCalibrationTargets(ulong seed)
    {
        var world = TestWorldGenerator.Generate(Data, seed);
        int occupations = DataCounts.Occupations, buildings = Data.Buildings.Count;

        long people = 0;
        foreach (int size in world.Pops.Size)
            people += size;
        long employed = 0, inServices = 0;
        Fixed valueAdded = Fixed.Zero, wages = Fixed.Zero;
        for (int e = 0; e < world.Establishments.Count; e++)
        {
            int s = e / buildings, b = e % buildings;
            bool service = Data.Products.Kind[Data.Lines.Output[Data.Buildings.LineStart[b]]] == ProductKind.Service;
            for (int o = 0; o < occupations; o++)
            {
                int staff = world.Establishments.Staff[e * occupations + o];
                employed += staff;
                if (service)
                    inServices += staff;
                wages += world.States.Wage[s * occupations + o] * Fixed.FromInt(staff);
            }
            Fixed utilisation = Production.Utilisation(world, e);
            if (utilisation >= Fixed.Zero)
                valueAdded += Production.RunEstablishment(world, e, utilisation, default) * Fixed.FromInt(SimCalendar.TicksPerYear);
        }

        // World Bank: about 44% of the world's people work; services are half of all jobs.
        Assert.InRange(100 * employed / people, 40, 48);
        Assert.InRange(100 * inServices / employed, 45, 65);
        // OECD: compensation of employees about 53% of value added; the target is 55%.
        Assert.InRange((wages / valueAdded).Raw, Fixed.FromRatio(50, 100).Raw, Fixed.FromRatio(60, 100).Raw);

        // Working pops' wage income per head covers the needs basket (Appendix E, $1,456).
        long covered = 0, working = 0;
        for (int i = 0; i < world.Pops.Count; i++)
        {
            int o = world.Pops.Occupation[i];
            if (o == (int)Occupation.Capitalists)
                continue;
            int s = world.Provinces.State[world.Pops.Province[i]];
            Fixed notSeeking = world.Pops.EmploymentStatusShare[i * DataCounts.EmploymentStatuses + (int)EmploymentStatus.NotSeeking];
            Fixed perHead = world.Pops.WorkingShare[i] * (Fixed.One - notSeeking) * TestWorldGenerator.TargetEmployment * world.States.Wage[s * occupations + o];
            working += world.Pops.Size[i];
            if (perHead >= Fixed.FromRatio(1_456, 1_000))
                covered += world.Pops.Size[i];
        }
        Assert.True(covered * 100 >= working * 95, $"only {100 * covered / working}% of working pops' people cover the needs basket");

        // Nothing short on the first day.
        SimTick.Run(world);
        for (int m = 0; m < world.Markets.Count; m++)
            Assert.True(world.Markets.FillRatio[m] >= Fixed.FromRatio(99, 100), $"market {m} ({Data.Products.Id[Markets.MarketProduct(world, m)]}) fills {world.Markets.FillRatio[m]}");
        for (int r = 0; r < world.Services.Count; r++)
            Assert.Equal(Fixed.Zero, world.Services.WaitingShare[r]);
    }
}

using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Systems;

namespace Sim.Tests.Systems;

/// <summary>The labour market (plan step 3.4a; Phase 1 spec 8.1–8.3).</summary>
public class LabourTests
{
    private static readonly StaticData Data = TestData.Static;
    private const int O = DataCounts.Occupations;
    private const int S = DataCounts.EmploymentStatuses;

    private static SimState SmallWorld() => TestWorldGenerator.Generate(Data, 7, new TestWorldConfig { ProvinceCount = 40 });

    /// <summary>The first state with an establishment employing at least <paramref name="minStaff"/> of <paramref name="job"/>, and that establishment.</summary>
    private static (int State, int E) Employer(SimState world, Occupation job, int minStaff)
    {
        int buildings = Data.Buildings.Count;
        for (int e = 0; e < world.Establishments.Count; e++)
            if (world.Establishments.Staff[e * O + (int)job] >= minStaff)
                return (e / buildings, e);
        throw new InvalidOperationException($"no establishment employs {minStaff} {job}");
    }

    /// <summary>An establishment in <paramref name="state"/> employing at least <paramref name="minStaff"/> of <paramref name="job"/>, or -1.</summary>
    private static int EmployerIn(SimState world, int state, Occupation job, int minStaff)
    {
        int buildings = Data.Buildings.Count;
        for (int e = state * buildings; e < (state + 1) * buildings; e++)
            if (world.Establishments.Staff[e * O + (int)job] >= minStaff)
                return e;
        return -1;
    }

    private static IEnumerable<int> PopsOf(SimState world, int state, Occupation o)
    {
        for (int i = world.States.PopStart[state]; i < world.States.PopStart[state] + world.States.PopCount[state]; i++)
            if (world.Pops.Occupation[i] == (byte)o)
                yield return i;
    }

    /// <summary>Takes <paramref name="people"/> staff of <paramref name="job"/> out of establishment <paramref name="e"/> and the pops, leaving a vacancy.</summary>
    private static void OpenVacancy(SimState world, int state, int e, Occupation job, int people)
    {
        world.Establishments.Staff[e * O + (int)job] -= people;
        Labour.LoseJobs(world, state, (int)job, people);
    }

    /// <summary>Sets every labour-market pop's unemployed in the state to 0, moving them out of the labour force.</summary>
    private static void NoUnemployed(SimState world, int state)
    {
        for (int i = world.States.PopStart[state]; i < world.States.PopStart[state] + world.States.PopCount[state]; i++)
        {
            world.Pops.Unemployed[i] = 0;
            Labour.SyncNotSeeking(world.Pops, i);
        }
    }

    private static long Staff(SimState world, int state, Occupation job)
    {
        long staff = 0;
        int buildings = Data.Buildings.Count;
        for (int e = state * buildings; e < (state + 1) * buildings; e++)
            staff += world.Establishments.Staff[e * O + (int)job];
        return staff;
    }

    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(1L, 1L)]
    [InlineData(3L, 1L)]
    [InlineData(4L, 2L)]
    [InlineData(99L, 9L)]
    [InlineData(100L, 10L)]
    [InlineData(1_000_000_000_000L, 1_000_000L)]
    [InlineData(999_999_999_999L, 999_999L)]
    [InlineData(long.MaxValue, 3_037_000_499L)]
    public void ISqrt_RoundsDown(long n, long root) => Assert.Equal(root, Labour.ISqrt(n));

    [Fact]
    public void ExpNegative_MatchesTheExponential()
    {
        for (long raw = 0; raw <= 120_000; raw += 37)
        {
            Fixed x = Fixed.FromRaw(raw);
            Fixed exact = FixedMath.Exp(-x);
            Assert.InRange(Data.ExpNegative.Of(x).Raw, exact.Raw - 2, exact.Raw + 2);
        }
    }

    [Fact]
    public void ShareWithin_ReadsTheSpellDistribution()
    {
        Assert.Equal(Fixed.One, Labour.ShareWithin(Data, Fixed.Zero, 6));
        Assert.Equal(Fixed.Zero, Labour.ShareWithin(Data, Fixed.FromInt(3), 0));
        // An average spell of 6 months, a 6-month limit: 1 − e^(−1) = 0.632.
        Assert.InRange(Labour.ShareWithin(Data, Fixed.FromInt(6), 6).Raw, 6_319, 6_323);
    }

    [Fact]
    public void GeneratedWorld_StartsWithTheRestOfEachLabourForceUnemployed()
    {
        var world = TestWorldGenerator.Generate(Data, 2037);
        Assert.Null(SimStateLayout.FindProblem(world));
        long people = 0, employed = 0, unemployed = 0;
        for (int i = 0; i < world.Pops.Count; i++)
        {
            people += world.Pops.Size[i];
            employed += world.Pops.Employed[i];
            unemployed += world.Pops.Unemployed[i];
            Assert.Equal(0, world.Pops.Underemployed[i]);
            if (Labour.InLabourMarket(world.Pops.Occupation[i]))
                Assert.Equal(Labour.LabourForceFromShares(world.Pops, i), world.Pops.Employed[i] + world.Pops.Unemployed[i]);
            else
                Assert.Equal(0, world.Pops.Unemployed[i]);
        }
        // About 44% of people employed (World Bank, SG-025), with a quarter of working age not seeking work.
        Assert.InRange(employed * 100 / people, 40, 48);
        Assert.InRange(unemployed * 100 / (employed + unemployed), 5, 15);
    }

    [Fact]
    public void AtRest_NobodyIsHired_AndSpellsLengthen()
    {
        var world = SmallWorld();
        var staff = (int[])world.Establishments.Staff.Clone();
        var employed = (int[])world.Pops.Employed.Clone();
        for (int s = 0; s < world.States.Count; s++)
            Labour.MonthlyState(world, s);
        Assert.Equal(staff, world.Establishments.Staff);
        Assert.Equal(employed, world.Pops.Employed);
        for (int i = 0; i < world.Pops.Count; i++)
            Assert.Equal(world.Pops.Unemployed[i] > 0 ? Fixed.One : Fixed.Zero, world.Pops.MonthsUnemployed[i]);
    }

    [Theory]
    [InlineData(400, 1000, 379)] // 0.6 × √(400 × 1000) = 379.5
    [InlineData(100, 1000, 100)] // capped by the applicants
    [InlineData(10_000, 50, 50)] // capped by the vacancies
    public void Hires_AreTheMatchingFunction(int applicants, int vacancies, int expected)
    {
        var world = SmallWorld();
        var (state, e) = Employer(world, Occupation.Labourers, vacancies);
        OpenVacancy(world, state, e, Occupation.Labourers, vacancies);
        NoUnemployed(world, state);
        int pop = PopsOf(world, state, Occupation.Labourers).First(i => world.Pops.Size[i] - world.Pops.Employed[i] >= applicants);
        world.Pops.Unemployed[pop] = applicants;
        long before = Staff(world, state, Occupation.Labourers);

        Labour.MonthlyState(world, state);

        Assert.Equal(before + expected, Staff(world, state, Occupation.Labourers));
        Assert.Equal(applicants - expected, world.Pops.Unemployed[pop]);
        Assert.Null(SimStateLayout.FindProblem(world));
    }

    [Fact]
    public void HiresIntoABetterPaidJob_MoveIntoThatOccupationsPop()
    {
        var world = SmallWorld();
        var (state, e) = Employer(world, Occupation.Professionals, 500);
        OpenVacancy(world, state, e, Occupation.Professionals, 500);
        NoUnemployed(world, state);
        // Unemployed service workers, 15% of them with tertiary education, apply for professionals' jobs.
        int from = PopsOf(world, state, Occupation.ServiceWorkers).First(i => world.Pops.Size[i] - world.Pops.Employed[i] >= 10_000);
        int to = from - (int)Occupation.ServiceWorkers + (int)Occupation.Professionals;
        world.Pops.Unemployed[from] = 10_000;
        Fixed tertiary = Labour.ShareAtLeast(world.Pops, from, (int)EducationLevel.Tertiary);
        int qualified = (int)(Fixed.FromInt(10_000) * tertiary).ToLongTruncated();
        int sizeFrom = world.Pops.Size[from], sizeTo = world.Pops.Size[to], employedTo = world.Pops.Employed[to];
        Fixed depositsFrom = world.Pops.Deposits[from], depositsTo = world.Pops.Deposits[to];
        Fixed contributionFrom = world.Pops.Contribution[from], contributionTo = world.Pops.Contribution[to];
        Fixed carsBefore = world.Pops.DurableStocks[from * DataCounts.Durables] + world.Pops.DurableStocks[to * DataCounts.Durables];
        Assert.True(world.Pops.DurableStocks[from * DataCounts.Durables] > Fixed.Zero);

        Labour.MonthlyState(world, state);

        int hired = (int)Math.Min(500, Math.Min(qualified, (Labour.MatchingEfficiency * Fixed.FromInt(Labour.ISqrt(qualified * 500L))).ToLongTruncated()));
        Assert.Equal(sizeFrom - hired, world.Pops.Size[from]);
        Assert.Equal(sizeTo + hired, world.Pops.Size[to]);
        Assert.Equal(employedTo + hired, world.Pops.Employed[to]);
        Assert.Equal(10_000 - hired, world.Pops.Unemployed[from]);
        Assert.Equal(0, world.Pops.Underemployed[to]);
        Assert.Equal(depositsFrom + depositsTo, world.Pops.Deposits[from] + world.Pops.Deposits[to]); // deposits move, none made
        Assert.Equal(contributionFrom + contributionTo, world.Pops.Contribution[from] + world.Pops.Contribution[to]); // so does the purse share (3.3a)
        Assert.Equal(carsBefore, world.Pops.DurableStocks[from * DataCounts.Durables] + world.Pops.DurableStocks[to * DataCounts.Durables]); // and durables (3.3b)
        // The movers had tertiary education or more, so the professionals' pop gains none below it.
        Assert.Equal(Fixed.Zero, world.Pops.EducationShare[to * DataCounts.EducationLevels + (int)EducationLevel.Basic]);
        Assert.Null(SimStateLayout.FindProblem(world));
    }

    [Fact]
    public void HiresIntoTheFallbackJob_AreUnderemployed_AndPaidItsWage()
    {
        var world = SmallWorld();
        var (state, e) = Employer(world, Occupation.Professionals, 300);
        OpenVacancy(world, state, e, Occupation.Professionals, 300);
        NoUnemployed(world, state);
        // Unemployed technologists: their fallback is professionals' jobs, which pay less.
        int tech = PopsOf(world, state, Occupation.Technologists).First(i => world.Pops.Size[i] - world.Pops.Employed[i] >= 5_000);
        world.Pops.Unemployed[tech] = 5_000;
        int size = world.Pops.Size[tech], employed = world.Pops.Employed[tech];

        Labour.MonthlyState(world, state);

        Assert.Equal(300, world.Pops.Underemployed[tech]); // 0.6 × √(5,000 × 300) = 734, capped at 300
        Assert.Equal(employed + 300, world.Pops.Employed[tech]);
        Assert.Equal(size, world.Pops.Size[tech]);
        Assert.Null(SimStateLayout.FindProblem(world));

        // Wages: the professionals' wage bill reaches the underemployed technologists per head
        // (taxes, benefits and pensions off, to see wages alone).
        Array.Clear(world.Nations.IncomeTaxTopRate);
        Array.Clear(world.Nations.PayrollTaxRate);
        Array.Clear(world.Nations.BenefitReplacement);
        Array.Clear(world.Nations.PensionReplacement);
        Array.Clear(world.Scratch.WagesPaid);
        Array.Copy(world.Corporations.Cash, world.Scratch.CashAtDayStart, world.Corporations.Cash.Length);
        long professionals = Staff(world, state, Occupation.Professionals);
        Fixed bill = Fixed.FromInt(professionals);
        world.Scratch.WagesPaid[state * O + (int)Occupation.Professionals] = bill; // 1 unit a head
        Fixed before = world.Pops.Deposits[tech];
        Incomes.Daily(world);
        Fixed received = world.Pops.Deposits[tech] - before;
        Assert.InRange(received.Raw, Fixed.FromInt(300).Raw, Fixed.FromInt(301).Raw); // 300 heads, plus any remainder
    }

    [Fact]
    public void Underemployed_ReturnToTheirOwnJobsFirst()
    {
        var world = SmallWorld();
        int state = Enumerable.Range(0, world.States.Count)
            .First(s => EmployerIn(world, s, Occupation.Professionals, 300) >= 0 && EmployerIn(world, s, Occupation.Technologists, 100) >= 0);
        OpenVacancy(world, state, EmployerIn(world, state, Occupation.Professionals, 300), Occupation.Professionals, 300);
        NoUnemployed(world, state);
        int tech = PopsOf(world, state, Occupation.Technologists).First(i => world.Pops.Size[i] - world.Pops.Employed[i] >= 5_000);
        world.Pops.Unemployed[tech] = 5_000;
        Labour.MonthlyState(world, state); // 300 technologists now underemployed as professionals
        Assert.Equal(300, world.Pops.Underemployed[tech]);
        NoUnemployed(world, state);

        OpenVacancy(world, state, EmployerIn(world, state, Occupation.Technologists, 100), Occupation.Technologists, 100);
        NoUnemployed(world, state);
        int under = world.Pops.Underemployed[tech];
        long professionals = Staff(world, state, Occupation.Professionals);

        Labour.MonthlyState(world, state);

        // The only applicants are the underemployed (and the 100 laid-off technologists, now
        // unemployed): own-occupation applicants, who fill the jobs first.
        int returned = under - world.Pops.Underemployed[tech];
        Assert.True(returned > 0, "underemployed technologists should take technologists' jobs");
        Assert.Equal(professionals - returned, Staff(world, state, Occupation.Professionals));
        Assert.Null(SimStateLayout.FindProblem(world));
    }

    [Fact]
    public void LongTermUnemployed_StopSeekingWork()
    {
        var world = SmallWorld();
        int pop = Enumerable.Range(0, world.Pops.Count).First(i => world.Pops.Unemployed[i] >= 1_000);
        world.Pops.Unemployed[pop] = 1_000;
        world.Pops.MonthsUnemployed[pop] = Fixed.FromInt(24);
        Fixed notSeeking = world.Pops.EmploymentStatusShare[pop * S + (int)EmploymentStatus.NotSeeking];
        Labour.MonthlyState(world, world.Provinces.State[world.Pops.Province[pop]]);
        // 2% of the share past 12 months, e^(−12/24) = 0.607: 12 people.
        Assert.Equal(988, world.Pops.Unemployed[pop]);
        Assert.Equal(Fixed.FromInt(25), world.Pops.MonthsUnemployed[pop]);
        Assert.True(world.Pops.EmploymentStatusShare[pop * S + (int)EmploymentStatus.NotSeeking] > notSeeking);
    }

    [Fact]
    public void LosingJobs_ShortensTheAverageSpell()
    {
        var world = SmallWorld();
        var (state, e) = Employer(world, Occupation.Labourers, 1_000);
        foreach (int i in PopsOf(world, state, Occupation.Labourers))
            world.Pops.MonthsUnemployed[i] = Fixed.FromInt(6);
        int pop = PopsOf(world, state, Occupation.Labourers).First(i => world.Pops.Employed[i] > 0 && world.Pops.Unemployed[i] > 0);
        int before = world.Pops.Unemployed[pop];
        OpenVacancy(world, state, e, Occupation.Labourers, 1_000);
        int after = world.Pops.Unemployed[pop];
        Assert.True(after > before);
        Assert.Equal(Fixed.MulDiv(Fixed.FromInt(6), Fixed.FromInt(before), Fixed.FromInt(after)), world.Pops.MonthsUnemployed[pop]);
        Assert.Null(SimStateLayout.FindProblem(world));
    }

    [Fact]
    public void Automation_PutsPeopleOutOfWork()
    {
        var world = SmallWorld();
        var (state, e) = Employer(world, Occupation.Labourers, 1_000);
        long unemployed = PopsOf(world, state, Occupation.Labourers).Sum(i => (long)world.Pops.Unemployed[i]);
        world.Establishments.AutomationDisplacement[e] = Fixed.FromRatio(9, 10);
        Staffing.WeeklyState(world, state);
        long after = PopsOf(world, state, Occupation.Labourers).Sum(i => (long)world.Pops.Unemployed[i]);
        Assert.True(after > unemployed, $"labourers unemployed {unemployed} → {after}");
        Assert.Null(SimStateLayout.FindProblem(world));
    }

    [Fact]
    public void AYear_KeepsTheLayoutValid()
    {
        var world = SmallWorld();
        for (int day = 0; day < SimCalendar.TicksPerYear; day++)
        {
            SimTick.Run(world);
            if (day % SimCalendar.TicksPerMonth == 0)
                Assert.Null(SimStateLayout.FindProblem(world));
        }
        Assert.Null(SimStateLayout.FindProblem(world));
    }
}

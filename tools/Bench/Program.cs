// Headless budget benchmark: generates the test world and runs it for N game years,
// timing every tick. Run in Release:  dotnet run -c Release --project tools/Bench [-- years seed scale]
// scale multiplies the world size (provinces, hence states and pops) to test how the sim scales.
//
// This is a tool, not the sim, so it may use double and Stopwatch for measuring.
using System.Diagnostics;
using System.IO.Compression;
using Sim.Core;
using Sim.Core.Persistence;

int years = args.Length > 0 ? int.Parse(args[0]) : 10;
ulong seed = args.Length > 1 ? ulong.Parse(args[1]) : 2037;
int scale = args.Length > 2 ? int.Parse(args[2]) : 1;
const int DaysPerYear = SimCalendar.TicksPerYear;
const double BudgetMs = 100.0;          // hard limit per tick (Phase 0 exit test)
const double DevMachineTargetMs = 50.0; // per tick on the dev machine: 2x headroom for the minimum-spec laptop
const double YearBudgetSeconds = 10.0;  // standing budget per simulated year (CLAUDE.md)

#if DEBUG
Console.WriteLine("WARNING: Debug build. Timings are meaningless; use -c Release.");
#endif

var config = new TestWorldConfig { ProvinceCount = 3_000 * scale };
var data = Sim.Scenario.StaticDataCompiler.Load(Path.Combine(AppContext.BaseDirectory, "data"));
var state = TestWorldGenerator.Generate(data, seed, config);
Console.WriteLine($"World (seed {seed}, scale {scale}x): {state.NationCount} nations, {state.States.Count} states, " +
                  $"{state.Provinces.Count} provinces, {state.Pops.Count} pops");
PrintBucketLoad(state, SimTick.WeeklyBuckets, "Weekly");
PrintBucketLoad(state, SimTick.MonthlyBuckets, "Monthly");

int ticks = years * DaysPerYear;
var tickMs = new double[ticks];
long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
long start = Stopwatch.GetTimestamp();

for (int i = 0; i < ticks; i++)
{
    long t0 = Stopwatch.GetTimestamp();
    SimTick.Run(state);
    tickMs[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
}

double totalSeconds = (Stopwatch.GetTimestamp() - start) / (double)Stopwatch.Frequency;
long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

double firstTick = tickMs[0]; // includes JIT compilation of the tick code
var sorted = (double[])tickMs.Clone();
Array.Sort(sorted);
double maxAll = sorted[^1];
double maxAfterFirst = 0;
int slowestTick = 0;
for (int i = 1; i < ticks; i++)
{
    if (tickMs[i] > maxAfterFirst) { maxAfterFirst = tickMs[i]; slowestTick = i; }
}

Console.WriteLine();
Console.WriteLine($"Ran {ticks} ticks ({years} years) in {totalSeconds:F2} s = {totalSeconds / years:F3} s per game year");
Console.WriteLine($"Tick time: mean {tickMs.Average():F3} ms, median {sorted[ticks / 2]:F3} ms, " +
                  $"p99 {sorted[(int)(ticks * 0.99)]:F3} ms");
Console.WriteLine($"Max tick:  {maxAll:F3} ms overall; first tick (with JIT) {firstTick:F3} ms; " +
                  $"max after first {maxAfterFirst:F3} ms (tick {slowestTick})");
Console.WriteLine($"Allocated during ticks: {allocated} bytes");
Console.WriteLine($"Final state hash: 0x{StateHash.Compute(state):X16}");
PrintHashCost(state);
PrintSaveCost(state);
PrintProductionCost(state); // last: it changes cash, stocks and prices
Console.WriteLine();
double secondsPerYear = totalSeconds / years;
bool tickOk = maxAll < BudgetMs;
bool yearOk = secondsPerYear < YearBudgetSeconds;
bool allocationOk = allocated == 0;
Console.WriteLine(tickOk ? $"PASS: every tick under {BudgetMs} ms." : $"FAIL: slowest tick {maxAll:F3} ms exceeds {BudgetMs} ms.");
Console.WriteLine(yearOk ? $"PASS: {secondsPerYear:F3} s per year, under {YearBudgetSeconds} s." : $"FAIL: {secondsPerYear:F3} s per year exceeds {YearBudgetSeconds} s.");
Console.WriteLine(allocationOk ? "PASS: no allocation during ticks." : $"FAIL: {allocated} bytes allocated during ticks.");
if (maxAll >= DevMachineTargetMs)
    Console.WriteLine($"WARNING: slowest tick {maxAll:F3} ms is over the {DevMachineTargetMs} ms dev-machine target (headroom for minimum spec).");
return tickOk && yearOk && allocationOk ? 0 : 1;

// Pops per bucket: staggering balances states, not pops, so this shows the busiest day's load.
static void PrintBucketLoad(SimState state, int buckets, string name)
{
    var pops = new long[buckets];
    for (int s = 0; s < state.States.Count; s++)
        pops[s % buckets] += state.States.PopCount[s];
    Console.WriteLine($"{name} buckets: pops per bucket min {pops.Min()}, mean {pops.Average():F0}, max {pops.Max()} " +
                      $"(max/mean {pops.Max() / pops.Average():F2})");
}

// Save size and timing: what a rejoin or autosave costs. Also checks the loaded state hashes the same.
static void PrintSaveCost(SimState state)
{
    var raw = new MemoryStream();
    long t0 = Stopwatch.GetTimestamp();
    SaveGame.Write(state, raw);
    double writeMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    var compressed = new MemoryStream();
    t0 = Stopwatch.GetTimestamp();
    using (var gzip = new GZipStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
        SaveGame.Write(state, gzip);
    double gzipWriteMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    raw.Position = 0;
    t0 = Stopwatch.GetTimestamp();
    var loaded = SaveGame.Read(state.Data, raw);
    double readMs = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;

    bool same = StateHash.Compute(loaded) == StateHash.Compute(state);
    Console.WriteLine($"Save: {raw.Length / 1024} KiB raw (write {writeMs:F1} ms, read {readMs:F1} ms), " +
                      $"{compressed.Length / 1024} KiB gzip (write {gzipWriteMs:F1} ms); reload hash {(same ? "matches" : "DIFFERS")}");
    if (!same)
        throw new InvalidOperationException("Loaded save hashes differently from the original state.");
}

// Daily production alone (median of 51): the M1 exit check is under 5 ms for ~14,000 establishments.
static void PrintProductionCost(SimState state)
{
    int active = 0;
    for (int e = 0; e < state.Establishments.Count; e++)
        if (Sim.Core.Systems.Production.Utilisation(state, e) >= Fixed.Zero)
            active++;
    var ms = new double[51];
    for (int i = 0; i < ms.Length; i++)
    {
        long t0 = Stopwatch.GetTimestamp();
        Sim.Core.Systems.Production.Daily(state);
        ms[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
    }
    Array.Sort(ms);
    Console.WriteLine($"Production: median {ms[ms.Length / 2]:F2} ms, max {ms[^1]:F2} ms a day, " +
                      $"{active} active of {state.Establishments.Count} establishments");

    int clearing = 0;
    for (int m = 0; m < state.Markets.Count; m++)
        if (Sim.Core.Systems.Markets.Clears(state, m))
            clearing++;
    var services = new double[ms.Length];
    var allocation = new double[ms.Length];
    var day = new double[ms.Length];
    var incomes = new double[ms.Length];
    var spendingDaily = new double[ms.Length];
    for (int i = 0; i < ms.Length; i++)
    {
        long p0 = Stopwatch.GetTimestamp();
        Sim.Core.Systems.Production.Daily(state);
        long t0 = Stopwatch.GetTimestamp();
        Sim.Core.Systems.Markets.Daily(state);
        long t1 = Stopwatch.GetTimestamp();
        Sim.Core.Systems.Services.Daily(state);
        long t2 = Stopwatch.GetTimestamp();
        Sim.Core.Systems.Spending.Daily(state);
        spendingDaily[i] = (Stopwatch.GetTimestamp() - t2) * 1000.0 / Stopwatch.Frequency;
        t2 = Stopwatch.GetTimestamp();
        // Network allocation runs inside production; timed again here on the same orders.
        Sim.Core.Systems.Markets.AllocateNetworks(state);
        long t3 = Stopwatch.GetTimestamp();
        Sim.Core.Systems.Incomes.Daily(state);
        incomes[i] = (Stopwatch.GetTimestamp() - t3) * 1000.0 / Stopwatch.Frequency;
        ms[i] = (t1 - t0) * 1000.0 / Stopwatch.Frequency;
        services[i] = (t2 - t1) * 1000.0 / Stopwatch.Frequency;
        allocation[i] = (t3 - t2) * 1000.0 / Stopwatch.Frequency;
        day[i] = (t2 - p0) * 1000.0 / Stopwatch.Frequency;
    }
    Array.Sort(ms);
    Array.Sort(services);
    Array.Sort(allocation);
    Array.Sort(day);
    Array.Sort(incomes);
    Console.WriteLine($"Markets: median {ms[ms.Length / 2]:F2} ms, max {ms[^1]:F2} ms a day, {clearing} markets clearing");
    Console.WriteLine($"Network allocation (inside production): median {allocation[allocation.Length / 2]:F2} ms a day");
    Console.WriteLine($"Services: median {services[services.Length / 2]:F2} ms, max {services[^1]:F2} ms a day, {state.Services.Count} service rows");
    Console.WriteLine($"Incomes: median {incomes[incomes.Length / 2]:F2} ms, max {incomes[^1]:F2} ms a day");
    Array.Sort(spendingDaily);
    // The monthly budgets, one day's 1/30 of the states at a time, for each of the 30 days.
    var budgets = new double[30];
    for (int k = 0; k < budgets.Length; k++)
    {
        long b0 = Stopwatch.GetTimestamp();
        for (int s = k; s < state.States.Count; s += budgets.Length)
            Sim.Core.Systems.Spending.MonthlyState(state, s);
        budgets[k] = (Stopwatch.GetTimestamp() - b0) * 1000.0 / Stopwatch.Frequency;
    }
    Array.Sort(budgets);
    Console.WriteLine($"Spending: purses median {spendingDaily[spendingDaily.Length / 2]:F2} ms a day; monthly budgets median {budgets[budgets.Length / 2]:F2} ms, max {budgets[^1]:F2} ms a day");
    Console.WriteLine($"Production + markets + services: median {day[day.Length / 2]:F2} ms, max {day[^1]:F2} ms a day");
    PrintMarketSteps(state);
}

// Markets.Daily step by step (median of 51 each), through the step list Daily itself runs.
static void PrintMarketSteps(SimState state)
{
    string[] names = Sim.Core.Systems.Markets.DailyStepNames;
    var steps = new double[names.Length][];
    for (int k = 0; k < names.Length; k++)
        steps[k] = new double[51];
    for (int i = 0; i < 51; i++)
    {
        Sim.Core.Systems.Production.Daily(state);
        for (int k = 0; k < names.Length; k++)
        {
            long t0 = Stopwatch.GetTimestamp();
            Sim.Core.Systems.Markets.DailyStep(state, k);
            steps[k][i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        }
        Sim.Core.Systems.Services.Daily(state);
    }
    var parts = new string[names.Length];
    for (int k = 0; k < names.Length; k++)
    {
        Array.Sort(steps[k]);
        parts[k] = $"{names[k]} {steps[k][25]:F2}";
    }
    Console.WriteLine("Markets by step (median ms): " + string.Join(", ", parts));

    int rows = state.Scratch.Order.Length, orders = 0, shortOrders = 0;
    var slotsTable = state.Data.StockSlots;
    for (int i = 0; i < rows; i++)
    {
        if (state.Scratch.Order[i] == Fixed.Zero) continue;
        orders++;
        int s = i / slotsTable.TotalSlots;
        int m = Sim.Core.Systems.Markets.RegionalMarket(state, s, slotsTable.SlotProduct[i - s * slotsTable.TotalSlots]);
        if (state.Markets.Demand[m] > state.Markets.Supply[m]) shortOrders++;
    }
    // Orders in short markets take the slower share-out path (SPEC-018 allocation).
    Console.WriteLine($"Input orders: {orders} of {rows} stock rows, {shortOrders} in short markets");
}

// Full-state hash time (median of 21): the cost of a desync check.
static void PrintHashCost(SimState state)
{
    var times = new double[21];
    ulong hash = 0;
    for (int i = 0; i < times.Length; i++)
    {
        long t0 = Stopwatch.GetTimestamp();
        hash ^= StateHash.Compute(state);
        times[i] = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
    }
    Array.Sort(times);
    Console.WriteLine($"State hash: median {times[times.Length / 2]:F2} ms, max {times[^1]:F2} ms");
    GC.KeepAlive(hash);
}

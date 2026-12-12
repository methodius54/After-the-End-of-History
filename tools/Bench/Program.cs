// Headless budget benchmark: generates the test world and runs it for N game years,
// timing every tick. Run in Release:  dotnet run -c Release --project tools/Bench [-- years seed]
//
// This is a tool, not the sim, so it may use double and Stopwatch for measuring.
using System.Diagnostics;
using Sim.Core;

int years = args.Length > 0 ? int.Parse(args[0]) : 10;
ulong seed = args.Length > 1 ? ulong.Parse(args[1]) : 2037;
const int DaysPerYear = 365;
const double BudgetMs = 100.0;          // hard limit per tick (Phase 0 exit test)
const double DevMachineTargetMs = 50.0; // per tick on the dev machine: 2x headroom for the minimum-spec laptop
const double YearBudgetSeconds = 10.0;  // standing budget per simulated year (CLAUDE.md)

#if DEBUG
Console.WriteLine("WARNING: Debug build. Timings are meaningless; use -c Release.");
#endif

var state = TestWorldGenerator.Generate(seed);
Console.WriteLine($"World (seed {seed}): {state.NationCount} nations, {state.StateCount} states, " +
                  $"{state.ProvinceCount} provinces, {state.PopCount} pops");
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
    for (int s = 0; s < state.StateCount; s++)
        pops[s % buckets] += state.StatePopCount[s];
    Console.WriteLine($"{name} buckets: pops per bucket min {pops.Min()}, mean {pops.Average():F0}, max {pops.Max()} " +
                      $"(max/mean {pops.Max() / pops.Average():F2})");
}

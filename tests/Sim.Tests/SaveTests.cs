using System.Reflection;
using Sim.Core;
using Sim.Core.Data;
using Sim.Core.Commands;
using Sim.Core.Persistence;

namespace Sim.Tests;

public class SaveTests
{
    // ---- The shared field list ----

    /// <summary>
    /// SimStateFields.Visit feeds the hash, the save and the load, so it must list every SimState
    /// field, including every field of every store. A field added but not visited fails here, by
    /// name ("Pops.Size").
    /// </summary>
    [Fact]
    public void Visit_CoversEverySimStateField()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        var visitor = new NameCollector { Names = new List<string>() };
        SimStateFields.Visit(state, ref visitor);

        var fields = SimStateReflection.AllFields(state)
            .Select(f => f.Name)
            .OrderBy(n => n)
            .ToList();

        Assert.Equal(fields, visitor.Names.OrderBy(n => n).ToList());
        Assert.Equal(visitor.Names.Count, visitor.Names.Distinct().Count()); // nothing visited twice
    }

    private struct NameCollector : IStateFieldVisitor
    {
        public List<string> Names;
        public void Count(string name, int value) => Names.Add(name);
        public void Tick(ref int tick) => Names.Add(nameof(SimState.Tick));
        public void Random(SimRandom random) => Names.Add(nameof(SimState.Random));
        public void Array<T>(string name, T[] array) where T : unmanaged => Names.Add(name);
    }

    // ---- Round trips ----

    [Fact]
    public void RoundTrip_AfterRunning_RestoresIdenticalState()
    {
        var state = RunWithTraffic(ticks: 400);
        AssertEveryArrayHasNonZeroData(state); // otherwise a field missing from the save could load as zero unnoticed

        var loaded = SaveGame.Read(TestData.Static, ToStream(s => SaveGame.Write(state, s)));

        Assert.Equal(StateHash.Compute(state), StateHash.Compute(loaded));
        Assert.Equal(state.Tick, loaded.Tick);
    }

    [Fact]
    public void SaveLoadAndContinue_MatchesUninterruptedRun()
    {
        var log = TrafficLog();
        const int saveAt = SimCalendar.TicksPerYear, end = 2 * SimCalendar.TicksPerYear;

        var uninterrupted = TestWorldGenerator.Generate(TestData.Static, 2037);
        RunTo(uninterrupted, end, log);

        var beforeSave = TestWorldGenerator.Generate(TestData.Static, 2037);
        RunTo(beforeSave, saveAt, log);
        string path = Path.Combine(Path.GetTempPath(), $"aeh-test-{Guid.NewGuid():N}.save");
        try
        {
            SaveGame.WriteFile(beforeSave, path); // gzip-compressed file
            var resumed = SaveGame.ReadFile(TestData.Static, path);
            RunTo(resumed, end, log);

            Assert.Equal(StateHash.Compute(uninterrupted), StateHash.Compute(resumed));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- Bad files ----

    [Fact]
    public void Read_RejectsAFileOfAnotherKind()
    {
        var bytes = SaveBytes(TestWorldGenerator.Generate(TestData.Static, 2037));
        bytes[0] = (byte)'X';
        var error = Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, new MemoryStream(bytes)));
        Assert.Contains("Not a save", error.Message);
    }

    [Fact]
    public void Read_RejectsOtherMajorAndNewerMinorVersions()
    {
        var bytes = SaveBytes(TestWorldGenerator.Generate(TestData.Static, 2037));

        var otherMajor = (byte[])bytes.Clone();
        otherMajor[4] = (byte)(SaveGame.MajorVersion + 1); // major version, low byte
        Assert.Contains("different major version",
            Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, new MemoryStream(otherMajor))).Message);

        var newerMinor = (byte[])bytes.Clone();
        newerMinor[6] = (byte)(SaveGame.MinorVersion + 1); // minor version, low byte
        Assert.Contains("newer than this build",
            Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, new MemoryStream(newerMinor))).Message);
    }

    [Fact]
    public void CheckVersion_AcceptsOlderMinorOfTheSameMajor()
    {
        BinaryIO.CheckVersion(major: 3, minor: 1, currentMajor: 3, currentMinor: 4, "save"); // no throw
        Assert.Throws<InvalidDataException>(() => BinaryIO.CheckVersion(3, 5, 3, 4, "save"));
        Assert.Throws<InvalidDataException>(() => BinaryIO.CheckVersion(2, 9, 3, 4, "save"));
    }

    [Fact]
    public void Read_RejectsTruncatedFiles()
    {
        var bytes = SaveBytes(TestWorldGenerator.Generate(TestData.Static, 2037));
        foreach (int length in new[] { 0, 3, 10, 30, bytes.Length / 2, bytes.Length - 1 })
        {
            var cut = bytes.AsSpan(0, length).ToArray();
            Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, new MemoryStream(cut)));
        }
    }

    [Fact]
    public void Read_RejectsAbsurdCounts()
    {
        var bytes = SaveBytes(TestWorldGenerator.Generate(TestData.Static, 2037));
        BitConverter.GetBytes(int.MaxValue).CopyTo(bytes, 20); // pop count in the header
        Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, new MemoryStream(bytes)));
    }

    [Fact]
    public void Read_RejectsInconsistentLayout()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.Pops.Province[10] = state.Provinces.Count - 1; // a pop claiming the wrong province

        var error = Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, ToStream(s => SaveGame.Write(state, s))));
        Assert.Contains("pop 10", error.Message);
    }

    public static TheoryData<string> PhaseOneLayoutBreaks => new() { "region", "occupation", "negative", "slot", "corporation slot", "is human", "region kind", "identity", "education",
        "home nation", "owner", "owner shares", "automation", "capital slot", "negative capital",
        "staff over target", "negative staff", "negative wage", "negative output stock", "negative input stock", "price too high",
        "price too low", "negative stand-in", "fill ratio", "basis too wide", "basis on a markup good",
        "world price too high", "world price on a markup good", "ask too high", "ask on a benchmark line",
        "service price too high", "administration not public", "waiting share above 1", "quality too high" };

    [Theory]
    [MemberData(nameof(PhaseOneLayoutBreaks))]
    public void FindProblem_CatchesBrokenPhaseOneLayout(string what)
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 7, new TestWorldConfig { ProvinceCount = 10 });
        switch (what)
        {
            case "region": state.States.Region[1] = state.Regions.Count; break;
            case "occupation": state.Pops.Occupation[3] = 4; break;
            case "negative": state.Pops.Size[3] = -1; break;
            case "slot": state.Slots.Nation[2] = state.NationCount; break;
            case "corporation slot": state.Slots.Corporation[2] = 0; break;
            case "is human": state.Slots.IsHuman[1] = 2; break;
            case "region kind": state.Regions.Kind[5] = (Sim.Core.Stores.RegionKind)1; break;
            case "identity": state.Pops.Culture[state.Provinces.PopStart[0] + 4]++; break;
            case "education": state.Pops.EducationShare[3 * DataCounts.EducationLevels] += Fixed.FromRaw(1); break;
            case "home nation": state.Corporations.HomeNation[2] = state.NationCount; break;
            case "owner": state.Establishments.Owner[4 * Sim.Core.Stores.EstablishmentStore.MaxOwners] = state.Corporations.Count; break;
            case "owner shares": state.Establishments.OwnerShare[4 * Sim.Core.Stores.EstablishmentStore.MaxOwners] = Fixed.FromRatio(1, 2); break;
            case "automation": state.Establishments.AutomationAugmentation[4] = Fixed.One; break;
            case "capital slot":
                // farm/main has one generation, so slot 2 must stay empty.
                int farm = Array.IndexOf(TestData.Static.Lines.Id, "farm/main");
                state.Establishments.Capital[farm * DataCounts.GenerationsPerLine + 2] = Fixed.One;
                break;
            case "negative capital": state.Establishments.Capital[0] = -Fixed.One; break;
            case "staff over target": state.Establishments.Staff[0] = state.Establishments.StaffTarget[0] + 1; break;
            case "negative staff": state.Establishments.Staff[0] = -1; break;
            case "negative wage": state.States.Wage[2] = -Fixed.One; break;
            case "negative output stock": state.Establishments.OutputStock[3] = -Fixed.One; break;
            case "negative input stock": state.Establishments.InputStock[3] = -Fixed.One; break;
            case "price too high": state.Markets.Price[0] *= 6; break;
            case "price too low": state.Markets.Price[0] /= 6; break;
            case "negative stand-in": state.Markets.StandInBase[0] = -Fixed.One; break;
            case "fill ratio": state.Markets.FillRatio[0] = Fixed.FromInt(2); break;
            case "basis too wide":
            {
                int grain = Array.IndexOf(TestData.Static.Products.Id, "grain");
                state.Markets.Basis[grain] = state.Markets.WorldPrice[grain]; // region 0's grain market
                break;
            }
            case "basis on a markup good": state.Markets.Basis[Array.IndexOf(TestData.Static.Products.Id, "machinery")] = Fixed.One; break;
            case "world price too high": state.Markets.WorldPrice[Array.IndexOf(TestData.Static.Products.Id, "grain")] *= 6; break;
            case "ask too high":
            {
                int row = Array.FindIndex(state.Establishments.Price, p => p != Fixed.Zero);
                state.Establishments.Price[row] *= 6;
                break;
            }
            case "ask on a benchmark line": state.Establishments.Price[Array.IndexOf(TestData.Static.Lines.Id, "farm/main")] = Fixed.One; break;
            case "world price on a markup good": state.Markets.WorldPrice[Array.IndexOf(TestData.Static.Products.Id, "machinery")] = Fixed.One; break;
            case "service price too high": state.Services.Price[7] = Fixed.FromInt(1000); break;
            case "administration not public":
                state.Services.ProvisionPublicShare[Array.IndexOf(TestData.Static.Products.Id, "administration") - TestData.Static.FirstService] = Fixed.FromRatio(1, 2);
                break;
            case "waiting share above 1": state.Services.WaitingShare[4] = Fixed.FromInt(2); break;
            case "quality too high": state.Services.Quality[4] = Fixed.FromInt(2); break;
        }
        Assert.NotNull(SimStateLayout.FindProblem(state));
    }

    [Fact]
    public void Read_RefusesASaveMadeWithDifferentData()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 7, new TestWorldConfig { ProvinceCount = 10 });
        byte[] bytes = ToStream(s => SaveGame.Write(state, s)).ToArray();

        var otherData = Sim.Scenario.StaticDataCompiler.Load(TestData.Directory);
        otherData.Lines.OutputQty[0] += Fixed.One;
        var error = Assert.Throws<InvalidDataException>(() => SaveGame.Read(otherData, new MemoryStream(bytes)));
        Assert.Contains("different game data", error.Message);
    }

    [Fact]
    public void Read_RejectsCountsThatWouldOverflow()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.States.ProvinceCount[3] = int.MaxValue;
        Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, ToStream(s => SaveGame.Write(state, s))));

        state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.Provinces.PopCount[3] = int.MaxValue;
        Assert.Throws<InvalidDataException>(() => SaveGame.Read(TestData.Static, ToStream(s => SaveGame.Write(state, s))));
    }

    [Fact]
    public void CommandLog_HugeDeclaredCountWithNoData_FailsCleanly()
    {
        var log = new CommandLog();
        var bytes = ToStream(s => CommandLogFile.Write(log, s)).ToArray();
        BitConverter.GetBytes(CommandLogFile.MaxCommandCount).CopyTo(bytes, 8); // count field
        Assert.Throws<InvalidDataException>(() => CommandLogFile.Read(new MemoryStream(bytes)));
    }

    [Fact]
    public void Layout_OfGeneratedWorlds_IsConsistent()
    {
        Assert.Null(SimStateLayout.FindProblem(TestWorldGenerator.Generate(TestData.Static, 2037)));
        Assert.Null(SimStateLayout.FindProblem(TestWorldGenerator.Generate(TestData.Static, 1, new TestWorldConfig { ProvinceCount = 10 })));
    }

    // ---- Command logs ----

    [Fact]
    public void CommandLog_RoundTripsAndReplaysIdentically()
    {
        var log = TrafficLog();
        var loaded = CommandLogFile.Read(ToStream(s => CommandLogFile.Write(log, s)));

        Assert.Equal(log.Count, loaded.Count);
        for (int i = 0; i < log.Count; i++)
            Assert.Equal(Describe(log.All[i]), Describe(loaded.All[i]));

        var a = TestWorldGenerator.Generate(TestData.Static, 2037);
        var b = TestWorldGenerator.Generate(TestData.Static, 2037);
        RunTo(a, 400, log);
        RunTo(b, 400, loaded);
        Assert.Equal(StateHash.Compute(a), StateHash.Compute(b));
    }

    [Fact]
    public void CommandLog_FileRoundTrip()
    {
        var log = TrafficLog();
        string path = Path.Combine(Path.GetTempPath(), $"aeh-test-{Guid.NewGuid():N}.log");
        try
        {
            CommandLogFile.WriteFile(log, path);
            Assert.Equal(log.Count, CommandLogFile.ReadFile(path).Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CommandLog_RejectsTruncatedAndOutOfOrderFiles()
    {
        var log = new CommandLog();
        log.Add(Command.SetSubsidy(5, 0, 0, 1, Sim.Core.Stores.SubsidyKind.Producer, Fixed.One));
        log.Add(Command.SetSubsidy(9, 0, 0, 2, Sim.Core.Stores.SubsidyKind.Producer, Fixed.One));
        var bytes = ToStream(s => CommandLogFile.Write(log, s)).ToArray();

        Assert.Throws<InvalidDataException>(() => CommandLogFile.Read(new MemoryStream(bytes.AsSpan(0, bytes.Length - 1).ToArray())));

        // Header is 4 + 2 + 2 + 4 = 12 bytes; each command is 35. Set the second command's tick to 1.
        BitConverter.GetBytes(1).CopyTo(bytes, 12 + 35);
        Assert.Contains("out of", Assert.Throws<InvalidDataException>(() => CommandLogFile.Read(new MemoryStream(bytes))).Message);
    }

    // ---- Helpers ----

    /// <summary>Commands from two slots on every fifth tick, including some that validation rejects.</summary>
    private static CommandLog TrafficLog()
    {
        var log = new CommandLog();
        for (int tick = 0; tick < 730; tick += 5)
        {
            int[] products = TestCommands.Subsidisable();
            log.Add(Command.SetSubsidy(tick, 0, 0, products[tick / 5 % products.Length], (Sim.Core.Stores.SubsidyKind)(tick / 5 % 3), Fixed.FromRatio(tick % 10, 20)));
            int good = TestCommands.Product(tick / 5 % 2 == 0 ? "grain" : "steel");
            Fixed reference = TestData.Static.Products.ReferencePrice[good] * TestData.Static.Products.Batch[good];
            log.Add(Command.SetPriceCap(tick, 0, 1, good, reference * Fixed.FromRatio(tick % 7 + 3, 10))); // 0.3–0.9× reference
            log.Add(Command.SetSubsidy(tick, 1, 0, -1, Sim.Core.Stores.SubsidyKind.Producer, Fixed.One)); // rejected
            log.Add(new Command(tick, 1, 1, (CommandType)500, 1, 2, 3, 4));      // rejected
            int floored = TestCommands.Product(tick / 5 % 2 == 0 ? "grain" : "steel");
            Fixed floorReference = TestData.Static.Products.ReferencePrice[floored] * TestData.Static.Products.Batch[floored];
            log.Add(Command.SetPriceFloor(tick, 1, 2, floored, floorReference * Fixed.FromRatio(tick % 5 + 15, 10), // 1.5–1.9× reference
                tick / 5 % 2 == 0 ? Sim.Core.Stores.FloorMode.Intervention : Sim.Core.Stores.FloorMode.Deficiency));
        }
        return log;
    }

    private static SimState RunWithTraffic(int ticks)
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        // Glut every grain market (the stand-in wants half as much), so floors find unsold grain to stockpile.
        int grain = TestCommands.Product("grain"), products = TestData.Static.Products.Count;
        for (int r = 0; r < state.Regions.Count; r++)
            state.Markets.StandInBase[r * products + grain] /= 2;
        RunTo(state, ticks, TrafficLog());
        return state;
    }

    private static void RunTo(SimState state, int tick, CommandLog log)
    {
        while (state.Tick < tick)
            SimTick.Run(state, log.ForTick(state.Tick));
    }

    private static MemoryStream ToStream(Action<Stream> write)
    {
        var stream = new MemoryStream();
        write(stream);
        stream.Position = 0;
        return stream;
    }

    private static byte[] SaveBytes(SimState state) => ToStream(s => SaveGame.Write(state, s)).ToArray();

    private static string Describe(in Command c) =>
        $"{c.Tick}/{c.PlayerSlot}/{c.Sequence}/{c.Type}/{c.Target0}/{c.Target1}/{c.Value0}/{c.Value1}";

    private static void AssertEveryArrayHasNonZeroData(SimState state)
    {
        var visitor = new NonZeroChecker { Empty = new List<string>() };
        SimStateFields.Visit(state, ref visitor);
        // Pops.Underemployed can be all zero in this run: since 3.3a's start no one takes a
        // lower-paid job in its first 400 days. Visit_CoversEverySimStateField and
        // StateHashTests.EveryField_AffectsTheHash still check it is saved and hashed.
        visitor.Empty.Remove("Pops.Underemployed");
        Assert.True(visitor.Empty.Count == 0, "All-zero after running: " + string.Join(", ", visitor.Empty));
    }

    private struct NonZeroChecker : IStateFieldVisitor
    {
        public List<string> Empty;
        public void Count(string name, int value) { if (value == 0) Empty.Add(name); }
        public void Tick(ref int tick) { if (tick == 0) Empty.Add(nameof(SimState.Tick)); }
        public void Random(SimRandom random) { }
        public void Array<T>(string name, T[] array) where T : unmanaged
        {
            // Fields that are legitimately all zero in a generated world; StateHashTests still
            // proves they are saved. Regions.Kind: every Phase 1 region is Earth (0).
            // AutomationAugmentation: 2037 automation is all displacement (spec 5.3).
            // Markets.Basis: the test world starts every region balanced, so no benchmark
            // market's gap reaches the 1% dead band in a 400-day run with no shock.
            if (name == "Regions.Kind" || name == "Establishments.AutomationAugmentation" || name == "Markets.Basis")
                return;
            var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(array.AsSpan());
            if (bytes.IndexOfAnyExcept((byte)0) < 0)
                Empty.Add(name);
        }
    }
}

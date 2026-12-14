using System.Runtime.InteropServices;
using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Stores;

namespace Sim.Tests;

public class CommandTests
{
    private static readonly Fixed Three = Fixed.FromRatio(3, 10);
    private static readonly Fixed Seven = Fixed.FromRatio(7, 10);
    private static int Grain => TestCommands.Product("grain");

    /// <summary>A legal command: slot <paramref name="slot"/> (nation <paramref name="slot"/>) sets its producer subsidy on <paramref name="product"/>.</summary>
    private static Command Subsidy(int tick, byte slot, int sequence, int product, Fixed rate) =>
        Command.SetSubsidy(tick, slot, sequence, product, SubsidyKind.Producer, rate);

    private static Fixed ProducerRate(SimState state, int nation, int product) =>
        state.Nations.SubsidyRate[NationStore.SubsidyIndex(nation, product, state.Data.Products.Count, SubsidyKind.Producer)];

    // ---- Validation ----

    [Fact]
    public void Validate_AcceptsALegalCommand()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Subsidy(0, 0, 0, Grain, Three)));
    }

    [Fact]
    public void Validate_RejectsBadInputWithoutThrowing()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        int products = state.Data.Products.Count;

        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Subsidy(0, 0, 0, -1, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Subsidy(0, 0, 0, products, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Subsidy(0, 0, 0, int.MinValue, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetSubsidy(0, 0, 0, Grain, (SubsidyKind)3, Three)));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Subsidy(0, 0, 0, Grain, Fixed.FromRaw(-1))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Subsidy(0, 0, 0, Grain, Fixed.FromRaw(Fixed.Scale + 1))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Subsidy(0, 0, 0, Grain, Fixed.MaxValue)));
        Assert.Equal(CommandResult.UnknownType, CommandProcessor.Validate(state, new Command(0, 0, 0, (CommandType)999)));
        Assert.Equal(CommandResult.UnknownType, CommandProcessor.Validate(state, new Command(0, 0, 0, CommandType.None)));
        Assert.Equal(CommandResult.UnknownType, CommandProcessor.Validate(state, new Command(0, 0, 0, (CommandType)1))); // the removed debug command
    }

    [Fact]
    public void SetSubsidy_AcceptsGoodsAndNetworks_NotHousingOrServices()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        foreach (string id in new[] { "grain", "steel", "cars", "electricity", "compute", "telecoms" })
            Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Subsidy(0, 0, 0, TestCommands.Product(id), Three)));
        foreach (string id in new[] { "housing", "healthcare", "administration" })
            Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Subsidy(0, 0, 0, TestCommands.Product(id), Three)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Subsidy(0, 0, 0, Grain, Fixed.Zero)));
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Subsidy(0, 0, 0, Grain, Fixed.One)));
    }

    [Fact]
    public void SetSubsidy_SetsTheIssuingNationsRateOnly()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        var before = (Fixed[])state.Nations.SubsidyRate.Clone();
        CommandProcessor.ApplyAll(state, new[] { Command.SetSubsidy(0, 2, 0, Grain, SubsidyKind.ConsumerPops, Three) });

        int changed = NationStore.SubsidyIndex(2, Grain, state.Data.Products.Count, SubsidyKind.ConsumerPops);
        Assert.Equal(Three, state.Nations.SubsidyRate[changed]);
        for (int i = 0; i < before.Length; i++)
            if (i != changed)
                Assert.Equal(before[i], state.Nations.SubsidyRate[i]);
    }

    [Fact]
    public void SetServicePublicShare_ActsOnlyOnTheSlotsOwnStates_AndNotOnAdministration()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        int own = TestCommands.StateOf(state, nation: 0), foreign = TestCommands.StateOf(state, nation: 1);
        int healthcare = TestCommands.Product("healthcare") - state.Data.FirstService;
        int administration = TestCommands.Product("administration") - state.Data.FirstService;

        Assert.Equal(CommandResult.NotYourNation, CommandProcessor.Validate(state, Command.SetServicePublicShare(0, 0, 0, foreign, healthcare, Three)));
        Assert.Equal(CommandResult.NotAllowed, CommandProcessor.Validate(state, Command.SetServicePublicShare(0, 0, 0, own, administration, Fixed.One)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetServicePublicShare(0, 0, 0, state.States.Count, healthcare, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetServicePublicShare(0, 0, 0, own, state.Data.ServiceCount, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.SetServicePublicShare(0, 0, 0, own, -1, Three)));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.SetServicePublicShare(0, 0, 0, own, healthcare, Fixed.FromRatio(3, 2))));

        var before = (Fixed[])state.Services.ProvisionPublicShare.Clone();
        CommandProcessor.ApplyAll(state, new[] { Command.SetServicePublicShare(0, 0, 0, own, healthcare, Three) });
        int row = own * state.Data.ServiceCount + healthcare;
        for (int r = 0; r < before.Length; r++)
            Assert.Equal(r == row ? Three : before[r], state.Services.ProvisionPublicShare[r]);
    }

    [Fact]
    public void Validate_RejectsASlotWithoutANation()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        state.Slots.Nation[3] = -1; // as a corporation slot would be (later phases)
        Assert.Equal(CommandResult.SlotHasNoNation, CommandProcessor.Validate(state, Subsidy(0, 3, 0, Grain, Three)));
    }

    // ---- Applying within a tick ----

    [Fact]
    public void Run_AppliesCommandsBeforeAnySystem()
    {
        // Applying the command in Run must equal setting the field by hand just before the tick.
        var viaCommand = TestWorldGenerator.Generate(TestData.Static, 2037);
        var byHand = TestWorldGenerator.Generate(TestData.Static, 2037);

        SimTick.Run(viaCommand, new[] { Subsidy(0, 0, 0, Grain, Three) });
        byHand.Nations.SubsidyRate[NationStore.SubsidyIndex(0, Grain, byHand.Data.Products.Count, SubsidyKind.Producer)] = Three;
        SimTick.Run(byHand);

        Assert.Equal(StateHash.Compute(byHand), StateHash.Compute(viaCommand));
    }

    [Fact]
    public void RejectedCommands_ChangeNothing()
    {
        var withBadCommands = TestWorldGenerator.Generate(TestData.Static, 2037);
        var withNone = TestWorldGenerator.Generate(TestData.Static, 2037);
        var commands = new[]
        {
            Subsidy(0, 0, 0, -1, Three),
            Subsidy(0, 0, 1, Grain, Fixed.FromInt(11)),
            new Command(0, 0, 2, (CommandType)999, 1, 2, 3, 4),
        };
        var results = new CommandResult[commands.Length];

        SimTick.Run(withBadCommands, commands, results);
        SimTick.Run(withNone);

        Assert.Equal(new[] { CommandResult.TargetOutOfRange, CommandResult.ValueOutOfRange, CommandResult.UnknownType }, results);
        Assert.Equal(StateHash.Compute(withNone), StateHash.Compute(withBadCommands));
    }

    [Fact]
    public void SameTickCommands_ApplyInSequenceOrder()
    {
        // Two commands on the same rate don't commute: the later one wins.
        var threeThenSeven = TestWorldGenerator.Generate(TestData.Static, 2037);
        var sevenThenThree = TestWorldGenerator.Generate(TestData.Static, 2037);

        CommandProcessor.ApplyAll(threeThenSeven, new[]
        {
            Subsidy(0, 0, 0, Grain, Three),
            Subsidy(0, 0, 1, Grain, Seven),
        });
        CommandProcessor.ApplyAll(sevenThenThree, new[]
        {
            Subsidy(0, 0, 0, Grain, Seven),
            Subsidy(0, 0, 1, Grain, Three),
        });

        Assert.Equal(Seven, ProducerRate(threeThenSeven, 0, Grain));
        Assert.Equal(Three, ProducerRate(sevenThenThree, 0, Grain));
        Assert.NotEqual(StateHash.Compute(threeThenSeven), StateHash.Compute(sevenThenThree));
    }

    [Fact]
    public void ApplyAll_ThrowsOnCallerBugsBeforeChangingAnything()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        ulong before = StateHash.Compute(state);

        // A good first command, then one for the wrong tick: nothing may be applied.
        Assert.Throws<ArgumentException>(() => CommandProcessor.ApplyAll(state, new[]
        {
            Subsidy(0, 0, 0, Grain, Three),
            Subsidy(1, 0, 1, Grain, Three),
        }));
        // Out of order: slot 1 before slot 0.
        Assert.Throws<ArgumentException>(() => CommandProcessor.ApplyAll(state, new[]
        {
            Subsidy(0, 1, 0, Grain, Three),
            Subsidy(0, 0, 0, Grain, Three),
        }));
        // Duplicate (slot, sequence).
        Assert.Throws<ArgumentException>(() => CommandProcessor.ApplyAll(state, new[]
        {
            Subsidy(0, 0, 3, Grain, Three),
            Subsidy(0, 0, 3, Grain, Three),
        }));

        Assert.Equal(before, StateHash.Compute(state));
    }

    [Fact]
    public void Run_WithCommands_AllocatesNothing()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        var log = new CommandLog();
        for (int tick = 0; tick < 130; tick++)
            log.Add(Subsidy(tick, 0, 0, Grain, tick % 2 == 0 ? Three : Seven));
        var results = new CommandResult[1];

        for (int i = 0; i < 30; i++)
            SimTick.Run(state, log.ForTick(state.Tick), results); // warm up

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
            SimTick.Run(state, log.ForTick(state.Tick), results);
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    // ---- Replaying a log ----

    [Fact]
    public void ReplayingALog_IsDeterministicAndTheCommandsMatter()
    {
        var log = new CommandLog();
        for (int tick = 0; tick < 200; tick += 10)
        {
            log.Add(Subsidy(tick, 0, 0, Grain, tick % 20 == 0 ? Three : Seven));
            log.Add(Command.SetSubsidy(tick, 1, 0, Grain, SubsidyKind.ConsumerPops, Seven));
        }

        ulong first = RunWithLog(log, ticks: 200);
        ulong second = RunWithLog(log, ticks: 200);
        ulong withoutCommands = RunWithLog(new CommandLog(), ticks: 200);

        Assert.Equal(first, second);
        Assert.NotEqual(first, withoutCommands);
    }

    private static ulong RunWithLog(CommandLog log, int ticks)
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        for (int i = 0; i < ticks; i++)
            SimTick.Run(state, log.ForTick(state.Tick));
        return StateHash.Compute(state);
    }

    // ---- CommandLog ----

    [Fact]
    public void Log_ReturnsEachTicksSlice()
    {
        var log = new CommandLog(initialCapacity: 1); // forces growth
        log.Add(Subsidy(2, 0, 0, 1, Three));
        log.Add(Subsidy(2, 0, 1, 2, Three));
        log.Add(Subsidy(2, 3, 0, 3, Three));
        log.Add(Subsidy(5, 0, 0, 4, Three));

        Assert.Equal(4, log.Count);
        Assert.Equal(0, log.ForTick(0).Length);
        Assert.Equal(0, log.ForTick(1).Length);
        Assert.Equal(new[] { 1, 2, 3 }, Targets(log.ForTick(2)));
        Assert.Equal(0, log.ForTick(3).Length);
        Assert.Equal(new[] { 4 }, Targets(log.ForTick(5)));
        Assert.Equal(0, log.ForTick(6).Length);
    }

    [Fact]
    public void Log_RejectsOutOfOrderAdds()
    {
        var log = new CommandLog();
        log.Add(Subsidy(5, 1, 4, 0, Three));

        Assert.Throws<ArgumentException>(() => log.Add(Subsidy(4, 1, 9, 0, Three)));  // earlier tick
        Assert.Throws<ArgumentException>(() => log.Add(Subsidy(5, 0, 9, 0, Three)));  // earlier slot
        Assert.Throws<ArgumentException>(() => log.Add(Subsidy(5, 1, 4, 0, Three)));  // same sequence
        log.Add(Subsidy(5, 1, 5, 0, Three));
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public void Command_IsAPlainFixedSizeValue()
    {
        // No references inside, so a command array is plain data the GC never scans. The 40 bytes
        // include padding with unspecified contents, so any log format or hash must write the
        // fields one by one, never dump the raw bytes.
        Assert.False(System.Runtime.CompilerServices.RuntimeHelpers.IsReferenceOrContainsReferences<Command>());
        Assert.Equal(40, Marshal.SizeOf<Command>());
    }

    private static int[] Targets(ReadOnlySpan<Command> commands)
    {
        var targets = new int[commands.Length];
        for (int i = 0; i < commands.Length; i++)
            targets[i] = commands[i].Target0;
        return targets;
    }

    [Fact]
    public void Validate_RejectsASlotThatDoesNotExist()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 7, new TestWorldConfig { ProvinceCount = 10 });
        var command = Subsidy(0, (byte)state.Slots.Count, 0, Grain, Three);
        Assert.Equal(CommandResult.UnknownSlot, CommandProcessor.Validate(state, command));
    }
}

using System.Runtime.InteropServices;
using Sim.Core;
using Sim.Core.Commands;

namespace Sim.Tests;

// STOPGAP(SG-006): the debug command stands in for real commands here. When it is removed,
// rewrite these tests against a real command kind.
public class CommandTests
{
    private static readonly Fixed Three = Fixed.FromInt(3);
    private static readonly Fixed Seven = Fixed.FromInt(7);

    // ---- Validation ----

    [Fact]
    public void Validate_AcceptsALegalCommand()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        Assert.Equal(CommandResult.Ok, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: 5, Three)));
    }

    [Fact]
    public void Validate_RejectsBadInputWithoutThrowing()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);

        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: -1, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: state.Pops.Count, Three)));
        Assert.Equal(CommandResult.TargetOutOfRange, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: int.MinValue, Three)));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: 5, Fixed.FromRaw(-1))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: 5, Fixed.FromRaw(10 * Fixed.Scale + 1))));
        Assert.Equal(CommandResult.ValueOutOfRange, CommandProcessor.Validate(state, Command.DebugSetPopWealth(0, 0, 0, pop: 5, Fixed.MaxValue)));
        Assert.Equal(CommandResult.UnknownType, CommandProcessor.Validate(state, new Command(0, 0, 0, (CommandType)999)));
        Assert.Equal(CommandResult.UnknownType, CommandProcessor.Validate(state, new Command(0, 0, 0, CommandType.None)));
    }

    // ---- Applying within a tick ----

    [Fact]
    public void Run_AppliesCommandsBeforeAnySystem()
    {
        // Applying the command in Run must equal setting the field by hand just before the tick.
        var viaCommand = TestWorldGenerator.Generate(TestData.Static, 2037);
        var byHand = TestWorldGenerator.Generate(TestData.Static, 2037);

        SimTick.Run(viaCommand, new[] { Command.DebugSetPopWealth(0, 0, 0, pop: 5, Three) });
        byHand.Pops.Wealth[5] = Three;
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
            Command.DebugSetPopWealth(0, 0, 0, pop: -1, Three),
            Command.DebugSetPopWealth(0, 0, 1, pop: 5, Fixed.FromInt(11)),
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
        // Two commands on the same pop don't commute: the later one wins.
        var threeThenSeven = TestWorldGenerator.Generate(TestData.Static, 2037);
        var sevenThenThree = TestWorldGenerator.Generate(TestData.Static, 2037);

        CommandProcessor.ApplyAll(threeThenSeven, new[]
        {
            Command.DebugSetPopWealth(0, 0, 0, pop: 5, Three),
            Command.DebugSetPopWealth(0, 0, 1, pop: 5, Seven),
        });
        CommandProcessor.ApplyAll(sevenThenThree, new[]
        {
            Command.DebugSetPopWealth(0, 0, 0, pop: 5, Seven),
            Command.DebugSetPopWealth(0, 0, 1, pop: 5, Three),
        });

        Assert.Equal(Seven, threeThenSeven.Pops.Wealth[5]);
        Assert.Equal(Three, sevenThenThree.Pops.Wealth[5]);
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
            Command.DebugSetPopWealth(0, 0, 0, pop: 5, Three),
            Command.DebugSetPopWealth(1, 0, 1, pop: 6, Three),
        }));
        // Out of order: slot 1 before slot 0.
        Assert.Throws<ArgumentException>(() => CommandProcessor.ApplyAll(state, new[]
        {
            Command.DebugSetPopWealth(0, 1, 0, pop: 5, Three),
            Command.DebugSetPopWealth(0, 0, 0, pop: 6, Three),
        }));
        // Duplicate (slot, sequence).
        Assert.Throws<ArgumentException>(() => CommandProcessor.ApplyAll(state, new[]
        {
            Command.DebugSetPopWealth(0, 0, 3, pop: 5, Three),
            Command.DebugSetPopWealth(0, 0, 3, pop: 6, Three),
        }));

        Assert.Equal(before, StateHash.Compute(state));
    }

    [Fact]
    public void Run_WithCommands_AllocatesNothing()
    {
        var state = TestWorldGenerator.Generate(TestData.Static, 2037);
        var log = new CommandLog();
        for (int tick = 0; tick < 130; tick++)
            log.Add(Command.DebugSetPopWealth(tick, 0, 0, pop: tick, Three));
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
            log.Add(Command.DebugSetPopWealth(tick, 0, 0, pop: tick * 3, Three));
            log.Add(Command.DebugSetPopWealth(tick, 1, 0, pop: tick * 3 + 1, Seven));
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
        log.Add(Command.DebugSetPopWealth(2, 0, 0, 1, Three));
        log.Add(Command.DebugSetPopWealth(2, 0, 1, 2, Three));
        log.Add(Command.DebugSetPopWealth(2, 3, 0, 3, Three));
        log.Add(Command.DebugSetPopWealth(5, 0, 0, 4, Three));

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
        log.Add(Command.DebugSetPopWealth(5, 1, 4, 0, Three));

        Assert.Throws<ArgumentException>(() => log.Add(Command.DebugSetPopWealth(4, 1, 9, 0, Three)));  // earlier tick
        Assert.Throws<ArgumentException>(() => log.Add(Command.DebugSetPopWealth(5, 0, 9, 0, Three)));  // earlier slot
        Assert.Throws<ArgumentException>(() => log.Add(Command.DebugSetPopWealth(5, 1, 4, 0, Three)));  // same sequence
        log.Add(Command.DebugSetPopWealth(5, 1, 5, 0, Three));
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
        var command = Command.DebugSetPopWealth(0, (byte)state.Slots.Count, 0, pop: 5, Fixed.FromInt(3));
        Assert.Equal(CommandResult.UnknownSlot, CommandProcessor.Validate(state, command));
    }
}

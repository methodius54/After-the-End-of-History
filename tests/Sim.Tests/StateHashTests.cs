using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Sim.Core;

namespace Sim.Tests;

public class StateHashTests
{
    // ---- The FNV-1a core matches the reference ----

    /// <summary>
    /// Vectors from fnv1a_64_vector[] in test_fnv.c of the reference implementation
    /// (https://github.com/lcn2/fnv). Strings are hashed without a trailing NUL.
    /// </summary>
    [Theory]
    [InlineData("", 0xcbf29ce484222325UL)]
    [InlineData("a", 0xaf63dc4c8601ec8cUL)]
    [InlineData("b", 0xaf63df4c8601f1a5UL)]
    [InlineData("fo", 0x08985907b541d342UL)]
    [InlineData("foo", 0xdcb27518fed9d577UL)]
    [InlineData("foobar", 0x85944171f73967e8UL)]
    public void Fnv1a_MatchesReferenceVectors(string input, ulong expected)
    {
        var bytes = Encoding.ASCII.GetBytes(input);
        Assert.Equal(expected, StateHash.AddBytes(StateHash.OffsetBasis, bytes));
    }

    // ---- Whole-state behaviour ----

    [Fact]
    public void SameSeed_GivesSameHash()
    {
        Assert.Equal(
            StateHash.Compute(TestWorldGenerator.Generate(2037)),
            StateHash.Compute(TestWorldGenerator.Generate(2037)));
    }

    [Fact]
    public void Compute_DoesNotChangeTheState()
    {
        var state = TestWorldGenerator.Generate(2037);
        ulong first = StateHash.Compute(state);
        Assert.Equal(first, StateHash.Compute(state)); // e.g. reading the RNG must not advance it
    }

    [Fact]
    public void Compute_AllocatesNothing()
    {
        var state = TestWorldGenerator.Generate(2037);
        StateHash.Compute(state); // warm up, so JIT compilation isn't counted

        long before = GC.GetAllocatedBytesForCurrentThread();
        StateHash.Compute(state);
        long after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(0, after - before);
    }

    /// <summary>
    /// Guards against a new SimState field being left out of the hash. Changes every field,
    /// one at a time (via reflection, so new fields are found automatically), and checks the hash
    /// changes each time. A field of a type this test doesn't know how to change fails the test,
    /// so whoever adds it must teach both StateHash and this test about it.
    /// </summary>
    [Fact]
    public void EveryField_AffectsTheHash()
    {
        var state = TestWorldGenerator.Generate(2037);
        ulong original = StateHash.Compute(state);
        var fields = SimStateReflection.AllFields(state).ToList();
        Assert.NotEmpty(fields);

        foreach (var (name, owner, field) in fields)
        {
            object? value = field.GetValue(owner);
            Action restore = Mutate(field, owner, name, value);

            Assert.True(StateHash.Compute(state) != original, $"Changing SimState.{name} did not change the hash.");

            restore();
            Assert.Equal(original, StateHash.Compute(state));
        }
    }

    /// <summary>Changes one field (or one array element) and returns how to undo it.</summary>
    private static Action Mutate(FieldInfo field, object owner, string name, object? value)
    {
        switch (value)
        {
            case int number:
                // Includes readonly counts: reflection may set readonly instance fields.
                field.SetValue(owner, number + 1);
                return () => field.SetValue(owner, number);

            case SimRandom random:
                var saved = new ulong[SimRandom.StateLength];
                random.CopyStateTo(saved);
                random.NextUInt64();
                return () => field.SetValue(owner, SimRandom.FromState(saved));

            case int[] a: { int i = a.Length / 2, old = a[i]; a[i]++; return () => a[i] = old; }
            case short[] a: { int i = a.Length / 2; short old = a[i]; a[i]++; return () => a[i] = old; }
            case byte[] a: { int i = a.Length / 2; byte old = a[i]; a[i]++; return () => a[i] = old; }
            case bool[] a: { int i = a.Length / 2; bool old = a[i]; a[i] = !old; return () => a[i] = old; }
            case Fixed[] a: { int i = a.Length / 2; var old = a[i]; a[i] = old + Fixed.FromRaw(1); return () => a[i] = old; }

            default:
                throw new Xunit.Sdk.XunitException(
                    $"SimState.{name} has type {field.FieldType}, which this test can't mutate. " +
                    "Add it to StateHash.Compute (and the save), then teach this test to change it.");
        }
    }

    // ---- Assumptions the byte-level hashing relies on ----

    [Fact]
    public void FixedArray_ViewedAsLongs_GivesRawValues()
    {
        // StateHash (and later the save) treats a Fixed[] as raw longs. If Fixed ever gains a
        // second field, this fails, rather than the hash silently covering the wrong bytes.
        Assert.Equal(sizeof(long), Marshal.SizeOf<Fixed>());
        var values = new[] { Fixed.FromRaw(1), Fixed.FromRaw(-2), Fixed.MaxValue };
        Assert.Equal(new[] { 1L, -2L, long.MaxValue }, MemoryMarshal.Cast<Fixed, long>(values).ToArray());
    }

    [Fact]
    public void ThisMachine_IsLittleEndian()
    {
        Assert.True(BitConverter.IsLittleEndian);
    }
}

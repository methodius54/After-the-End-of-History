using System.Reflection;
using Sim.Core;

namespace Sim.Tests;

/// <summary>
/// Every field of a <see cref="SimState"/>, looking inside its stores (the classes in
/// <c>Sim.Core.Stores</c>). Used by the tests that check every field is hashed and saved.
/// </summary>
internal static class SimStateReflection
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>A field, the object that holds it, and its visit name ("Tick", "Pops.Size").</summary>
    internal readonly record struct StateField(string Name, object Owner, FieldInfo Field);

    internal static IEnumerable<StateField> AllFields(SimState state)
    {
        foreach (var field in typeof(SimState).GetFields(Instance))
        {
            // The game data isn't state: it never changes, and saves check it by its hash.
            if (field.FieldType == typeof(Sim.Core.Data.StaticData))
                continue;
            // Per-tick work buffers aren't state either: each tick overwrites them before use.
            if (field.FieldType == typeof(SimScratch))
                continue;
            if (IsStore(field.FieldType))
            {
                object store = field.GetValue(state)!;
                foreach (var inner in field.FieldType.GetFields(Instance))
                    yield return new StateField($"{field.Name}.{inner.Name}", store, inner);
            }
            else
            {
                yield return new StateField(field.Name, state, field);
            }
        }
    }

    private static bool IsStore(Type type) => type.Namespace == "Sim.Core.Stores";
}

using Sim.Core;
using Sim.Core.Commands;
using Sim.Core.Stores;
using Sim.Core.Systems;

namespace Sim.Tests;

/// <summary>Helpers for tests that issue commands.</summary>
internal static class TestCommands
{
    /// <summary>A product's index by its id in <c>data/products.csv</c>.</summary>
    public static int Product(string id)
    {
        int p = Array.IndexOf(TestData.Static.Products.Id, id);
        Assert.True(p >= 0, $"no product '{id}'");
        return p;
    }

    /// <summary>The first state the nation owns.</summary>
    public static int StateOf(SimState state, int nation)
    {
        for (int s = 0; s < state.States.Count; s++)
            if (state.States.Owner[s] == nation)
                return s;
        throw new InvalidOperationException($"nation {nation} owns no state");
    }

    /// <summary>The products a subsidy may target: goods other than housing, and networks.</summary>
    public static int[] Subsidisable()
    {
        var products = TestData.Static.Products;
        var list = new List<int>();
        for (int p = 0; p < products.Count; p++)
            if (Markets.IsRegionalProduct(products, p))
                list.Add(p);
        return list.ToArray();
    }

    /// <summary>
    /// Realistic policy traffic for one slot on one tick: a legal subsidy (product, kind and a
    /// rate up to 50% drawn from <paramref name="random"/>), sometimes followed by one that
    /// validation rejects. Returns the next sequence number.
    /// </summary>
    public static int AddTraffic(CommandLog log, SimRandom random, int tick, byte slot, int sequence, bool changeRate = false)
    {
        int[] products = Subsidisable();
        int product = products[random.NextInt(products.Length)];
        var kind = (SubsidyKind)random.NextInt(NationStore.SubsidyKinds);
        var rate = Fixed.FromRaw(random.NextInt((int)Fixed.Scale / 2 + 1));
        if (changeRate)
            rate = Fixed.FromRatio(1, 2) - rate + Fixed.FromRaw(1); // a different, still valid value
        log.Add(Command.SetSubsidy(tick, slot, sequence++, product, kind, rate));

        switch (random.NextInt(4))
        {
            case 0: log.Add(Command.SetSubsidy(tick, slot, sequence++, -5, kind, rate)); break;          // bad product
            case 1: log.Add(Command.SetSubsidy(tick, slot, sequence++, product, kind, Fixed.FromInt(50))); break; // bad rate
            case 2: log.Add(new Command(tick, slot, sequence++, (CommandType)777, 1, 2, 3, 4)); break;  // unknown kind
        }
        return sequence;
    }
}

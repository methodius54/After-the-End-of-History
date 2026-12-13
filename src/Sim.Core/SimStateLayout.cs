namespace Sim.Core
{
    /// <summary>
    /// Checks the structural invariants every system relies on: states, provinces and pops are
    /// laid out in contiguous ranges that cover everything, every back-reference agrees with the
    /// ranges, and every owner index is valid. Run on loaded saves, so a corrupt or tampered file
    /// fails with a message instead of crashing a system later.
    /// </summary>
    public static class SimStateLayout
    {
        /// <summary>A description of the first problem found, or null if the layout is consistent.</summary>
        public static string? FindProblem(SimState state)
        {
            int nextProvince = 0;
            int nextPop = 0;
            for (int s = 0; s < state.States.Count; s++)
            {
                if ((uint)state.States.Owner[s] >= (uint)state.NationCount)
                    return $"state {s} has owner {state.States.Owner[s]}, but there are {state.NationCount} nations.";
                if (state.States.ProvinceStart[s] != nextProvince || state.States.ProvinceCount[s] <= 0)
                    return $"state {s}'s provinces don't start right after the previous state's, or it has none.";
                if (state.States.PopStart[s] != nextPop)
                    return $"state {s}'s pops don't start right after the previous state's.";

                // Compare against the space left rather than adding first: a crafted count near
                // int.MaxValue would overflow the addition.
                if (state.States.ProvinceCount[s] > state.Provinces.Count - nextProvince)
                    return $"state {s}'s provinces run past the last province.";
                int provinceEnd = nextProvince + state.States.ProvinceCount[s];

                for (int p = nextProvince; p < provinceEnd; p++)
                {
                    if (state.Provinces.State[p] != s)
                        return $"province {p} says it is in state {state.Provinces.State[p]}, but state {s}'s range holds it.";
                    if (state.Provinces.PopStart[p] != nextPop || state.Provinces.PopCount[p] <= 0)
                        return $"province {p}'s pops don't start right after the previous province's, or it has none.";

                    if (state.Provinces.PopCount[p] > state.Pops.Count - nextPop)
                        return $"province {p}'s pops run past the last pop.";
                    int popEnd = nextPop + state.Provinces.PopCount[p];
                    for (int i = nextPop; i < popEnd; i++)
                    {
                        if (state.Pops.Province[i] != p)
                            return $"pop {i} says it is in province {state.Pops.Province[i]}, but province {p}'s range holds it.";
                    }
                    nextPop = popEnd;
                }

                if (state.States.PopCount[s] != nextPop - state.States.PopStart[s])
                    return $"state {s}'s pop count disagrees with its provinces' pops.";
                nextProvince = provinceEnd;
            }

            if (nextProvince != state.Provinces.Count)
                return $"states cover {nextProvince} provinces, but there are {state.Provinces.Count}.";
            if (nextPop != state.Pops.Count)
                return $"provinces cover {nextPop} pops, but there are {state.Pops.Count}.";
            return null;
        }
    }
}

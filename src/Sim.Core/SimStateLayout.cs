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
            for (int s = 0; s < state.StateCount; s++)
            {
                if ((uint)state.StateOwner[s] >= (uint)state.NationCount)
                    return $"state {s} has owner {state.StateOwner[s]}, but there are {state.NationCount} nations.";
                if (state.StateProvinceStart[s] != nextProvince || state.StateProvinceCount[s] <= 0)
                    return $"state {s}'s provinces don't start right after the previous state's, or it has none.";
                if (state.StatePopStart[s] != nextPop)
                    return $"state {s}'s pops don't start right after the previous state's.";

                // Compare against the space left rather than adding first: a crafted count near
                // int.MaxValue would overflow the addition.
                if (state.StateProvinceCount[s] > state.ProvinceCount - nextProvince)
                    return $"state {s}'s provinces run past the last province.";
                int provinceEnd = nextProvince + state.StateProvinceCount[s];

                for (int p = nextProvince; p < provinceEnd; p++)
                {
                    if (state.ProvinceState[p] != s)
                        return $"province {p} says it is in state {state.ProvinceState[p]}, but state {s}'s range holds it.";
                    if (state.ProvincePopStart[p] != nextPop || state.ProvincePopCount[p] <= 0)
                        return $"province {p}'s pops don't start right after the previous province's, or it has none.";

                    if (state.ProvincePopCount[p] > state.PopCount - nextPop)
                        return $"province {p}'s pops run past the last pop.";
                    int popEnd = nextPop + state.ProvincePopCount[p];
                    for (int i = nextPop; i < popEnd; i++)
                    {
                        if (state.PopProvince[i] != p)
                            return $"pop {i} says it is in province {state.PopProvince[i]}, but province {p}'s range holds it.";
                    }
                    nextPop = popEnd;
                }

                if (state.StatePopCount[s] != nextPop - state.StatePopStart[s])
                    return $"state {s}'s pop count disagrees with its provinces' pops.";
                nextProvince = provinceEnd;
            }

            if (nextProvince != state.ProvinceCount)
                return $"states cover {nextProvince} provinces, but there are {state.ProvinceCount}.";
            if (nextPop != state.PopCount)
                return $"provinces cover {nextPop} pops, but there are {state.PopCount}.";
            return null;
        }
    }
}

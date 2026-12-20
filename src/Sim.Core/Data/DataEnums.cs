namespace Sim.Core.Data
{
    // Small enums for static data. Each is a byte, so arrays of them stay compact.
    // Java contrast: a C# enum is a named integer, not an object; it costs nothing at runtime.

    /// <summary>What a product is: a traded good, a network (electricity, compute, telecoms) or a service category.</summary>
    public enum ProductKind : byte { Good, Network, Service }

    /// <summary>A good's tier (Phase 1 spec 4.1). Networks and services have <see cref="None"/>.</summary>
    public enum GoodTier : byte { Raw, Intermediate, Advanced, Consumer, Military, Housing, None }

    /// <summary>How a product's price is set (Phase 1 spec 9.1).</summary>
    public enum PricingRegime : byte { Benchmark, Network, Markup, Rent, Service }

    /// <summary>The nine pop types (Phase 1 spec 5.4). The order is the column order of staffing mixes.</summary>
    public enum Occupation : byte
    {
        Farmers, Labourers, ServiceWorkers, Skilled, Military, Officials, Professionals, Technologists, Capitalists,
    }

    /// <summary>Education levels (Phase 1 spec 7.1, 8.1). A pop holds a share at each level.</summary>
    public enum EducationLevel : byte { Basic, Secondary, Tertiary, Advanced }

    /// <summary>Which automation applies to a line (Phase 1 spec 5.3).</summary>
    public enum AutomationPath : byte { Physical, Cognitive }

    /// <summary>Whether a generation is available at the start or needs technology.</summary>
    public enum TechUnlock : byte { Known, Tech }

    /// <summary>The four playable majors, the columns of the 2037 base automation table.</summary>
    public enum Major : byte { UnitedStates, Europe, China, Russia }

    /// <summary>What a generation modifier changes in its line's base recipe.</summary>
    public enum ModifierTarget : byte
    {
        Output, Staff, Electricity, Upkeep, Compute, WindPotential,
        /// <summary>One input, named by the modifier's product.</summary>
        Input,
        /// <summary>Every input except business services.</summary>
        AllInputs,
    }

    /// <summary>How a generation modifier combines with the base value.</summary>
    public enum ModifierOp : byte { Multiply, Add, Set }

    /// <summary>Counts that size the per-occupation and per-major columns.</summary>
    public static class DataCounts
    {
        public const int Occupations = 9;
        public const int EducationLevels = 4;
        /// <summary>Capital is held per generation, at most 3 per line (Phase 1 spec 5.2).</summary>
        public const int GenerationsPerLine = 3;
        public const int Majors = 4;
        public const int EmploymentStatuses = 5;
        /// <summary>Durables held as stocks per pop (spec 7.3: cars, consumer electronics, household goods).</summary>
        public const int Durables = 3;
    }

    /// <summary>
    /// Employment statuses of a pop's working-age members (Phase 1 spec 8.2), the columns of
    /// <c>Pops.EmploymentStatusShare</c>. Append only: part of the save format.
    /// </summary>
    public enum EmploymentStatus : byte { Formal, SelfEmployed, Gig, Informal, NotSeeking }
}

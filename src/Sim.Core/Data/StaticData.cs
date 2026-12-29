namespace Sim.Core.Data
{
    /// <summary>
    /// Read-only game data: products, buildings, production lines, generations, learning
    /// groups and the needs basket. Built once by <c>Sim.Scenario</c> from the files in
    /// <c>data/</c> and never changed by the sim, so it is not part of <see cref="SimState"/>.
    /// Like the stores, each table is structure-of-arrays indexed by id.
    /// </summary>
    /// <remarks>
    /// The arrays are public for speed, so nothing stops code writing to them. Don't: the sim
    /// treats this data as constant, and <see cref="StaticDataHash"/> lets saves and multiplayer
    /// peers check that everyone has the same data.
    /// </remarks>
    public sealed class StaticData
    {
        public readonly ProductTable Products;
        public readonly BuildingTable Buildings;
        public readonly LineTable Lines;
        public readonly GenerationTable Generations;
        public readonly NeedsTable Needs;
        /// <summary>Spec 7.6's substitutes for short goods (<c>substitutions.csv</c>, SPEC-038).</summary>
        public readonly SubstitutionTable Substitutions;
        public readonly CapitalClassTable CapitalClasses;
        /// <summary>Budget shares above needs and their products (spec 7.2).</summary>
        public readonly BudgetTable Budget;
        /// <summary>Per-occupation household rules (spec 7.2), in <see cref="Occupation"/> order.</summary>
        public readonly OccupationTable Occupations;
        /// <summary>Per-status tax rules (spec 8.2, 13.1), one row per <see cref="EmploymentStatus"/>.</summary>
        public readonly EmploymentStatusTable Statuses;
        /// <summary>e^(−x) by table, for tick code that reads one per pop (built once, not data).</summary>
        public readonly ExpNegativeTable ExpNegative;
        /// <summary>Each generation's resolved recipe, derived from <see cref="Lines"/> and <see cref="Generations"/>.</summary>
        public readonly GenerationRecipeTable Recipes;
        /// <summary>The goods each building keeps in input stock, derived from the recipes.</summary>
        public readonly StockSlotTable StockSlots;
        /// <summary>The networks and which buildings make them (derived).</summary>
        public readonly NetworkTable Networks;

        public StaticData(ProductTable products, BuildingTable buildings, LineTable lines,
            GenerationTable generations, NeedsTable needs, CapitalClassTable capitalClasses,
            BudgetTable budget, OccupationTable occupations, EmploymentStatusTable statuses,
            SubstitutionTable substitutions)
        {
            Substitutions = substitutions;
            Budget = budget;
            Occupations = occupations;
            Statuses = statuses;
            CapitalClasses = capitalClasses;
            Products = products;
            Buildings = buildings;
            Lines = lines;
            Generations = generations;
            Needs = needs;
            Recipes = GenerationRecipeTable.Build(lines, generations, products);
            StockSlots = StockSlotTable.Build(buildings, lines, generations, Recipes, products);
            Networks = NetworkTable.Build(products, buildings, lines);
            FirstService = products.Count;
            for (int p = products.Count - 1; p >= 0 && products.Kind[p] == ProductKind.Service; p--)
                FirstService = p;
            ServiceCount = products.Count - FirstService;
            for (int p = 0; p < FirstService; p++)
                if (products.Kind[p] == ProductKind.Service)
                    throw new System.ArgumentException("Service categories must come last in the product list.");
            ExpNegative = new ExpNegativeTable();
            RetailProduct = System.Array.IndexOf(products.Id, "retail_logistics");
            if (RetailProduct < 0)
                throw new System.ArgumentException("The product list needs retail_logistics, which carries the retail margin (spec 7.2).");
        }

        /// <summary>The retail and logistics service, which carries the 35% margin on goods (spec 7.2).</summary>
        public readonly int RetailProduct;

        /// <summary>The first service category's product index; categories are the last <see cref="ServiceCount"/> products.</summary>
        public readonly int FirstService;
        /// <summary>Number of service categories (9).</summary>
        public readonly int ServiceCount;
    }

    /// <summary>Goods, networks and service categories (Phase 1 spec 4.1, 4.2, Appendices A and D).</summary>
    public sealed class ProductTable
    {
        public readonly int Count;
        /// <summary>Data-file id, e.g. "crude_oil". For lookup while compiling and for display.</summary>
        public readonly string[] Id;
        public readonly string[] Name;
        public readonly string[] Unit;
        public readonly ProductKind[] Kind;
        public readonly GoodTier[] Tier;
        public readonly PricingRegime[] Pricing;
        /// <summary>Money units (1 = $1,000) per unit of the product.</summary>
        public readonly Fixed[] ReferencePrice;
        /// <summary>Units per stored price (Phase 1 spec 2.2).</summary>
        public readonly Fixed[] Batch;
        /// <summary>The gap rule's k per day (Phase 1 spec 9.2).</summary>
        public readonly Fixed[] DailyRate;
        public readonly bool[] IsStrategic;
        public readonly bool[] IsMadeToOrder;
        public readonly int[] LeadTimeMonths;
        /// <summary>Sector markup μ_sector of markup-priced goods (Phase 1 spec 9.3); zero for the rest.</summary>
        public readonly Fixed[] Markup;
        /// <summary>Service categories that can serve other states over telecoms (spec 4.2): business, finance, software.</summary>
        public readonly bool[] IsDigital;
        /// <summary>Service categories: OECD-average use per head, lots a year, the staff reference of quality (SPEC-028; *estimates*). 0 otherwise.</summary>
        public readonly Fixed[] QualityRefUse;

        public ProductTable(int count)
        {
            Count = count;
            Id = new string[count];
            Name = new string[count];
            Unit = new string[count];
            Kind = new ProductKind[count];
            Tier = new GoodTier[count];
            Pricing = new PricingRegime[count];
            ReferencePrice = new Fixed[count];
            Batch = new Fixed[count];
            DailyRate = new Fixed[count];
            IsStrategic = new bool[count];
            IsMadeToOrder = new bool[count];
            Markup = new Fixed[count];
            IsDigital = new bool[count];
            QualityRefUse = new Fixed[count];
            LeadTimeMonths = new int[count];
        }
    }

    /// <summary>Building types (Phase 1 spec 5.1). Each owns a contiguous range of lines.</summary>
    public sealed class BuildingTable
    {
        public readonly int Count;
        public readonly string[] Id;
        public readonly string[] Name;
        /// <summary>Grouping only: extraction, processing, advanced, consumer, defence, energy, services.</summary>
        public readonly string[] Category;
        public readonly bool[] StateOwnedOnly;
        /// <summary>On state-guided nations' default priority list of strategic sectors (Phase 1 spec 9.7).</summary>
        public readonly bool[] DefaultPriority;
        /// <summary>SPEC-019's N: the domestic sector corporation counts as this many equal firms in a market's HHI (spec 6; *estimates*).</summary>
        public readonly int[] EquivalentFirms;
        public readonly int[] LineStart;
        public readonly int[] LineCount;

        public BuildingTable(int count)
        {
            Count = count;
            Id = new string[count];
            Name = new string[count];
            Category = new string[count];
            StateOwnedOnly = new bool[count];
            DefaultPriority = new bool[count];
            EquivalentFirms = new int[count];
            LineStart = new int[count];
            LineCount = new int[count];
        }
    }

    /// <summary>
    /// Production lines: one recipe each, per level per day at 0% automation (Phase 1 spec
    /// Appendices B and C). Inputs and generations are contiguous ranges into flat arrays.
    /// </summary>
    public sealed class LineTable
    {
        public readonly int Count;
        /// <summary>"building/line", e.g. "steel_mill/direct_reduction".</summary>
        public readonly string[] Id;
        public readonly int[] Building;
        public readonly int[] Output;
        public readonly Fixed[] OutputQty;
        /// <summary>MWh a day at 0% automation.</summary>
        public readonly Fixed[] ElectricityAt0;
        public readonly AutomationPath[] Path;
        public readonly Fixed[] StaffAt0;
        public readonly Fixed[] StaffAt100;
        /// <summary>Occupation shares (0 to 1) at 0% automation: [line × <see cref="DataCounts.Occupations"/> + occupation].</summary>
        public readonly Fixed[] MixAt0;
        /// <summary>Occupation shares at 100% automation, laid out like <see cref="MixAt0"/>.</summary>
        public readonly Fixed[] MixAt100;
        /// <summary>The product paid as upkeep: industrial machinery, or chip-making tools for fabs.</summary>
        public readonly int[] UpkeepProduct;
        public readonly Fixed[] UpkeepAt0;
        public readonly Fixed[] UpkeepAt100;
        /// <summary>Robots a day at 100% automation, scaled by max(0, 2a − 1).</summary>
        public readonly Fixed[] RobotsAt100;
        /// <summary>2037 displacement automation: [line × <see cref="DataCounts.Majors"/> + major].</summary>
        public readonly Fixed[] BaseAutomation2037;
        /// <summary>Row of <see cref="StaticData.CapitalClasses"/>: κ, build time and wear (spec 10.1).</summary>
        public readonly int[] CapitalClass;

        public readonly int[] InputStart;
        public readonly int[] InputCount;
        public readonly int[] GenerationStart;
        public readonly int[] GenerationCount;

        /// <summary>Flat input list: the product and quantity per level per day.</summary>
        public readonly int[] InputProduct;
        public readonly Fixed[] InputQty;

        public LineTable(int count, int inputCount)
        {
            Count = count;
            Id = new string[count];
            Building = new int[count];
            Output = new int[count];
            OutputQty = new Fixed[count];
            ElectricityAt0 = new Fixed[count];
            Path = new AutomationPath[count];
            StaffAt0 = new Fixed[count];
            StaffAt100 = new Fixed[count];
            MixAt0 = new Fixed[count * DataCounts.Occupations];
            MixAt100 = new Fixed[count * DataCounts.Occupations];
            UpkeepProduct = new int[count];
            UpkeepAt0 = new Fixed[count];
            UpkeepAt100 = new Fixed[count];
            RobotsAt100 = new Fixed[count];
            BaseAutomation2037 = new Fixed[count * DataCounts.Majors];
            CapitalClass = new int[count];
            InputStart = new int[count];
            InputCount = new int[count];
            GenerationStart = new int[count];
            GenerationCount = new int[count];
            InputProduct = new int[inputCount];
            InputQty = new Fixed[inputCount];
        }
    }

    /// <summary>
    /// Technology generations (Phase 1 spec 5.2, 5.8). Every line has at least one; lines
    /// without listed generations get one implicit base generation. A generation's recipe is
    /// its line's base recipe changed by its modifiers.
    /// </summary>
    public sealed class GenerationTable
    {
        public readonly int Count;
        public readonly int[] Line;
        /// <summary>1-based generation number within the line.</summary>
        public readonly byte[] Number;
        public readonly string[] Name;
        public readonly TechUnlock[] Unlock;
        /// <summary>True for the generation whose recipe is the line's base recipe.</summary>
        public readonly bool[] IsBase;
        public readonly Fixed[] AutomationCeiling;
        public readonly Fixed[] LearningRate;
        public readonly Fixed[] LearningFloor;
        public readonly int[] ModifierStart;
        public readonly int[] ModifierCount;

        /// <summary>Flat modifier list.</summary>
        public readonly ModifierTarget[] ModifierTargetKind;
        /// <summary>The input product for <see cref="ModifierTarget.Input"/>, otherwise -1.</summary>
        public readonly int[] ModifierProduct;
        public readonly ModifierOp[] ModifierOperation;
        public readonly Fixed[] ModifierValue;

        public GenerationTable(int count, int modifierCount)
        {
            Count = count;
            Line = new int[count];
            Number = new byte[count];
            Name = new string[count];
            Unlock = new TechUnlock[count];
            IsBase = new bool[count];
            AutomationCeiling = new Fixed[count];
            LearningRate = new Fixed[count];
            LearningFloor = new Fixed[count];
            ModifierStart = new int[count];
            ModifierCount = new int[count];
            ModifierTargetKind = new ModifierTarget[modifierCount];
            ModifierProduct = new int[modifierCount];
            ModifierOperation = new ModifierOp[modifierCount];
            ModifierValue = new Fixed[modifierCount];
        }
    }

    /// <summary>Capital classes (Phase 1 spec 10.1). Spending mixes arrive with investment (M4).</summary>
    public sealed class CapitalClassTable
    {
        public readonly int Count;
        public readonly string[] Id;
        /// <summary>
        /// Capital-output ratio κ: one level of capacity ($1bn of output a year) needs
        /// κ × <see cref="MoneyUnitsPerLevelYear"/> money units of capital.
        /// </summary>
        public readonly Fixed[] Kappa;
        public readonly int[] BuildMonths;
        /// <summary>Structural wear a year, as a share of capital.</summary>
        public readonly Fixed[] Wear;

        /// <summary>A level's output in a year at reference price: $1bn = 1,000,000 money units (spec 2.3).</summary>
        public const long MoneyUnitsPerLevelYear = 1_000_000;

        public CapitalClassTable(int count)
        {
            Count = count;
            Id = new string[count];
            Kappa = new Fixed[count];
            BuildMonths = new int[count];
            Wear = new Fixed[count];
        }
    }

    /// <summary>The needs basket (Phase 1 spec Appendix E).</summary>
    /// <summary>
    /// Spec 7.6's substitution (SPEC-038): per row, a product that a pop partly replaces when it
    /// is short, its substitute (or −1 for none), the substitute's units per unit replaced (or by
    /// value), and the most of the product that may be replaced.
    /// </summary>
    public sealed class SubstitutionTable
    {
        public readonly int Count;
        public readonly int[] From;
        /// <summary>The substitute product, or −1 for none (the purchase is just not made).</summary>
        public readonly int[] To;
        /// <summary>Units of <see cref="To"/> per unit of <see cref="From"/> replaced; unused when <see cref="ByValue"/>.</summary>
        public readonly Fixed[] UnitsPerUnit;
        /// <summary>Whether the substitute is bought to the same money's worth instead of by units.</summary>
        public readonly bool[] ByValue;
        /// <summary>The largest share of the product that may be replaced (the spec's half).</summary>
        public readonly Fixed[] MaxShare;

        public SubstitutionTable(int count)
        {
            Count = count;
            From = new int[count];
            To = new int[count];
            UnitsPerUnit = new Fixed[count];
            ByValue = new bool[count];
            MaxShare = new Fixed[count];
        }
    }

    public sealed class NeedsTable
    {
        public readonly int Count;
        public readonly int[] Product;
        public readonly Fixed[] QtyPerPersonYear;

        public NeedsTable(int count)
        {
            Count = count;
            Product = new int[count];
            QtyPerPersonYear = new Fixed[count];
        }
    }

    /// <summary>
    /// Marginal budget shares of spending above needs (Phase 1 spec 7.2): per category, one share
    /// per income band (<see cref="Bands"/> columns, each column summing to 1); and the products
    /// each category buys, by value (<c>budget_products.csv</c>, SPEC-034), grouped by category.
    /// </summary>
    public sealed class BudgetTable
    {
        /// <summary>Income bands: under $10k, $10–30k, $30–80k, over $80k a head a year.</summary>
        public const int Bands = 4;

        public readonly int Count;
        public readonly string[] Id;
        /// <summary>[category × <see cref="Bands"/> + band].</summary>
        public readonly Fixed[] Share;
        /// <summary>The category's first row in the product arrays, and how many rows it has.</summary>
        public readonly int[] ProductStart;
        public readonly int[] ProductCount;
        /// <summary>Product rows, grouped by category.</summary>
        public readonly int[] Product;
        /// <summary>Share of the category's spending, by value; each category's rows sum to 1.</summary>
        public readonly Fixed[] Split;
        /// <summary>Per category: own-price elasticity ε of its share above needs (SPEC-035).</summary>
        public readonly Fixed[] PriceElasticity;
        /// <summary>Per category: substitution elasticity σ between its products (SPEC-035).</summary>
        public readonly Fixed[] Substitution;
        /// <summary>
        /// The durables (spec 7.3), in <c>budget_products.csv</c> order: the product, and its life
        /// in years. Indexes the columns of <c>Pops.DurableStock</c>.
        /// </summary>
        public readonly int[] DurableProduct = new int[DataCounts.Durables];
        public readonly Fixed[] DurableLife = new Fixed[DataCounts.Durables];

        public BudgetTable(int count, int productRows)
        {
            Count = count;
            Id = new string[count];
            Share = new Fixed[count * Bands];
            ProductStart = new int[count];
            ProductCount = new int[count];
            Product = new int[productRows];
            Split = new Fixed[productRows];
            PriceElasticity = new Fixed[count];
            Substitution = new Fixed[count];
        }
    }

    /// <summary>Per-occupation household rules (Phase 1 spec 7.2), one row per <see cref="Occupation"/>.</summary>
    public sealed class OccupationTable
    {
        /// <summary>Share of income after needs saved, before the nation's modifier.</summary>
        public readonly Fixed[] SavingRate = new Fixed[DataCounts.Occupations];
        /// <summary>Multiplier on the needs basket a head (capitalists 1.2).</summary>
        public readonly Fixed[] NeedsMultiplier = new Fixed[DataCounts.Occupations];
        /// <summary>Lowest <see cref="EducationLevel"/> that qualifies for the occupation's jobs (spec 8.1).</summary>
        public readonly byte[] MinEducation = new byte[DataCounts.Occupations];
        /// <summary>Share of the occupation's jobs that need advanced education (spec 8.1: technologists 30%).</summary>
        public readonly Fixed[] AdvancedJobShare = new Fixed[DataCounts.Occupations];
        /// <summary>
        /// The occupation whose jobs its unemployed take below their own (underemployment, spec
        /// 8.1), or -1 for none: the best-paid lower occupation it qualifies for.
        /// </summary>
        public readonly int[] Fallback = new int[DataCounts.Occupations];
    }

    /// <summary>Per-status rules (Phase 1 spec 8.2, 13.1), one row per <see cref="EmploymentStatus"/>.</summary>
    public sealed class EmploymentStatusTable
    {
        /// <summary>Share of income tax due that is paid on the status's wages (spec 13.1).</summary>
        public readonly Fixed[] IncomeTaxCompliance = new Fixed[DataCounts.EmploymentStatuses];
        /// <summary>1 if payroll tax is levied on the status's wages (spec 13.1: formal wages only).</summary>
        public readonly byte[] PayrollTaxed = new byte[DataCounts.EmploymentStatuses];
    }
}

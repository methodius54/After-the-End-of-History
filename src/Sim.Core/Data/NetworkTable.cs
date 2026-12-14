namespace Sim.Core.Data
{
    /// <summary>
    /// The networks (electricity, compute, telecoms; Phase 1 spec 4.1, 9.1), numbered in product
    /// order, and which of them each building type draws. Derived from the other tables when
    /// the data is built.
    /// </summary>
    public sealed class NetworkTable
    {
        /// <summary>Number of networks.</summary>
        public readonly int Count;
        /// <summary>The product of each network.</summary>
        public readonly int[] Product;
        /// <summary>Per product: its network index, or -1.</summary>
        public readonly int[] IndexOf;
        /// <summary>Per building type: a bit per network it can draw (electricity, compute as automation rises, or a recipe input).</summary>
        public readonly int[] BuildingDraws;

        private NetworkTable(int count, int productCount, int buildingCount)
        {
            Count = count;
            Product = new int[count];
            IndexOf = new int[productCount];
            BuildingDraws = new int[buildingCount];
        }

        /// <summary>Runs once when the data is built; may allocate.</summary>
        public static NetworkTable Build(ProductTable products, BuildingTable buildings, LineTable lines, GenerationRecipeTable recipes)
        {
            int count = 0;
            for (int p = 0; p < products.Count; p++)
                if (products.Kind[p] == ProductKind.Network)
                    count++;
            var table = new NetworkTable(count, products.Count, buildings.Count);
            int n = 0;
            for (int p = 0; p < products.Count; p++)
            {
                table.IndexOf[p] = products.Kind[p] == ProductKind.Network ? n : -1;
                if (products.Kind[p] == ProductKind.Network)
                    table.Product[n++] = p;
            }
            for (int b = 0; b < buildings.Count; b++)
            {
                int mask = 0;
                for (int l = buildings.LineStart[b]; l < buildings.LineStart[b] + buildings.LineCount[b]; l++)
                {
                    for (int g = lines.GenerationStart[l]; g < lines.GenerationStart[l] + lines.GenerationCount[l]; g++)
                    {
                        if (recipes.ElectricityAt0[g] > Fixed.Zero)
                            mask |= 1 << table.IndexOf[recipes.ElectricityProduct];
                        if (recipes.ComputeMultiplier[g] > Fixed.Zero)
                            mask |= 1 << table.IndexOf[recipes.ComputeProduct];
                        for (int i = recipes.InputStart[g]; i < recipes.InputStart[g] + recipes.InputCount[g]; i++)
                            if (table.IndexOf[recipes.InputProduct[i]] >= 0)
                                mask |= 1 << table.IndexOf[recipes.InputProduct[i]];
                    }
                }
                table.BuildingDraws[b] = mask;
            }
            return table;
        }
    }
}

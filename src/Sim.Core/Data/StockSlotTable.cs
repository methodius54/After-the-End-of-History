using System.Collections.Generic;

namespace Sim.Core.Data
{
    /// <summary>
    /// The goods each building type keeps in input stock (Phase 1 spec 3, 9.4, 16): every
    /// market good any of its lines or generations uses as a recipe input, as upkeep
    /// (machinery or chip-making tools) or as robots. Derived when the data is built.
    /// </summary>
    /// <remarks>
    /// An establishment's stock row for slot k is <c>state × <see cref="TotalSlots"/> +
    /// <see cref="BuildingStart"/>[building] + k</c>, so stock is held only for goods the
    /// building can use, not for every product. Networks and services are not stockable, so
    /// they get no slot (-1).
    /// </remarks>
    public sealed class StockSlotTable
    {
        /// <summary>Slots summed over every building type: stock rows per state.</summary>
        public readonly int TotalSlots;
        public readonly int[] BuildingStart;
        public readonly int[] BuildingCount;
        /// <summary>The good held in each slot.</summary>
        public readonly int[] SlotProduct;
        /// <summary>Per generation recipe input (indexed like <see cref="GenerationRecipeTable.InputProduct"/>): its slot within the building, or -1.</summary>
        public readonly int[] RecipeInputSlot;
        /// <summary>Per line: the slot of its upkeep product.</summary>
        public readonly int[] UpkeepSlot;
        /// <summary>Per building: the slot of robots, or -1 if no generation of its lines uses robots.</summary>
        public readonly int[] RobotsSlot;
        /// <summary>The most slots any building has: the size of per-establishment work space.</summary>
        public int MaxSlotsPerBuilding { get; private set; }
        /// <summary>The most lines any building has.</summary>
        public int MaxLinesPerBuilding { get; private set; }

        private StockSlotTable(int totalSlots, int buildings, int recipeInputs, int lines)
        {
            TotalSlots = totalSlots;
            BuildingStart = new int[buildings];
            BuildingCount = new int[buildings];
            SlotProduct = new int[totalSlots];
            RecipeInputSlot = new int[recipeInputs];
            UpkeepSlot = new int[lines];
            RobotsSlot = new int[buildings];
        }

        /// <summary>True for goods traded in a goods market and storable: every good except housing.</summary>
        public static bool IsStockable(ProductTable products, int p) =>
            products.Kind[p] == ProductKind.Good && products.Pricing[p] != PricingRegime.Rent;

        /// <summary>Runs once when the data is built; may allocate.</summary>
        public static StockSlotTable Build(BuildingTable buildings, LineTable lines, GenerationTable generations,
            GenerationRecipeTable recipes, ProductTable products)
        {
            var perBuilding = new List<int>[buildings.Count];
            for (int b = 0; b < buildings.Count; b++)
            {
                var slots = new List<int>();
                int lineEnd = buildings.LineStart[b] + buildings.LineCount[b];
                for (int l = buildings.LineStart[b]; l < lineEnd; l++)
                {
                    int genEnd = lines.GenerationStart[l] + lines.GenerationCount[l];
                    for (int g = lines.GenerationStart[l]; g < genEnd; g++)
                    {
                        for (int i = recipes.InputStart[g]; i < recipes.InputStart[g] + recipes.InputCount[g]; i++)
                            AddOnce(slots, products, recipes.InputProduct[i]);
                        if (recipes.RobotsAt100[g] > Fixed.Zero && recipes.RobotsProduct >= 0)
                            AddOnce(slots, products, recipes.RobotsProduct);
                    }
                    AddOnce(slots, products, lines.UpkeepProduct[l]);
                }
                perBuilding[b] = slots;
            }

            int total = 0;
            for (int b = 0; b < buildings.Count; b++)
                total += perBuilding[b].Count;
            var table = new StockSlotTable(total, buildings.Count, recipes.InputProduct.Length, lines.Count);

            int next = 0;
            for (int b = 0; b < buildings.Count; b++)
            {
                table.BuildingStart[b] = next;
                table.BuildingCount[b] = perBuilding[b].Count;
                table.MaxSlotsPerBuilding = System.Math.Max(table.MaxSlotsPerBuilding, perBuilding[b].Count);
                table.MaxLinesPerBuilding = System.Math.Max(table.MaxLinesPerBuilding, buildings.LineCount[b]);
                for (int k = 0; k < perBuilding[b].Count; k++)
                    table.SlotProduct[next + k] = perBuilding[b][k];
                next += perBuilding[b].Count;
                table.RobotsSlot[b] = perBuilding[b].IndexOf(recipes.RobotsProduct);

                int lineEnd = buildings.LineStart[b] + buildings.LineCount[b];
                for (int l = buildings.LineStart[b]; l < lineEnd; l++)
                {
                    table.UpkeepSlot[l] = perBuilding[b].IndexOf(lines.UpkeepProduct[l]);
                    int genEnd = lines.GenerationStart[l] + lines.GenerationCount[l];
                    for (int g = lines.GenerationStart[l]; g < genEnd; g++)
                        for (int i = recipes.InputStart[g]; i < recipes.InputStart[g] + recipes.InputCount[g]; i++)
                            table.RecipeInputSlot[i] = perBuilding[b].IndexOf(recipes.InputProduct[i]);
                }
            }
            return table;
        }

        private static void AddOnce(List<int> slots, ProductTable products, int product)
        {
            if (product >= 0 && IsStockable(products, product) && !slots.Contains(product))
                slots.Add(product);
        }
    }
}

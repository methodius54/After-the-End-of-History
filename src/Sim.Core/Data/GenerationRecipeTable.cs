using System;
using System.Collections.Generic;

namespace Sim.Core.Data
{
    /// <summary>
    /// Each generation's full recipe: its line's base recipe with the generation's modifiers
    /// applied (Phase 1 spec 5.2, Appendix B), per level per day at 0% automation. Derived from
    /// <see cref="LineTable"/> and <see cref="GenerationTable"/> when the data is built, so the
    /// tick never interprets modifiers.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Modifiers apply in file order. <c>staff</c> scales staffing at 0% and 100% automation
    /// alike, so automation's effect on a generation is the line's (only <c>*</c> is allowed on
    /// staff). <c>upkeep</c> scales machinery or tool upkeep and robots. <c>inputs</c> scales
    /// every input except business services. An input modifier for a product the line doesn't
    /// use adds that input (cars generation 1 adds machinery); an input set to 0 is dropped.
    /// </para>
    /// <para>Generation g's inputs are <c>[InputStart[g], InputStart[g] + InputCount[g])</c>.</para>
    /// </remarks>
    public sealed class GenerationRecipeTable
    {
        public readonly int Count;
        public readonly Fixed[] OutputQty;
        public readonly Fixed[] StaffAt0;
        public readonly Fixed[] StaffAt100;
        /// <summary>ln(StaffAt0): staff per level = exp((1 − a_d) ln StaffAt0 + a_d ln StaffAt100).</summary>
        public readonly Fixed[] LnStaffAt0;
        /// <summary>ln(StaffAt100).</summary>
        public readonly Fixed[] LnStaffAt100;
        public readonly Fixed[] ElectricityAt0;
        public readonly Fixed[] UpkeepAt0;
        public readonly Fixed[] UpkeepAt100;
        public readonly Fixed[] RobotsAt100;
        /// <summary>Multiplies the compute draw (spec 5.3: 0.5% or 3% of output value at full automation).</summary>
        public readonly Fixed[] ComputeMultiplier;
        /// <summary>Multiplies the state's wind potential for this generation (used when potentials arrive).</summary>
        public readonly Fixed[] WindPotentialMultiplier;
        public readonly int[] InputStart;
        public readonly int[] InputCount;
        public readonly int[] InputProduct;
        public readonly Fixed[] InputQty;

        private GenerationRecipeTable(int count, int inputCount)
        {
            Count = count;
            OutputQty = new Fixed[count];
            StaffAt0 = new Fixed[count];
            StaffAt100 = new Fixed[count];
            LnStaffAt0 = new Fixed[count];
            LnStaffAt100 = new Fixed[count];
            ElectricityAt0 = new Fixed[count];
            UpkeepAt0 = new Fixed[count];
            UpkeepAt100 = new Fixed[count];
            RobotsAt100 = new Fixed[count];
            ComputeMultiplier = new Fixed[count];
            WindPotentialMultiplier = new Fixed[count];
            InputStart = new int[count];
            InputCount = new int[count];
            InputProduct = new int[inputCount];
            InputQty = new Fixed[inputCount];
        }

        /// <summary>Resolves every generation's recipe. Runs once when the data is built; may allocate.</summary>
        /// <param name="businessServices">The business services product, which <c>inputs</c> modifiers skip.</param>
        public static GenerationRecipeTable Build(LineTable lines, GenerationTable generations, int businessServices)
        {
            var products = new List<int>();
            var quantities = new List<Fixed>();
            var inputStart = new int[generations.Count];
            var inputCount = new int[generations.Count];
            var scalars = new Fixed[generations.Count, 9];
            const int Output = 0, Staff = 1, Electricity = 2, UpkeepK = 3, Compute = 4, Wind = 5, Up0 = 6, Up100 = 7, Robots = 8;

            for (int g = 0; g < generations.Count; g++)
            {
                int line = generations.Line[g];
                scalars[g, Output] = lines.OutputQty[line];
                scalars[g, Staff] = Fixed.One;
                scalars[g, Electricity] = lines.ElectricityAt0[line];
                scalars[g, UpkeepK] = Fixed.One;
                scalars[g, Compute] = Fixed.One;
                scalars[g, Wind] = Fixed.One;

                // This generation's inputs, starting from the line's.
                var genProducts = new List<int>();
                var genQty = new List<Fixed>();
                for (int i = lines.InputStart[line]; i < lines.InputStart[line] + lines.InputCount[line]; i++)
                {
                    genProducts.Add(lines.InputProduct[i]);
                    genQty.Add(lines.InputQty[i]);
                }

                for (int m = generations.ModifierStart[g]; m < generations.ModifierStart[g] + generations.ModifierCount[g]; m++)
                {
                    var op = generations.ModifierOperation[m];
                    Fixed value = generations.ModifierValue[m];
                    switch (generations.ModifierTargetKind[m])
                    {
                        case ModifierTarget.Output: scalars[g, Output] = Apply(scalars[g, Output], op, value); break;
                        case ModifierTarget.Electricity: scalars[g, Electricity] = Apply(scalars[g, Electricity], op, value); break;
                        case ModifierTarget.Compute: scalars[g, Compute] = Apply(scalars[g, Compute], op, value); break;
                        case ModifierTarget.WindPotential: scalars[g, Wind] = Apply(scalars[g, Wind], op, value); break;
                        case ModifierTarget.Staff:
                            if (op != ModifierOp.Multiply)
                                throw new ArgumentException($"Generation {g}: staff modifiers must multiply.");
                            scalars[g, Staff] = scalars[g, Staff] * value;
                            break;
                        case ModifierTarget.Upkeep:
                            if (op != ModifierOp.Multiply)
                                throw new ArgumentException($"Generation {g}: upkeep modifiers must multiply.");
                            scalars[g, UpkeepK] = scalars[g, UpkeepK] * value;
                            break;
                        case ModifierTarget.AllInputs:
                            for (int i = 0; i < genQty.Count; i++)
                                if (genProducts[i] != businessServices)
                                    genQty[i] = Apply(genQty[i], op, value);
                            break;
                        case ModifierTarget.Input:
                            int product = generations.ModifierProduct[m];
                            int at = genProducts.IndexOf(product);
                            if (at < 0)
                            {
                                genProducts.Add(product);
                                genQty.Add(Apply(Fixed.Zero, op, value));
                            }
                            else
                            {
                                genQty[at] = Apply(genQty[at], op, value);
                            }
                            break;
                    }
                }

                inputStart[g] = products.Count;
                for (int i = 0; i < genQty.Count; i++)
                {
                    if (genQty[i] < Fixed.Zero)
                        throw new ArgumentException($"Generation {g}: an input modifier makes a quantity negative.");
                    if (genQty[i] == Fixed.Zero)
                        continue;
                    products.Add(genProducts[i]);
                    quantities.Add(genQty[i]);
                }
                inputCount[g] = products.Count - inputStart[g];
                scalars[g, Up0] = lines.UpkeepAt0[line] * scalars[g, UpkeepK];
                scalars[g, Up100] = lines.UpkeepAt100[line] * scalars[g, UpkeepK];
                scalars[g, Robots] = lines.RobotsAt100[line] * scalars[g, UpkeepK];
            }

            var table = new GenerationRecipeTable(generations.Count, products.Count);
            for (int g = 0; g < generations.Count; g++)
            {
                int line = generations.Line[g];
                table.OutputQty[g] = scalars[g, Output];
                table.StaffAt0[g] = lines.StaffAt0[line] * scalars[g, Staff];
                table.StaffAt100[g] = lines.StaffAt100[line] * scalars[g, Staff];
                table.LnStaffAt0[g] = FixedMath.Ln(table.StaffAt0[g]);
                table.LnStaffAt100[g] = FixedMath.Ln(table.StaffAt100[g]);
                table.ElectricityAt0[g] = scalars[g, Electricity];
                table.UpkeepAt0[g] = scalars[g, Up0];
                table.UpkeepAt100[g] = scalars[g, Up100];
                table.RobotsAt100[g] = scalars[g, Robots];
                table.ComputeMultiplier[g] = scalars[g, Compute];
                table.WindPotentialMultiplier[g] = scalars[g, Wind];
                table.InputStart[g] = inputStart[g];
                table.InputCount[g] = inputCount[g];
            }
            for (int i = 0; i < products.Count; i++) // List indexing: ordered, no enumeration
            {
                table.InputProduct[i] = products[i];
                table.InputQty[i] = quantities[i];
            }
            return table;
        }

        private static Fixed Apply(Fixed current, ModifierOp op, Fixed value)
        {
            switch (op)
            {
                case ModifierOp.Multiply: return current * value;
                case ModifierOp.Add: return current + value;
                default: return value;
            }
        }
    }
}

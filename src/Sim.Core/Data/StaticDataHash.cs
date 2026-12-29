using System;
using System.Runtime.InteropServices;

namespace Sim.Core.Data
{
    /// <summary>
    /// A 64-bit FNV-1a hash of all static data, in a fixed order. Two machines with the same
    /// data files get the same hash, so a save or a multiplayer peer built on different data
    /// can be refused. Uses the same byte hashing as <see cref="StateHash"/>.
    /// </summary>
    public static class StaticDataHash
    {
        public static ulong Compute(StaticData data)
        {
            if (!BitConverter.IsLittleEndian)
                throw new PlatformNotSupportedException("StaticDataHash assumes a little-endian CPU.");

            ulong h = StateHash.OffsetBasis;

            var p = data.Products;
            h = Strings(h, p.Id); h = Strings(h, p.Name); h = Strings(h, p.Unit);
            h = Array(h, p.Kind); h = Array(h, p.Tier); h = Array(h, p.Pricing);
            h = Array(h, p.ReferencePrice); h = Array(h, p.Batch); h = Array(h, p.DailyRate);
            h = Array(h, p.IsStrategic); h = Array(h, p.IsMadeToOrder); h = Array(h, p.LeadTimeMonths);
            h = Array(h, p.Markup); h = Array(h, p.IsDigital); h = Array(h, p.QualityRefUse);

            var b = data.Buildings;
            h = Strings(h, b.Id); h = Strings(h, b.Name); h = Strings(h, b.Category);
            h = Array(h, b.StateOwnedOnly); h = Array(h, b.LineStart); h = Array(h, b.LineCount);
            h = Array(h, b.DefaultPriority); h = Array(h, b.EquivalentFirms);

            var l = data.Lines;
            h = Strings(h, l.Id);
            h = Array(h, l.Building); h = Array(h, l.Output); h = Array(h, l.OutputQty);
            h = Array(h, l.ElectricityAt0); h = Array(h, l.Path); h = Array(h, l.StaffAt0); h = Array(h, l.StaffAt100);
            h = Array(h, l.MixAt0); h = Array(h, l.MixAt100); h = Array(h, l.UpkeepProduct);
            h = Array(h, l.UpkeepAt0); h = Array(h, l.UpkeepAt100); h = Array(h, l.RobotsAt100);
            h = Array(h, l.BaseAutomation2037); h = Array(h, l.CapitalClass);
            h = Array(h, l.InputStart); h = Array(h, l.InputCount);
            h = Array(h, l.GenerationStart); h = Array(h, l.GenerationCount);
            h = Array(h, l.InputProduct); h = Array(h, l.InputQty);

            var g = data.Generations;
            h = Array(h, g.Line); h = Array(h, g.Number); h = Strings(h, g.Name); h = Array(h, g.Unlock);
            h = Array(h, g.IsBase); h = Array(h, g.AutomationCeiling); h = Array(h, g.LearningRate); h = Array(h, g.LearningFloor);
            h = Array(h, g.ModifierStart); h = Array(h, g.ModifierCount);
            h = Array(h, g.ModifierTargetKind); h = Array(h, g.ModifierProduct);
            h = Array(h, g.ModifierOperation); h = Array(h, g.ModifierValue);

            var n = data.Needs;
            h = Array(h, n.Product); h = Array(h, n.QtyPerPersonYear);

            var sb = data.Substitutions;
            h = Array(h, sb.From); h = Array(h, sb.To); h = Array(h, sb.UnitsPerUnit); h = Array(h, sb.ByValue); h = Array(h, sb.MaxShare);

            var bt = data.Budget;
            h = Strings(h, bt.Id); h = Array(h, bt.Share); h = Array(h, bt.ProductStart); h = Array(h, bt.ProductCount);
            h = Array(h, bt.Product); h = Array(h, bt.Split);
            h = Array(h, bt.DurableProduct); h = Array(h, bt.DurableLife);
            h = Array(h, bt.PriceElasticity); h = Array(h, bt.Substitution);
            h = Array(h, data.Occupations.SavingRate); h = Array(h, data.Occupations.NeedsMultiplier);
            h = Array(h, data.Occupations.MinEducation); h = Array(h, data.Occupations.AdvancedJobShare); h = Array(h, data.Occupations.Fallback);
            h = Array(h, data.Statuses.IncomeTaxCompliance); h = Array(h, data.Statuses.PayrollTaxed);

            var c = data.CapitalClasses;
            h = Strings(h, c.Id); h = Array(h, c.Kappa); h = Array(h, c.BuildMonths); h = Array(h, c.Wear);
            return h;
        }

        private static ulong Array<T>(ulong hash, T[] array) where T : unmanaged
        {
            hash = Length(hash, array.Length);
            return StateHash.AddBytes(hash, MemoryMarshal.AsBytes(array.AsSpan()));
        }

        private static ulong Strings(ulong hash, string[] strings)
        {
            hash = Length(hash, strings.Length);
            for (int i = 0; i < strings.Length; i++)
            {
                hash = Length(hash, strings[i].Length);
                hash = StateHash.AddBytes(hash, MemoryMarshal.AsBytes(strings[i].AsSpan()));
            }
            return hash;
        }

        private static ulong Length(ulong hash, int length)
        {
            Span<byte> bytes = stackalloc byte[4];
            bytes[0] = (byte)length; bytes[1] = (byte)(length >> 8); bytes[2] = (byte)(length >> 16); bytes[3] = (byte)(length >> 24);
            return StateHash.AddBytes(hash, bytes);
        }
    }
}

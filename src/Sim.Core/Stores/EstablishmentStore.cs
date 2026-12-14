using Sim.Core.Data;

namespace Sim.Core.Stores
{
    /// <summary>
    /// Establishments: one building type in one state (Phase 1 spec section 6). Every state has
    /// a row for every building type, most of them idle (no capital), so investment can later
    /// open an industry in any state without changing the layout:
    /// establishment id = state × building-type count + building type.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Capital is held per <b>line row</b> (one per state per production line, id = state ×
    /// line count + line) and per generation slot, because one establishment's lines can need
    /// different capital (a power plant's gas and nuclear lines) and have different generations.
    /// The spec's <c>CapitalByGeneration[3]</c> and <c>LineShares[]</c> are both read from it:
    /// a line's share is its capital capacity over the establishment's.
    /// </para>
    /// <para>
    /// Generation slot g of a line row holds capital in the line's generation
    /// <c>Lines.GenerationStart[line] + g</c>.
    /// </para>
    /// </remarks>
    public sealed class EstablishmentStore
    {
        /// <summary>Up to 4 owning corporations per establishment (spec section 6).</summary>
        public const int MaxOwners = 4;

        /// <summary>Number of establishments: states × building types.</summary>
        public readonly int Count;
        /// <summary>Number of line rows: states × lines.</summary>
        public readonly int LineRowCount;

        /// <summary>Displacement automation a_d, 0 to 1 (spec 5.3).</summary>
        public readonly Fixed[] AutomationDisplacement;
        /// <summary>Augmentation automation a_g, 0 to 1, with a_d + a_g ≤ 1 (spec 5.3).</summary>
        public readonly Fixed[] AutomationAugmentation;
        /// <summary>
        /// Capital in money units: [line row × <see cref="DataCounts.GenerationsPerLine"/> + generation slot].
        /// </summary>
        public readonly Fixed[] Capital;
        /// <summary>
        /// Staff the establishment wants at full capacity, by occupation: [establishment ×
        /// <see cref="DataCounts.Occupations"/> + occupation]. Set weekly by <c>Systems.Staffing</c>.
        /// </summary>
        public readonly int[] StaffTarget;
        /// <summary>
        /// Staff employed, by occupation, laid out like <see cref="StaffTarget"/>. Employment
        /// status (formal, gig, informal...) splits this in M3.
        /// </summary>
        public readonly int[] Staff;
        /// <summary>Owning corporation, or -1: [establishment × <see cref="MaxOwners"/> + i].</summary>
        public readonly int[] Owner;
        /// <summary>Each owner's share of the establishment, summing to 1, laid out like <see cref="Owner"/>.</summary>
        public readonly Fixed[] OwnerShare;
        /// <summary>Number of input stock rows: states × <see cref="StockSlotTable.TotalSlots"/>.</summary>
        public readonly int StockRowCount;
        /// <summary>
        /// Output inventory per line row, in the line's output units (spec: Inventory, at most 30
        /// days of output; the excess is written off). Only goods are stored; housing, networks
        /// and services can't be. Written by <c>Systems.Production</c> (output) and
        /// <c>Systems.Markets</c> (sales).
        /// </summary>
        public readonly Fixed[] OutputStock;
        /// <summary>
        /// Input inventory (spec: InputInventory): [state × <see cref="StockSlotTable.TotalSlots"/>
        /// + the building's slot start + slot], in the slot good's units. Written by
        /// <c>Systems.Markets</c> (purchases) and <c>Systems.Production</c> (use).
        /// </summary>
        public readonly Fixed[] InputStock;
        /// <summary>
        /// Asking price per line row, in money units per batch of the line's output: the spec's
        /// <c>Corporation.PriceByGoodRegion</c>, held here because each row has one owner until
        /// M4 (a known limit) and all of a corporation's rows in one region carry the same
        /// price. Only lines whose output is markup-priced have one; zero for the rest. Set
        /// monthly by <c>Systems.Pricing</c>, within 0.2–5× reference.
        /// </summary>
        public readonly Fixed[] Price;
        /// <summary>
        /// Contract price per input stock row, money units per batch of the slot's good (the
        /// spec's <c>Corporation.ContractPrice</c> per input, held per stock row like
        /// <see cref="Price"/>). The contracted share of each order is bought at it. Indexed
        /// monthly toward the market price by <c>Systems.Contracts</c>.
        /// </summary>
        public readonly Fixed[] ContractPrice;

        public EstablishmentStore(int stateCount, int buildingCount, int lineCount, int stockSlotsPerState)
        {
            Count = stateCount * buildingCount;
            LineRowCount = stateCount * lineCount;
            AutomationDisplacement = new Fixed[Count];
            AutomationAugmentation = new Fixed[Count];
            Capital = new Fixed[LineRowCount * DataCounts.GenerationsPerLine];
            StaffTarget = new int[Count * DataCounts.Occupations];
            Staff = new int[Count * DataCounts.Occupations];
            Owner = new int[Count * MaxOwners];
            OwnerShare = new Fixed[Count * MaxOwners];
            StockRowCount = stateCount * stockSlotsPerState;
            OutputStock = new Fixed[LineRowCount];
            InputStock = new Fixed[StockRowCount];
            Price = new Fixed[LineRowCount];
            ContractPrice = new Fixed[StockRowCount];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Establishments.AutomationDisplacement", AutomationDisplacement);
            visitor.Array("Establishments.AutomationAugmentation", AutomationAugmentation);
            visitor.Array("Establishments.Capital", Capital);
            visitor.Array("Establishments.StaffTarget", StaffTarget);
            visitor.Array("Establishments.Staff", Staff);
            visitor.Array("Establishments.Owner", Owner);
            visitor.Array("Establishments.OwnerShare", OwnerShare);
            visitor.Array("Establishments.OutputStock", OutputStock);
            visitor.Array("Establishments.InputStock", InputStock);
            visitor.Array("Establishments.Price", Price);
            visitor.Array("Establishments.ContractPrice", ContractPrice);
        }
    }
}

namespace Sim.Core.Commands
{
    /// <summary>
    /// Every kind of command. The numeric values are part of the command log and save formats:
    /// append new kinds at the end with the next number, and never renumber or reuse one.
    /// </summary>
    public enum CommandType : ushort
    {
        None = 0,

        // 1 was DebugSetPopWealth (SG-006, removed in 2.5a). Never reuse it.

        /// <summary>
        /// Sets one of the issuing nation's subsidy rates (Phase 1 spec 9.6). Target0 = product
        /// (a good other than housing, or a network), Target1 = <see cref="Stores.SubsidyKind"/>,
        /// Value0 = rate (raw Fixed, 0 to 1; 0 ends the subsidy).
        /// </summary>
        SetSubsidy = 2,

        /// <summary>
        /// Sets the public share of a service category in one of the issuing nation's states
        /// (Phase 1 spec 4.2's provision model). Target0 = state, Target1 = service category
        /// (0 to the category count − 1, in product order), Value0 = share (raw Fixed, 0 to 1).
        /// Administration is always fully public and can't be set.
        /// </summary>
        SetServicePublicShare = 3,

        /// <summary>
        /// Sets the issuing nation's price cap on a good (Phase 1 spec 9.6, SPEC-023). Target0 =
        /// product (a good other than housing; networks can't be capped yet), Value0 = the cap in
        /// money units per batch (raw Fixed, as <c>Markets.Price</c>), 0.2–5× the reference batch
        /// price, or 0 to remove the cap.
        /// </summary>
        SetPriceCap = 4,

        /// <summary>
        /// Sets the issuing nation's price floor on a good (Phase 1 spec 9.6, SPEC-022). Target0 =
        /// product (a storable good: any good but housing), Target1 = <see cref="Stores.FloorMode"/>
        /// (a planned economy may only use intervention), Value0 = the floor in money units per
        /// batch (raw Fixed), 0.2–5× the reference batch price and below any cap the nation has on
        /// the good, or 0 to remove the floor.
        /// </summary>
        SetPriceFloor = 5,
    }
}

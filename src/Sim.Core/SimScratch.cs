using Sim.Core.Stores;

namespace Sim.Core
{
    /// <summary>
    /// Work buffers that systems share within one tick, allocated once with the state so the
    /// tick allocates nothing. Not state: not hashed, saved or loaded. A buffer is always
    /// written before it is read in the same tick, so nothing carries from one tick to the next
    /// (which is what keeps it out of the save without breaking determinism).
    /// </summary>
    public sealed class SimScratch
    {
        /// <summary>Quantity each line row offers today. Written by Production, read by Markets.</summary>
        public readonly Fixed[] Offer;
        /// <summary>Quantity each input stock row orders today. Written by Production, read by Markets.</summary>
        public readonly Fixed[] Order;
        /// <summary>Per market: offers and orders seen so far in the share-out, and what they got.</summary>
        public readonly Fixed[] OfferedSoFar, SoldSoFar, OrderedSoFar, BoughtSoFar;

        public SimScratch(EstablishmentStore establishments, MarketStore markets)
        {
            Offer = new Fixed[establishments.LineRowCount];
            Order = new Fixed[establishments.StockRowCount];
            OfferedSoFar = new Fixed[markets.Count];
            SoldSoFar = new Fixed[markets.Count];
            OrderedSoFar = new Fixed[markets.Count];
            BoughtSoFar = new Fixed[markets.Count];
        }
    }
}

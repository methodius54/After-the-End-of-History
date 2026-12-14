namespace Sim.Core.Stores
{
    /// <summary>Who demands a service (Phase 1 spec 4.2: "Demand (pops, firms, state)").</summary>
    public enum ServiceBuyer : byte { Pops, Firms, State }

    /// <summary>
    /// The services layer (Phase 1 spec 4.2, 3 "ServiceMarket"): one row per state per service
    /// category, [state × category count + category], categories in product order. Written by
    /// <c>Systems.Services</c> unless noted.
    /// </summary>
    public sealed class ServiceStore
    {
        /// <summary>Who demands a service: <see cref="ServiceBuyer"/> values.</summary>
        public const int Buyers = 3;

        /// <summary>Number of rows: states × categories.</summary>
        public int Count => Capacity.Length;
        /// <summary>Lots a day the state's service establishments delivered today.</summary>
        public readonly Fixed[] Capacity;
        /// <summary>Lots a day wanted today, by buyer: [row × <see cref="Buyers"/> + buyer].</summary>
        public readonly Fixed[] Demand;
        /// <summary>Money units per batch (10 lots), within 0.2–5× reference.</summary>
        public readonly Fixed[] Price;
        /// <summary>Unserved public demand ÷ public demand, 0 to 1: waiting lists.</summary>
        public readonly Fixed[] WaitingShare;
        /// <summary>Quality, 0 to 1.5; 1 is the 2037 OECD average.</summary>
        public readonly Fixed[] Quality;
        /// <summary>Share provided publicly, free at the point of use, 0 to 1 (a policy; 1 for administration).</summary>
        public readonly Fixed[] ProvisionPublicShare;
        /// <summary>
        /// STOPGAP(SG-012): the stand-in buyer's demand at reference price, for the pops and the
        /// state until M3 and M6. Set by the test world generator.
        /// </summary>
        public readonly Fixed[] StandInBase;

        public ServiceStore(int states, int categories)
        {
            int count = states * categories;
            Capacity = new Fixed[count];
            Demand = new Fixed[count * Buyers];
            Price = new Fixed[count];
            WaitingShare = new Fixed[count];
            Quality = new Fixed[count];
            ProvisionPublicShare = new Fixed[count];
            StandInBase = new Fixed[count];
        }

        /// <summary>Visits every array, in a fixed order that is part of the hash and save format.</summary>
        public void VisitArrays<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IStateFieldVisitor
        {
            visitor.Array("Services.Capacity", Capacity);
            visitor.Array("Services.Demand", Demand);
            visitor.Array("Services.Price", Price);
            visitor.Array("Services.WaitingShare", WaitingShare);
            visitor.Array("Services.Quality", Quality);
            visitor.Array("Services.ProvisionPublicShare", ProvisionPublicShare);
            visitor.Array("Services.StandInBase", StandInBase);
        }
    }
}

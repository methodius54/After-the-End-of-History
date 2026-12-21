# Phase 1 economy spec: After the End of History

**For Claude Code.** This is the single implementation spec for the Phase 1 economy. It consolidates the resolved open specs SPEC-001 to SPEC-008, the approved direction of SPEC-009, the approved items of the "Modernising the economy" review, the finance additions and the setting decisions, all agreed on 2026-12-13. Where the older per-spec files (`spec-00x-*.md`) disagree with this file, **this file wins**. The older files hold the reasoning and real-world anchors behind the numbers; read them when you need to know why a number is what it is.

Economic simulation is the game's **core pillar**. The economy should be a plausible 21st-century economy (credit cycles, corporations, pensions, housing, services, automation), not a Victoria II reskin. When an implementation choice comes up that this spec does not settle, ask; do not invent mechanics (see `game/CLAUDE.md`).

## 0. How to read this spec

- **Every number is a starting value for playtests.** Put parameters in scenario or config data (`Sim.Scenario`), never as magic constants in code. Values marked *guess* have no firm real-world anchor.
- **All arithmetic is deterministic fixed point** per `game/CLAUDE.md`: a `long` scaled by 10,000 (4 decimal places). Multiply two fixed-point values through a 128-bit intermediate (`Math.BigMul`) and truncate toward zero. No `float` or `double` anywhere in `Sim.Core`, including `ln`, `sqrt` and powers: use fixed-point lookup tables or integer algorithms (see 2.4).
- **Iteration order is by index.** Every loop over nations, states, regions, goods, establishments, corporations and pops walks arrays in ascending index. Ties break by the lower index. Pro-rata splits truncate, and leftover units go to recipients in ascending index order.
- **Structure of arrays.** Each entity below is a set of parallel arrays indexed by an `int` id, as `game/CLAUDE.md` requires. The C# sketches show field lists, not classes to instantiate per entity.
- **Phases.** "Phase 1" means this spec. "Phase 3" items appear only as hooks (a field that exists but is always written with its default). Pending items (section 21) must be built so the pending decision can plug in later without rewrites.

## 1. Scope

Phase 1 is the Earth economy with the four majors (US, China, Russia, Europe as one group) playable, other nations AI-run, one world currency, and no war. It includes:

| Area | In Phase 1 |
| --- | --- |
| Goods and production | 49 traded goods (48 physical plus housing), 53 building types, 68 recipes (production lines), technology generations with learning curves, automation (displacement and augmentation), input inventories and lead times, institutional sclerosis and wartime mobilisation |
| Services | A services layer: 9 categories per state with capacity, quality, waiting times, outcomes and provision models; electricity, compute and telecoms networks |
| Firms | Establishments (one per building type per state) owned by corporations, including multinationals |
| Pops | Occupation, education, employment status, consumption by budget shares, durables, savings, housing ownership, mortgages and credit |
| Labour | Yearly wage rounds, matching, firm premia, monopsony, unions, benefits and pensions |
| Prices and allocation | Allocation regimes (market, state-guided, planned) and standing per-good policies; commodity benchmarks with regional basis, markup pricing, rents, network prices for electricity and compute, order backlogs, inflation expectations |
| State | Taxes on real bases, spending programmes, debt dynamics, fiscal doctrines (sound money, Keynesian, MMT-style, developmental) |
| Transition and resilience | Electrification, stranded assets, grid storage, smuggling and black markets, gig work, input inventories and sourcing risk, derived inequality |
| Finance | Capital stock and investment, banks and endogenous money, bonds, equity index, credit confidence (Minsky cycle), pension funds, asset managers, private credit and hedge funds, insurers, sovereign wealth funds, sovereign ratings, commodity speculation, mortgages and the retirement-housing loop |
| State (other) | Policy levers, administration capacity, military procurement models, stockpiles, central bank |
| Trade | 26 market regions on a transport graph with chokepoints, a freight market, sticky-arbitrage flows, term contracts, agreements, barriers, sanctions, export controls, sea-lane guarantors and a world lending pool (SPEC-009), with hooks for space |

Out of Phase 1: national currencies, hot money and capital flight, stablecoins and CBDCs (Phase 3), war (Phase 4), space content (later; hooks only).

### 1.1 Modding scope (architecture constraint, decided 2026-12-14)

Modding is light, at Victoria II level. Nothing more is planned.

| Moddable | How |
| --- | --- |
| Portraits | Custom portrait images in a portraits folder, mapped to leaders or characters by a plain data file |
| Start state | Province ownership, which countries exist and where, and their starting data (pops, establishments, policies, start values in section 12) are read from plain data files at load |

- **No scripting:** no events, code mods or plugins. Rules, formulas and coefficients stay in the shipped data and code and are not a supported mod surface.
- **Start state is data, not code.** The scenario compiler (11.1) writes into the same external file format, so the shipped scenario is just the default start-state mod.
- **Multiplayer:** the lobby hashes every loaded start-state and portrait file (a stable hash over sorted file paths and bytes). A client whose hash differs cannot join. Saves record the hash.

### 1.2 Eras (design note, beyond Phase 1; decided 2026-12-14)

Phase 1 builds no era logic. Keep the tech and world-state data shaped so these can be read later.

- **Early tier, "Information Age":** Late Information Age (start), Second Space Race (reusable heavy lift plus lunar industry techs held by 2 or more majors), Fourth Industrial Revolution (general-purpose robotics plus advanced AI widespread), Early Fusion Age (commercial fusion held by 2 or more majors), and optionally Biotech (gene therapy, implants, life extension widespread). They can arrive in any order or overlap; the tier is complete when each has begun. If Biotech hasn't fired by then, it becomes a late-tier candidate.
- **Late tier, "Interstellar Civilizational era":** Automation, Cislunar, Mature Fusion, Biotech (if not early) and Interstellar. It opens only after the whole early tier is complete.
- **2–3 late ages per game,** picked by world state (key techs, resources exploited, which powers lead and what they prioritise), not a script. Each late age shows a visible leaning score during the early tier. When the early tier completes, the top 2–3 become this game's late ages and the rest close. Interstellar can only be the last age.
- **Launch cost per kg** drives eras across both tiers (already a global value in the trade hooks, 11).
- **Outside the tiers:** collapse ages pause tier progress until recovery; the Fragmented Age (hardened trade blocs) slows progress and ends when cross-bloc trade recovers.
- Full text: the design doc's eras section.

## 2. Units, numbers and time

### 2.1 Money

- **1 money unit = $1,000 in 2037 US dollars.** One world currency in Phase 1.
- Fixed-point range: about 9.2 × 10^14 units ($9.2 × 10^17), against a 2037 world GDP of roughly $1.5–2 × 10^14. The smallest step is $0.10.
- All balances, prices and wages are **nominal**. A national price index (Laspeyres, rebased yearly, weights from pop spending in section 7) converts to real values.

### 2.2 Quantities and prices

- Goods have natural units (t, bbl, MMBtu, MWh, vehicles, devices). Heterogeneous goods (machinery, components, pharmaceuticals, services) are counted in **lots of $1,000** at reference price.
- **Price batches.** Each good's price is stored per batch large enough that the reference batch costs at least 10 money units (for example natural gas per 10,000 MMBtu). Value = quantity × price ÷ batch size. Appendix D lists batches.
- **Reference prices** are 2020s market prices × about 1.4 to 2037 (Appendix A). They size recipes and set price bounds.

### 2.3 Levels

A **level** is a display and recipe unit: capacity for $1bn of output a year at reference price, **2,740 money units of output a day**. Recipes (Appendix B) are written per level per day. Establishments hold **capital stock** in money, not a level count; their capacity in levels = K ÷ (κ × 1,000,000 units), where κ is the capital-output ratio (section 10.1).

### 2.4 Fixed-point maths helpers

Some formulas below use `ln`, `sqrt`, `x^a` and `exp`. Implement them once in `Sim.Core` as deterministic fixed-point functions (lookup table with linear interpolation, or integer Newton iteration for `sqrt`) and unit-test them against known values. Clamp inputs to the documented ranges first.

### 2.5 Tick schedule

One tick is one day. Weekly and monthly work is staggered by state id (or corporation id) across days so no day spikes: an entity with id `i` runs its monthly job on day `i mod 30` of the month (weekly: `i mod 7`).

| Cadence | Work |
| --- | --- |
| Daily | Production (output = min of capacity, staff, inputs); electricity and compute network prices; commodity benchmarks and basis; housing rents; market clearing and settlement; rationing; stockpile buys and releases; order-backlog progress; commodity speculative position effect |
| Weekly (staggered) | Firm staffing targets and layoffs; strike checks |
| Monthly (staggered) | Pop spending decisions and savings; durables purchases; consumer credit; labour matching; corporation investment, financing and markup pricing; intangible capital; profit shifting; bank lending limits and confidence; equity index and sentiment; house price index and housing share trades; mortgage and loan defaults; pension and fund flows; insurers; sovereign wealth funds; private credit; inflation expectations; central bank (Taylor rule); state budget flows |
| Quarterly | Sovereign ratings |
| Yearly (staggered by state) | Wage rounds; price index rebase; base automation drift and education progression; generation unlocks checked |

## 3. Data shapes

Entity counts on the full map (rough): ~200 nations, ~500 states, 15–25 market regions, 49 goods, 9 service categories, 3 networks, 53 building types and 68 lines, ~14,000 establishments, 1,500–3,000 corporations, ~90,000 pops.

```csharp
// Sketch only: each "struct" here is a set of parallel arrays in a SoA store.
// Fixed is the sim's long-based fixed-point type. Ids are ints.

// Static data (compiled by Sim.Scenario, read-only at runtime)
Good        { Unit, PriceBatch, ReferencePrice, Class /*Raw..Military, Housing*/, PricingRegime /*Benchmark, Network, Markup, Rent*/,
              DailyRate k, IsStrategic, IsMadeToOrder, LeadTimeMonths, MassPerLotKg /*space hook*/, MarkupSector }
BuildingType{ Class /*for kappa, build mix, wear*/, Path /*Physical|Cognitive*/, Lines[], Generations[], StateOwnedOnly }
Line        { Output (good, qty/level/day), Inputs[(good, qty)], ElectricityAt0, StaffAt0, StaffAt100,
              MixAt0[9], MixAt100[9], MachineryUpkeep0, MachineryUpkeep100, RobotsAt100, UpkeepGood /*machinery or chip tools*/ }
Generation  { InputMultipliers, OutputMultiplier, StaffMultiplier, AutomationCeiling, UnlockTech }

// Geography and markets
Nation      { Policies (tax, tariffs, subsidies, caps, floors, LTV, capital req, pension model, procurement mix, antitrust, screening...),
              CentralBankIndependent, PolicyRate, Credibility, ExpectedInflation, Confidence, SovereignRating, Budget, Debt }
State       { Nation, Region, ResourceDeposits, RenewablePotential, ClimateRisk /*0..1, insurers*/, HousePriceIndex, IntegrationLevel }
Region      { NodeKind /*Earth region now; orbital/lunar later*/, Neighbours via Edge list }
Edge        { From, To, Kind /*Sea, Pipeline, Rail, Road, Cable, Launch*/, Capacity, CostPerUnit, IsChokepoint }
Market      { Good, Region (or State for housing), Price, Supply, DemandByClass[5], FillRatio, Basis /*benchmark goods*/ }
Benchmark   { Good, WorldPrice, SpeculativePosition S }

// Firms
Establishment { BuildingType, State, CapitalByGeneration[3], CapitalUnderConstruction W, BuildMonthsLeft,
                AutomationDisplacement a_d, AutomationAugmentation a_g, LineShares[], StaffByOccupationAndStatus,
                Inventory (<= 30 days), InputInventory + InventoryPolicyDays per input, OwnersCorporation[4], OwnerShare[4], Backlog (made-to-order goods) }
Corporation { HomeNation, Cash, Debt (loans, bonds), IntangibleStock, MarkupSector, PriceByGoodRegion,
              ShareRegister: Holder[], Share[] /*holder = (kind, nation)*/, IsNamed, IsMultinational }

// People
Pop         { State, Occupation /*9 types*/, Education /*Basic..Advanced*/, Size, WorkingShare, RetiredShare,
              EmploymentStatusShares[5], Employed, Unemployed, MonthsUnemployed, Income, Deposits, FundUnits,
              HousingShares, Mortgage (balance, rate, fixedShare), ConsumerDebt, DurableStocks[3],
              NeedsMet, ConsumptionAboveNeedsLastYear, Militancy, Radicalism, LifeSatisfaction, SickShare }

// Services layer (section 4.2): one row per state per category
ServiceMarket { State, Category /*9*/, Capacity, Demand (pops, firms, state), Price, WaitingShare, Quality, ProvisionPublicShare,
                StandInBase /*temporary until M3/M6, SPEC-021*/ }
// Nation additions: AllocationRegime /*Market|StateGuided|Planned*/, PriorityList (goods/sectors), EmergencyAllocationActive,
//   Sclerosis, DefenceSclerosis, MobilisationActive, per-good flags: ControlledPrice+QuotaPerHead, ExportControl
//   Admin: GovOfficials, AdminCapacity, AdminBurden, AdminCoverage (5.6); Friction, DigitalGov, Corruption, DigitalReformSpend (5.10);
//   ConditionSignals { AntiBureaucratic, BureaucraticReaction, DigitalLiberty, Technocratic } (5.10)
// Generation additions: CumulativeWorldOutput, LearningRate, LearningFloor
// Corporation additions: ContractShare per input, ContractPrice per input

// Finance (one balance sheet per nation per holder kind, plus pops' claims)
HolderKind  = State | Capitalists | Banks | PensionFunds | AssetManagers | PrivateCreditHedge | Insurers | SovereignWealth
              | OwnerOccupierPops (housing only)
HolderBook  { Nation, Kind, Cash, Bonds by issuer nation, Shares by corporation, HousingShares by state, MortgageBonds, Loans, Equity, Leverage }
BankSector  { Nation, Loans, GovBonds, Deposits, Equity, Securitised, IsSeparated (Glass-Steagall) }
```

**Hooks that must exist in Phase 1 data even if unused:** holder nation id on every share and bond holding (sovereign wealth funds and official bond holdings use it now; hot money in Phase 3); a settlement-rail field on cross-border payments (always the default rail); `Region.NodeKind` and `Edge.Kind = Launch`; `MassPerLotKg` on goods; an origin tag (`Earth` / `SpaceMade`) on inventory lots and market supply (always `Earth`); a global `LaunchCostPerKg` parameter; `State.ClimateRisk`.

**Commands** (the only way UI or AI change state): set policy (any lever in this spec), direct state investment, set stockpile targets or manual release, set or override the policy rate, antitrust actions, banking crisis choice, retraining budget, procurement mix, screening decisions, sovereign wealth fund strategic weights.

## 4. Goods and services (SPEC-001, modernised)

### 4.1 Goods

Renamed 2026-12-13: petrochemicals is now **chemicals** (the plant also makes acids, soda ash and caustic soda), and lithium brine is now the **lithium operation** with two lines: brine (Chile, Argentina; low energy) and hard rock (Australian spodumene with conversion, mostly in China; more chemicals, gas and power). The hard-rock line's numbers are *guesses*.

49 traded goods: 48 physical goods and housing. The service goods of the original SPEC-001 moved to the services layer (4.2).

| Tier | Count | Goods |
| --- | --- | --- |
| Raw | 14 | Grain, livestock, cotton and fibres, timber, crude oil, natural gas, coal, uranium, iron ore, copper, bauxite, rare earths, lithium, potash and phosphate |
| Intermediate | 13 | Steel, aluminium, refined fuel, chemicals, plastics, fertiliser, cement, lumber, textiles, glass, batteries, processed rare earths and magnets, nuclear fuel |
| Advanced | 9 | Commodity semiconductors, advanced chips, electronic components, industrial machinery, industrial robots, vehicles, aircraft, ships, chip-making tools |
| Consumer | 7 | Staple food, processed and premium food, clothing, furniture and household goods, pharmaceuticals, consumer electronics, cars |
| Military | 5 | Small arms and munitions, armoured vehicles, military aircraft and drones, guided missiles, naval vessels |
| Housing | 1 | Housing (a rent market per state; it behaves like an asset) |

Plus three **networks**: **electricity** (MWh), **compute** (1 CU = 1 MWh of data-centre IT load, reference ~$2,000) and **telecoms** (section 4.2), and nine **service categories** in the services layer (section 4.2). Services are not goods: they cannot be stored or shipped.

- Military goods are generic categories in markets. Specific designs come with the warfare phase. Arms exports go through the deal builder.
- Explosives and propellant stay inside chemicals until the warfare phase.
- Housing is local to the state. Service categories are local to the state, except the digital ones, which trade over the telecoms network (section 4.2).
- Appendix D still lists batches for the old service lots; ignore those rows except housing.

### 4.2 Services layer

Approved 2026-12-13 (review item 7, revised). Services are modelled differently from goods, and this is the main departure from Victoria II: rich economies are 70–80% services. Services cannot be stored or shipped, are made and used in the same place, depend on the people delivering them, are often provided by the state, and improve slowly (Baumol's cost disease) until cognitive automation arrives.

**Categories** (9, per state): retail and logistics; business and professional; finance; software and digital; healthcare; education; leisure and hospitality; construction; administration (state only). Housing stays a rent market.

**Capacity.** Each category's capacity in a state = the output of the service establishments there (their recipes in Appendix B, 2,740 lots per level per day at full staffing), scaled by staffing actually filled and by productivity: × (1 + a_g) from augmentation and × (1 + compute support), where compute support = 0.1 × min(1, compute bought ÷ the recipe's compute at 100% automation) (*guess*). No stock, no shipping: unused capacity is lost.

**Demand** in lots per month: pops (needs basket and budget shares, section 7.2), firms (business services, finance, software and retail inputs in recipes; the 35% retail margin on goods), and the state (public provision, administration, construction for state investment). Finance demand = 1% a year of outstanding loans + 0.5% of fund assets + investment bank fees (section 10.5), so the finance sector grows and shrinks with the credit cycle.

**Provision model** per category per nation (policy): private, public or mixed (public share 0–100%). Defaults: US healthcare 45% public, education 85%; Europe healthcare 80%, education 90%; China 55% and 85%; Russia 65% and 85% (*guesses* from OECD and WHO spending shares). Administration is always public.

**When demand exceeds capacity:**

| Provision | Result |
| --- | --- |
| Private share | Price moves by the gap rule (k = 0.5% a day, applied monthly as 15% at full gap), bounds 0.2–5× reference |
| Public share (free at the point of use) | Price fixed; the state pays. The excess becomes a **waiting share** (unserved demand ÷ demand); waiting lists grow and life satisfaction falls |
| Mixed | Both: pops who can afford it buy privately at the market price, the rest wait |

**Quality** per category per state (0 to 1.5, 1 = 2037 OECD average):

```latex
Q = \operatorname{clamp}_{0}^{1.5}\Big(0.5\,\min\big(1.5,\ S/S_{\text{ref}}\big) + 0.3\,E/E_{\text{ref}} + 0.2\,\min\big(2,\ C/C_{\text{ref}}\big)\Big)
```

**Quality references (SPEC-020, resolved 2026-12-14).** Each term is normalised to its 2037 OECD-average value for that category, so each is 1 at the average and outcomes read deviations from 1.

| Term | Definition | Reference |
| --- | --- | --- |
| Staff S | Providers' staff per user served | S_ref = the recipe's staff per lot at OECD-average 2037 automation × OECD-average use per head, per category (derived from data) |
| Education E | Staff education index: tertiary 1.0, secondary 0.6, basic 0.3, weighted by staff shares | E_ref = the same index for OECD-average staffing of that category |
| Compute C | Compute support bought per unit of service | C_ref = the OECD-average 2037 compute share for that category (not the 10% maximum) |

**The numbers (SPEC-028, resolved 2026-12-16).** The OECD average is proxied by the mean of the US's and Europe's 2037 base automation for each category's building (a_ref, Appendix C). Use per head is `quality_ref_use` in `products.csv` (lots a year; OECD spending and value-added shares of GDP × OECD GDP per head projected to 2037; sources and derivation in `docs/data-sources/README.md`). S is providers' staff per head of the people in the area they serve (a state, or a region for digital categories), so S ÷ S_ref = (staff ÷ population) ÷ (staff per level at a_ref × use per head ÷ output per level). Compute bought per lot rises with automation, so C ÷ C_ref = automation ÷ a_ref. Since S counts staff, automating a category at constant output lowers its staff term and raises its compute term (capped at 2×), a net fall: automation trades attention for throughput.

**Stand-in buyer (SPEC-021, resolved 2026-12-14).** Until pops (M3) and the state (M6) buy services, each service market has a stand-in final buyer, `Services.StandInBase`, under the stand-in decision of 2026-12-13 (SG-012). It is sized at start to take what firms leave of each pool's capacity. Pops' part goes in M3 and the state's part in M6.

**Outcomes** are what services do, and the reason to fund them:

| Category | Outcome |
| --- | --- |
| Healthcare | Death rate × (1.3 − 0.3 × Q × served share); sick share of the labour force 2–8% falling with Q × served share |
| Education | Rate at which pops move up an education level, × Q × served share |
| Finance; business and professional | Firms' WACC down by up to 1 point and productivity up to +5% where served share and Q are high |
| Software and digital | Productivity of every establishment in the state up to +10% with Q × served share |
| Retail and logistics | Share of a goods purchase that reaches the buyer: shortfall means delays and lost sales |
| Leisure and hospitality | Life satisfaction |
| Construction | Build speed of capital projects (section 10.1) |
| Administration | Admin capacity (section 5.6) |

**Baumol effect.** Service productivity grows slowly (0.5% a year from non-automation sources, *guess*), while wages are set economy-wide, so service prices and wages rise relative to goods and service jobs absorb workers that manufacturing sheds. Cognitive automation and augmentation are the first things that break this, which ties services into the automation arc.

**Trade in services.** Software and digital, finance, and business and professional services can serve demand in other states and regions over the **telecoms network**, at a cost per lot (*guess*: 3% of value plus telecom capacity), subject to digital trade policy. This is how India's IT exports work. Tourism (pops buying leisure where they travel) comes later.

**Telecoms network.** A third network beside electricity and compute: capacity per region from **telecoms operator** establishments, links between regions including undersea cables (a sabotage target later). Digital services draw 0.05 telecom units per lot (*guess*); pops buy telecoms within "other services".

**New building types** (recipes are *guesses*, per level per day):

| Building | Output | Inputs | Staff 0% → 100% | Mix 0% → 100% | Path, κ |
| --- | --- | --- | --- | --- | --- |
| Software and digital studio | 2,740 lots software and digital | 137 CU compute; 55 lots consumer electronics; 137 telecom units | 15,000 → 300 | P30 T60 V10 → P25 T70 V5 | Cognitive, 0.5 |
| Financial services office | 2,740 lots finance | 82 CU compute; 55 lots consumer electronics; 82 telecom units | 20,000 → 400 | P55 V35 T10 → P40 T45 V15 | Cognitive, 0.6 |
| Telecoms operator | 2,740 telecom units | 137 lots electronic components; 274 MWh electricity; 110 lots business services | 8,000 → 200 | S50 T30 P10 V10 → S30 T50 P20 | Physical, 3.0 |

The service buildings in Appendix B stay as the employers that hold capacity; they no longer sell their output in goods markets. Their output column now means capacity in lots.

**Strategic goods** (stockpilable): crude oil, natural gas, refined fuel, uranium, nuclear fuel, grain, potash and phosphate, rare earths, processed rare earths and magnets, lithium, batteries, commodity semiconductors, advanced chips, chip-making tools, small arms and munitions, guided missiles.

## 5. Production (SPEC-002)

### 5.1 Building types and lines

53 building types: 12 extraction, 13 processing, 8 advanced, 4 consumer, 3 defence, 3 energy, compute and telecoms (power plant, data centre, telecoms operator), 10 services and government (retail and logistics hub, business services office, financial services office, software and digital studio, hospital and care home, school and university, hospitality and leisure venue, government office, residential housing, construction company). Twelve types have several **lines** (68 recipes, counting the three new buildings in section 4.2). Recipes, staffing and base automation are in Appendices B and C.

- An establishment assigns its capacity to lines by share. Switching capacity between lines is a refit (section 10.1). Metal mines are limited to the ores in the state; hydro, wind and solar to the state's potential.
- **Business services** are an input to every goods, power and compute line: 4% of output value for extraction, 5% processing, 8% advanced, consumer and defence, 3% power and compute (already in the recipes). **Services inside manufacturing (approved 2026-12-14):** this input scales with the nation's income per head, linearly up to 1.5× at $80k a head (*estimate*), so richer economies buy more design, software, finance and logistics per unit of goods. Friction adds a compliance purchase on top (5.10).
- Daily output = min(capacity, staff-limited output, input-limited output). Inputs scale with output.

### 5.2 Generations

Steel mills, both chip fabs, power plants (coal, gas, nuclear, solar, wind lines) and vehicle plants have 2–3 **generations**: versions of the recipe with input, output and staff multipliers and an automation ceiling (Appendix B, generations table).

- Capital is held per generation (at most 3). New capital uses the best generation the nation has, researched or licensed. Licensing goes through the deal builder for a share of output; export controls can forbid it.
- Old capital runs until refitted (60% of new cost, 6 months offline) or written off, oldest first.
- Automation applies per generation up to that generation's ceiling.
- The electric share of each nation's car fleet (from the generations of cars pops buy, ~12-year turnover) moves that share of pops' driving fuel demand to electricity at 0.6 MWh per barrel.
- Starting generation mix per nation is scenario data (Appendix B).

### 5.3 Automation: displacement and augmentation

Each establishment has displacement automation a_d and augmentation a_g, with a_d + a_g ≤ 1 (and ≤ the generation ceiling).

```latex
\text{staff per level} = \text{staff}_0 \left(\frac{\text{staff}_{100}}{\text{staff}_0}\right)^{a_d}, \qquad \text{output per level} = Q \times (1 + a_g)
```

- **Staff mix** moves linearly from the 0% mix to the 100% mix with a_d.
- **Upkeep** follows a = a_d + a_g: machinery (or chip-making tools for fabs) linear from the 0% to the 100% figure; robots = 100% figure × max(0, 2a − 1); electricity linear from 1.0× to 1.3× the 0% draw (data centres fixed); compute 0 → 0.5% of output value (physical path) or 3% (cognitive path).
- **Wage premium** of augmented workers: 1 + 0.5 × a_g (section 8.4).
- When an owner raises automation by Δ, Δ × d goes to a_d and Δ × (1 − d) to a_g. The nation's **displacement share d**: 0.7 by default; −0.1 if education spending > 5% of GDP; −0.1 if union density > 50%; −0.15 with co-ownership laws or worker co-ops; −0.1 with augmentation subsidies; +0.1 with a deregulated labour market; bounds 0.2–0.95.
- **Base automation in 2037** is derived per nation per building by the scenario compiler from real output per worker (the staff formula inverted), all as a_d. Appendix C gives the four majors.

### 5.4 Staffing

Nine occupations (pop types): farmers F, labourers L, service workers V, skilled workers S, military, officials O, professionals P, technologists T, capitalists. Recipes use seven. Capitalists own, they do not staff. Military are paid from the defence budget and have no building in Phase 1. Farmers staff only farms, ranches, plantations and logging camps. Officials staff only government offices. Eligibility by education is in section 8.1.

### 5.5 Housing

Residential housing is a state's whole housing stock. Its output is housing services (rent, actual or imputed). Its recipe is maintenance (~20% of gross rent); the rest is return on a large capital stock (κ = 20). It is local to the state, so rents rise where building lags population. Ownership and prices are in section 10.6.

### 5.6 Administration (SPEC-013, resolved 2026-12-14)

The government office (state-owned only, sole employer of officials) is where admin capacity comes from. Capacity comes from **officials actually employed**; burdens scale with **the people the state deals with and the policies it has enacted**, not with GDP. Only tax collection and customs keep a small part tied to money flows. All coefficients are *estimates* in data.

**Capacity.** The unit is the **admin point (AP)**: the work of one official with 2037 US-level tools.

- Capacity = officials employed in government offices × productivity. Unfilled posts give nothing; government office levels cap how many officials can be employed.
- Productivity = staff(a_ref) ÷ staff(a_d) × (1 + a_g) × (1 + 2 × D), using the government office staff curve with a_ref = 39% (US base automation) and D = digital government (5.10). Automation cuts officials but keeps capacity; augmentation and digital government raise it. A Chinese office at 3% automation gets about 0.3 AP per official.

**Burdens (AP):**

| Burden | Scales with | AP |
| --- | --- | --- |
| Core civil administration | Population | 2 per 1,000 people |
| Local government | States | 500 per state |
| Tax collection: people | Taxpayers by status | Formal 0.5, self-employed 3, gig 2 per 1,000; informal 0 |
| Tax collection: instruments | Taxes enacted | 2,000 per tax; a wealth tax adds 20 per 1,000 capitalists |
| Tax collection: flow | Revenue | 5 per $1bn collected |
| Pensions | Pensioners | 1 per 1,000 |
| Unemployment benefits | Claimants | 10 per 1,000 |
| UBI | Population | 0.3 per 1,000 |
| Public health and education | People covered × public share | 1 per 1,000 |
| State-owned establishments | Establishments, staff | 200 each + 1 per 1,000 employees |
| Tariffs and customs | Imports, schedules | 20 per $1bn of imports + 100 per partner with its own schedule |
| Sanctions and export controls | Measures | 500 per sanctions target; 300 per good on a control list |
| Price controls with quotas | People covered | 5 per 1,000 |
| Subsidy programmes | Programmes | 500 each |
| Stockpiles | Goods held | 200 per good |
| Retraining | Trainees | 50 per 1,000 |
| State-directed credit | Sectors, borrowers | 1,000 per listed sector + 2 per establishment receiving loans |
| Sclerosis | All of the above | × (1 + 0.5 × s) |

Anchors: the IRS has about 90,000 staff for about 200 million filers; Social Security about 57,000 staff for about 70 million beneficiaries. US check for 2037: about 1.7 million AP after sclerosis, about 210 government office levels at US automation.

**Coverage and shortfall.** Coverage c = capacity ÷ burden.

| Effect | Rule |
| --- | --- |
| Tax collection efficiency | 1 − 0.5 × (1 − c) |
| State-owned establishment productivity | − 0.2 × (1 − c) |
| Policies (subsidies, controls, programmes) | Apply at share c; the newest enacted fail first |
| Above 1 | No bonus; idle officials are a cost |

- **Start state:** government office levels and officials come from real public-administration employment, so starting coverage emerges (rich democracies near 1, Russia a little under, India well under).
- Each era adds new burdens (AI regulation, carbon accounting, space governance). Reforms take years and face the officials' bloc.

### 5.7 Military procurement

A per-nation policy mixes two models. **Private contractors** (US style): private defence corporations, cost plus a 10–15% margin, faster design progress, contractor lobbying power. **State arsenals** (Russia and China style): state-owned, at cost, slower progress, tied to the state and army. Goods bought for the nation's own forces are priced by contract, not by the market, and are multiplied by the defence sclerosis cost (section 5.9).

### 5.8 Learning curves

Approved 2026-12-13 (review item 8). Each generation tracks **cumulative world output**. Each doubling cuts its capital cost and its non-energy inputs by the learning rate, down to a floor:

| Generations | Learning rate per doubling | Floor (share of 2037 cost) |
| --- | --- | --- |
| Solar (both), battery storage, batteries line | 20% | 30% |
| Wind (both), EV and autonomous vehicle gens, high-NA fabs, SMRs | 10% | 50% |
| Everything else | 5% | 70% |

Anchors: Wright's law, about 20% per doubling for solar modules and lithium-ion batteries. Cost = start × (cum ÷ cum_2037)^log2(1 − rate). This is the learning-by-doing part of the tech system. Sclerosis slows learning (section 5.9).

### 5.9 Institutional sclerosis and wartime mobilisation

Approved 2026-12-13 (review item 8, revised from the user's note: bureaucratisation drags manufacturing and procurement, as with US military procurement after decades without a serious war, while real need produces fast action, as with America's wartime emergency shipyards).

Each nation has **sclerosis** s (0–1) and a separate **defence sclerosis** s_d.

- **Grows** +0.01 a year in peace and stability, +0.005 a year more while incumbent corporations hold over 50% of a sector (Mancur Olson's argument in *The Rise and Decline of Nations*). *Guesses.*
- **Costs:** capital costs × (1 + s) (build times now go through friction, 5.10); procurement prices × (1 + 1.5 s_d); learning rates and the yearly automation drift × (1 − 0.5 s). With high wages and cheap imports this produces manufacturing decline.
- **Falls** through reform programmes (permitting reform, procurement reform): −0.03 a year while active, costing admin capacity and opposed by the blocs that benefit; −0.1 at once in a real crisis (war, banking crisis, declared emergency).
- **Start (guesses):** US 0.6 overall, 0.8 defence; Europe 0.6 / 0.7; Japan 0.5 / 0.5; China 0.25 / 0.3; Russia 0.5 / 0.4 (the Ukraine war forced defence reform; corruption is a separate drag).
- Anchors: US naval shipbuilding cost per ton and build time against China's; US transit and nuclear construction costs several times peer nations'.

**Wartime mobilisation** (command, in a war or a declared national emergency):

- Procurement rules suspended: s and s_d halved for the duration.
- **Emergency yards and plants:** standard simplified designs, built in 40% of normal time, automation ceiling 30 points lower, learning rate doubled. Anchor: Liberty ship build times fell from about 230 days to about 40.
- **Conversion:** civilian plants switch to a related military line in 3 months (vehicle plant to armoured vehicles, aerospace to military aircraft, shipyard to naval vessels, chemicals to munitions).
- **Costs:** civilian output falls, inflation rises (state demand surges), labour is directed (wage rounds suspended for named sectors), war exhaustion builds. After demobilisation the capacity stays and s stays lower, drifting back up.

### 5.10 Bureaucratic friction and digital government (approved 2026-12-14)

Two national values tie sclerosis, admin coverage, admin tech and the officials' bloc together. The user's view: digitalisation can make governance far more frictionless, and ideologies move in reaction to these conditions.

**Friction F** (0–1), monthly:

```latex
F = \operatorname{clamp}\big(0.5\,s + 0.3\,\max(0, 1 - c) + 0.2\,k\big) \times (1 - 0.6\,D)
```

s = sclerosis, c = admin coverage (5.6), k = corruption (0–1, scenario data), D = digital government.

| Drag | Effect |
| --- | --- |
| Permits and building | Build times × (1 + F) |
| Business compliance | Each establishment buys extra business and professional services worth (1% + 4% × F) of revenue |
| Policy lag | A new policy takes 1 + 6 × F months to reach full effect |
| Welfare take-up | Only 1 − 0.3 × F of eligible people receive benefits |
| Tax compliance | Self-employed and gig compliance × (1 − 0.3 × F) |
| Leakage | 5% × F of state spending lost to waste and corruption |

Start (*estimates*): US 0.45, Europe 0.45, Japan 0.4, China 0.25, Russia 0.5, India 0.65.

**Digital government D** (0–1), built by a reform programme:

- **Inputs:** spending on software and digital services, compute and telecoms coverage, and the share of pops with secondary education or higher.
- **Pace:** at most +0.05 a year; half that while the officials' bloc opposes it (in Phase 1: half rate where admin coverage is above 1).
- **Effects:** admin productivity × (1 + 2D) (5.6); friction × (1 − 0.6D); gig and self-employed tax compliance rises toward formal levels; the informal share falls 2 points a year per 0.5 of D.
- **Costs and risks:** officials displaced (a faction later); pops with basic education get half the take-up benefit; cyberattacks can switch D's benefits off for a time (later); high D raises surveillance capability (Surveillance State situation).
- Anchors: Estonia's X-Road e-government; India's Aadhaar and UPI cutting leakage in benefit transfers. Start (*estimates*): Europe 0.4, US 0.3, Japan 0.25, China 0.5, Russia 0.35, India 0.35.

**Ideology condition signals** (stored monthly per nation for the politics phase): visible high friction → anti-bureaucratic populism; rising D with displaced officials → bureaucratic-conservative reaction; high D with high surveillance → digital-liberty movement; high D with low friction and good outcomes → technocratic, algorithmic-governance currents (a possible new ideology family later).

## 6. Firms and corporations (SPEC-007)

Two layers.

- **Establishment:** one building type in one state (~14,000). Holds capital by generation, construction in progress, staff, inventory, line shares and backlogs. Up to 4 owning corporations by capacity share.
- **Corporation:** owns establishments in one or many nations; holds cash, debt and the share register; decides investment, financing and prices monthly (staggered). About 1,000 **named** corporations from real 2037 company data, plus one **domestic sector corporation** per industry per nation that owns everything else. **Multinationals** have establishments in more than one nation.

**Intangible capital.** Each corporation spends a share of revenue on R&D, software and brands: pharmaceuticals 15%, chips and chip tools 12%, advanced manufacturing and defence 6%, consumer goods 4%, everything else 1%. The stock wears 15% a year. Intensity (stock ÷ revenue) raises productivity (up to +20%) and markup (+0.1 × intensity). It can be licensed, or stolen by espionage (later).

**Market power.** HHI (0–1) per good per region from sales shares feeds markups (section 9.3). **Domestic sector corporation in HHI (SPEC-019, resolved 2026-12-14; replaces the earlier "adds nothing" stopgap SG-017 now, and holds from M4 for the leftover share):** the domestic sector corporation stands in for many smaller firms, so it is not counted as one seller. Each building type has an `EquivalentFirmCount` N in data, drawn from real concentration. The domestic corporation adds share² ÷ N to the HHI instead of share². From M4, named corporations count at their real shares and only the leftover share held by the domestic corporation uses N. Starting values (*estimates*):

| Industry | N |
| --- | --- |
| Advanced chips, commodity chips, aircraft, chip-making tools | 3–4 |
| Shipbuilding, defence goods, nuclear fuel, telecoms operator | 5–6 |
| Vehicles, refining, pharmaceuticals, mining, oil and gas fields | 8–15 |
| Steel, chemicals, aluminium, cement and building materials, machinery, electronics | 15–25 |
| Retail and logistics, business services, software, financial services | 30 |
| Food processing, textiles and clothing, consumer goods | 50–60 |
| Farms, ranches, plantations, logging, construction, housing, hospitality | 200 (effectively competitive) |

A major alone in its regions then gets HHI ≈ 1/N, so its markup term (0.5 × HHI) runs from about 0.25 for chips to near zero for food. **Antitrust** levers: cap concentration, block mergers, break up a corporation by command (splits its establishments). Monopsony is in section 8.4.

**Profit shifting.** A multinational books part of its profit in the lowest-tax nation where it operates: shifted share = min(0.5, 2 × tax-rate gap). A global minimum tax policy shrinks the gap. Tax havens are small scenario nations.

**Ownership.** Corporation shares are held by the holder kinds in section 10.3, each with a nation id. Profit after tax is split by the payout rule; dividends and gains flow to holders and from funds to pops. Government offices are state-owned only. Foreign holders in Phase 1 are only sovereign wealth funds and official holdings of foreign government bonds (Japan's US Treasuries, section 12.2); other foreign portfolio holders arrive in Phase 3.

## 7. Pops and consumption (SPEC-003, modernised)

### 7.1 Pop attributes

- **Occupation** (nine types), **education level** (basic, secondary, tertiary, advanced), **employment status shares** for the working-age members (formal, self-employed, gig or platform, informal, not seeking work), plus age structure via working share and retired share.
- Politics (later) reads occupation, education, age band and urban or rural.

### 7.2 Monthly spending order

1. **Housing cost:** rent, or for owners, mortgage interest and principal (owners receive their housing share of rent as income, so in effect they pay themselves).
2. **Debt service** on consumer credit.
3. **Needs basket** (Appendix E), about $1,460 per person a year at reference prices: staple food, clothing, refined fuel, electricity, healthcare, education, housing, plus the retail margin. Bought in proportion if income falls short. Capitalists' needs multiplier is 1.2, others 1.0.
4. **Taxes and saving:** saving = savings rate × income after needs (rates below).
5. **Spending above needs** by **marginal budget shares** that depend on income per head, interpolated between bands:

| Category | Under $10k | $10–30k | $30–80k | Over $80k |
| --- | --- | --- | --- | --- |
| Food (processed and premium) | 25% | 14% | 8% | 4% |
| Clothing | 7% | 5% | 4% | 3% |
| Housing (above the needs floor) | 20% | 22% | 22% | 20% |
| Energy (electricity and fuel) | 10% | 7% | 5% | 3% |
| Durables (cars, electronics, household goods) | 12% | 14% | 13% | 12% |
| Healthcare | 8% | 12% | 15% | 15% |
| Education | 6% | 7% | 8% | 8% |
| Leisure | 7% | 12% | 15% | 20% |
| Other services (finance, digital, business) | 5% | 7% | 10% | 15% |

Every good a pop buys carries a **35% retail and logistics margin**, bought as retail and logistics services. Services, housing, electricity and education carry none. Quantities are per head of the whole pop. Prices are the local market price, so the same basket costs more where services are dear.

**Products inside the categories (SPEC-034, approved 2026-12-17 for the test world):** in `data/budget_products.csv`. Energy is split 42/58 between electricity and refined fuel, and other services 50/25/20/5 between business, finance, software and telecoms; the real split should respond to prices (7.6). Shares interpolate linearly between band anchors of $5k, $20k, $55k and $110k a head; a goods category's retail margin comes out of its own spending.

**Price response (SPEC-035, approved 2026-12-17):** the shares above bend with relative prices, by a price elasticity per category, and the product splits inside a category by a substitution elasticity; producers' recipes don't (see `docs/open-specs.md`).

**Savings rates** on income after needs: farmers, labourers, service workers 5%; military, skilled workers 10%; officials 15%; professionals 20%; technologists 25%; capitalists 40%. A nation modifier adds real household saving differences (China high, US low) and rises where the state funds little health and education. Rates rise 0.5 points per point of real deposit rate, and rise when confidence is low.

**Portfolio of saving** by type (deposits / funds / housing shares): tier 1 (farmers, labourers, service workers) 70/20/10; tier 2 (skilled, military) 45/40/15; tier 3 (professionals, technologists, officials) 30/55/15; capitalists 10/20/5 plus direct stakes. Housing purchases need a mortgage (section 10.6).

### 7.3 Durables

Cars (50% of the durables budget, life 12 years), consumer electronics (25%, 4 years), household goods and furniture (25%, 10 years) are **stocks** per pop.

- Target stock = durables budget for the item × life. Purchases a year = stock ÷ life + 20% of (target − stock).
- **Deferral:** when credit confidence < 0.4 or the pop's real income fell over the last year, replacement is cut by up to 50% (linear in the shortfall).

### 7.4 Credit and wealth

- **Consumer credit:** up to 30% of a year's income, within bank lending limits, repaid over 5 years at the loan rate.
- **Wealth effect:** spending above needs rises by 3% of financial wealth (deposits and fund units) and 2% of housing wealth net of mortgage, each year. Negative equity removes the housing term and lowers life satisfaction.

### 7.5 Shortfalls and standard of living

| Condition | Effect per month |
| --- | --- |
| Needs not met | Militancy +6 × unmet share; death rate up to +50% and birth rate up to −20% in proportion |
| Housing short | Counts as an unmet need; overcrowding adds up to +10% death rate and lowers life satisfaction |
| Real consumption above needs per head below last year's | Radicalism +2 × the proportional drop, doubled for officials, professionals, technologists and capitalists |
| Real consumption above needs more than 25% below the national median for the pop's occupation and education | Radicalism +1 |
| Falling home ownership among tier 1 and 2 working pops | Radicalism by the rule above at half weight (*guess*) |
| Underemployed (working below own occupation) | Radicalism +1 |
| All needs met and consumption not falling | Militancy and radicalism −2 |

Militancy and radicalism run 0–100.

### 7.6 Substitution

When a good is short or above 1.5× reference, a pop can replace up to half of it, counted at half weight toward needs met: processed food → staples (1 t for 1 t); electricity → refined fuel (1 MWh for 1.7 bbl); refined fuel → electricity (1 bbl for 0.6 MWh); cars → keep the old car, spend on leisure and fuel; healthcare → pharmaceuticals (1 lot for 0.5 lot); consumer electronics → household goods (by value); housing → none.

### 7.7 Public services

Healthcare and education are delivered through the services layer (section 4.2). The public share of each is the provision model: the state pays for that share from its budget and admin capacity, and excess demand there shows as waiting, not price. A high public share frees pop income and lowers the national saving modifier.

## 8. Labour (SPEC-005, modernised)

Labour markets are per occupation per state. Labour force = pop size × working share (scenario data, ~45–55%).

### 8.1 Eligibility by education

| Occupation | Minimum education |
| --- | --- |
| Farmers, labourers, service workers | Basic |
| Skilled workers, military | Secondary |
| Officials | Secondary (tertiary for a senior share set by the state) |
| Professionals | Tertiary |
| Technologists | Tertiary; advanced for 30% of slots |

A pop can take any job it qualifies for. Working below its own occupation is underemployment. **Retraining** raises education: tier 1 → secondary 12 months, $15,000 per person; secondary → tertiary 24 months, $40,000; professional → technologist conversion 12 months, $25,000. Paid by the pop from savings or by a state programme (admin burden; fills longest-unemployed first). Natural mobility: 0.1% of a pop's labour force a month moves up one occupation where there are vacancies, scaled by education met.

### 8.2 Employment status

| Status | Pay | Benefits and tax |
| --- | --- | --- |
| Formal | Occupation wage | Full |
| Self-employed | Wage × 0.9, varies with local demand | Partial |
| Gig or platform | Wage × 0.8 | None; little tax |
| Informal | Wage × 0.5 | None; untaxed |
| Not seeking work | None | Pension, disability, family support |

Starting shares (formal / self / gig / informal / not seeking): US 62/5/5/3/25; Europe 58/8/3/5/26; China 35/10/10/25/20; Russia 55/5/3/12/25. People losing formal jobs move to gig (needs platform corporations) or informal work (capped by low-end local demand), else unemployment; after 12 months unemployed, 2% a month become not seeking.

**Turnover and re-entry (SPEC-036, approved 2026-12-20):** monthly per state and occupation, before matching. Quits: q₀ × (V ÷ U)^0.3 of the employed, 0.5–4% a month (q₀ US 2.3%, Europe 1.2%, China and Russia 1.8%); quitters become unemployed and their jobs vacancies. Layoffs follow 8.3, plus a floor of 0.5% a month (US) or 0.3% (elsewhere) for churn the sim doesn't model. The not-seeking of working age rejoin at 3% × min(1, V ÷ U) × g a month, g = 1.5 − (deposits ÷ a month's income) ÷ 12, held to 0.75–1.5, so people with savings stay out longer and people without come back sooner. Figures approximate (`docs/open-specs.md`, Resolved).

### 8.3 Hiring, matching and layoffs

- **Vacancies** = target staff (capacity in use × staff per level × mix) − current staff, weekly.
- **Matching** monthly per occupation per state: hires = m × √(U × V), m = 0.6 (raised by job-search services and platforms, lowered by education-job mismatch). Hires go to own-occupation applicants first, then qualified applicants from other occupations, pro rata by pop size in index order.
- **Layoffs:** after 4 loss-making weeks, or if the wage bill cannot be paid, or when inventory is over its cap: 10% of staff a week, across occupations by mix, last hired first (employment records keep the hiring week). Union density above 50% halves layoffs. Severance (weeks of wage, US ~0, EU ~20) is paid from cash.

### 8.4 Wages

Set once a year per occupation per state (staggered by state id):

```latex
\text{raise} = \pi^{e} + 2\% \times \ln\!\left(\frac{V}{U}\right) + \Delta\text{union premium}, \quad \text{bounded } -2\% \text{ to } +8\% \text{ real}
```

- π^e is national expected inflation (section 9.5). Clamp V/U to 0.1–10 before the log.
- Money wages are not cut, except by firms in distress (up to −5%). Minimum wage floors every wage. Starting wages are scenario data (real 2020s wages projected), relativities for reference: farmers 0.6, service workers 0.65, labourers 0.75, skilled 1.0, military 1.0 (defence budget), officials 1.2, professionals 1.6, technologists 2.0.
- **Firm wage** = occupation wage × (1 + 0.3 × the corporation's markup above its sector average + 0.5 × a_g) × union premium (1 + 0.15 × density) × employment-status pay factor.
- **Monopsony:** where one corporation employs over 30% of an occupation in a state, it pays up to 20% below (linear from 30% to 100% share).
- **Strikes:** a unionised pop with militancy over 60 can strike; its establishments produce nothing that week.

### 8.5 Income without a job

| Payment | Default 2037 |
| --- | --- |
| Unemployment benefit (replacement × occupation wage, max duration) | US 40% / 6 months; EU 60% / 12; China 20% / 6; Russia 15% / 6 |
| Pay-as-you-go pension (replacement × wage, retired share) | US 40%; EU 55%; China 30%; Russia 30% |
| Universal basic income | None at start |

Funded pensions are in section 10.3. After benefits end, pops live on savings, then fall short of needs.

## 9. Prices and markets (SPEC-004, modernised)

### 9.1 Pricing regimes

| Regime | Goods | Rule |
| --- | --- | --- |
| Commodity benchmark | Raw goods, refined fuel, steel, aluminium, chemicals, plastics, fertiliser, cement, lumber | One world price, daily; region price = benchmark + basis |
| Network | Electricity, compute | Daily per region, gap rule |
| Markup | All other manufactured goods; military goods outside procurement | Corporation sets price monthly, cost plus markup |
| Rent | Housing | Daily per state, gap rule, k = 0.25% |
| Services | The 9 service categories | Services layer (section 4.2), not goods markets |

### 9.2 Gap rule (benchmarks, networks, rents)

```latex
g = \frac{D - S}{\max(D, S)}, \qquad P_{t+1} = \operatorname{clamp}\big(P_t (1 + k g + 0.005 S_{\text{spec}}),\ 0.2R,\ 5R\big)
```

No move when |g| < 1%. k: electricity 5%, raw goods and compute 2%, intermediate 1%, services 0.5%, housing 0.25%. S_spec is the commodity speculative position (benchmarks only, section 10.9). Raw computation: P × (10,000 + k_raw × g_raw ÷ 10,000) ÷ 10,000, then clamp.

**Basis** per region = transport cost from the cheapest supplier (SPEC-009) + tariffs + a shortage term that moves 5% of benchmark a day at full regional gap, bounded ±50% of benchmark.

### 9.3 Markup pricing

Per corporation, per good, per region it sells in, monthly:

```latex
P^{*} = c (1 + \mu), \qquad \mu = \mu_{\text{sector}} + 0.5\,\text{HHI} + 0.1 \frac{u - 0.85}{0.15} - 0.1 \frac{\text{inventory days} - 30}{30} + 0.1 \times \text{intangible intensity}
```

- c = last month's unit cost (inputs, labour, and WACC × capital per unit). μ_sector: consumer 15%, advanced manufacturing and defence 20%, chips and chip tools 30%, pharmaceuticals 60%.
- The price moves toward P* by at most 2% a month, or by monthly π^e + 2% when π^e > 4% a year.
- A seller 10% above the regional average loses 10% of its buyers' share a month (linear).
- **Producer subsidies (SPEC-025, resolved 2026-12-15).** A producer subsidy at rate r of sale value is partly passed on: P* = c (1 + μ) ÷ (1 + θ r), with pass-through θ = 1 − 0.5 HHI. A competitive market (HHI near 0) passes nearly all of it to buyers; a monopoly (HHI 1) passes half, the result for a monopolist facing linear demand, and keeps the rest as margin. Benchmark goods are unaffected (their price is the world price plus basis).

### 9.4 Clearing, rationing, inventory, backlogs

- Daily per market in index order: collect supply (output, inventory, stockpile release, imports) and demand by class; allocate; settle at today's price; update price.
- **Allocation when short** follows the nation's allocation regime (section 9.7). Each buyer group in a market gets one fill ratio; truncation leftovers go to buyers in ascending index order.
- **Inventory:** up to 30 days of output; the excess is written off. Services, housing, electricity and compute cannot be stored.
- **Order backlogs** for made-to-order goods replace rationing: lead times naval vessels 36 months, ships 24, military aircraft and drones 18, aircraft 12, armoured vehicles and chip-making tools 9, guided missiles 6. Shortage shows as a longer queue and a higher quoted price.

### 9.5 Inflation expectations

Monthly per nation:

```latex
\pi^{e} = \text{cred} \times 2\% + (1 - \text{cred}) \times \pi^{e}_{\text{adapt}}, \qquad \pi^{e}_{\text{adapt}} \mathrel{+}= 0.2 (\pi_{12m} - \pi^{e}_{\text{adapt}})
```

Credibility (0–1) rises while inflation stays near 2% under an independent central bank and falls otherwise. Start: US 0.6, Europe 0.8, China 0.7, Russia 0.4.

### 9.6 Stockpiles and price policies

- Per strategic good, a target in days of national consumption (0–180). Buy at price ≤ 1.0× reference from surplus after all other buyers (≤ 10% of regional supply a day); release ≥ 1.5× reference (≤ 1/30 of the stock a day); storage 0.1% of value a month; manual release by command.
- **Tariffs** (per good per partner), **producer subsidies**, **consumer subsidies** (per buyer class), **price caps** (imports stop while below the regional price; shortages are rationed), **price floors** (state buys surplus into stockpile). Every policy shows its budget cost and winners and losers.
- Starting regional price factors are scenario data (for example gas 0.6 North America, 1.6 Europe, 1.3 China, 0.4 Russia).

**Price floors (SPEC-022, resolved 2026-12-14).** A floor is support buying.

- After clearing, the nation buys its own sellers' unsold output at the floor into its national stockpile (storage 0.1% a month; stockpile admin burden, 5.6). Funded from nowhere until state budgets (M6), with the cost recorded.
- **Top-up:** while the regional price is below the floor, the nation's sellers are paid the floor on all their sales, including market sales. The state pays the difference (recorded).
- **Price effect:** support buying counts as state-class demand (9.8 class 3) on the same day, so the gap rule lifts the regional price toward the floor and support buying shrinks as it gets there. In a shared region this also lifts neighbours' prices.
- Only storable goods can have a floor (not networks or housing).
- **Mode (SPEC-027, resolved 2026-12-15).** A floor is either a **deficiency payment** (the above: top-ups plus buying the unsold) or **intervention buying**: below the floor, sellers sell to the state at the floor instead of to the market, all of their offer at 5% or more below it (*estimate*), falling linearly to none at the floor, with no top-up on market sales. This takes supply off the market, so the price settles just below the floor and the stockpile absorbs the surplus. Intervention applies to benchmark goods only. The nation chooses the mode; a planned economy may only intervene. AI nations choose from conditions: poor supply reliability or food-security worry favour intervention, fiscal room and competitive producers favour deficiency payments.

**Price caps (SPEC-023, resolved 2026-12-14).** A cap is a domestic sub-market. While the regional price is above a nation's cap, the nation's own sellers in the region serve its buyers first at the cap. Foreign sellers stop selling to it, any domestic surplus is sold to the rest of the region at the market price, and a shortage is rationed by the allocation regime (9.7).

- **Coverage:** goods first (step 2.5b). Electricity follows once the goods version passes its tests, with the same sub-market inside `Markets.AllocateNetworks`. Compute and telecoms cannot be capped in Phase 1. Housing uses rent control (10).
- **Fade (SPEC-026, resolved 2026-12-15):** imports don't stop at once. While the regional price is within 5% above the cap (*estimate*), the cheapest importers still sell at the cap: the nation imports a share s of its shortfall, s falling linearly from 1 at the cap to 0 at 1.05 × cap, competing for the region's supply as spot demand and paid at the cap. The price settles just above the cap with partial imports rather than switching the cap on and off.
- **Contracts:** contracted inputs priced above the cap are paid at the cap. The seller may end the contract at its next renewal without penalty.
- **Black market:** none until admin coverage and friction are coded (stopgap). Then the off-book share of the capped nation's supply, sold at the uncapped price and untaxed, is:

```latex
\text{off-book share} = \min\!\Big(0.25,\ 0.5\big(P_{\text{uncapped}} / \text{cap} - 1\big)\Big) \times \big(1 - 0.5\,\min(c, 1)\big) \times (1 + F)
```

**Stand-in buyer's nation (SPEC-024, resolved 2026-12-14).** Until M3 brings real pops' demand, the goods stand-in final buyer (SG-012) in a region is split between nations by their share of the region's population, recounted each time it is used (no new saved field). Each nation's slice demands base × reference ÷ the price it faces, so a capped or subsidised slice buys more. This is how caps and consumer subsidies for pops find a nation's own demand.

### 9.7 Allocation regimes and standing policies

Approved 2026-12-13 (review item 5, revised from the user's note: allocation is contingent on government type and pre-existing policy). Each nation has an **allocation regime**, set by its government type and changeable by reform:

| Regime | 2037 users | How a shortage is allocated |
| --- | --- | --- |
| Market | US, Europe, Japan, India | Contract buyers first, then spot buyers by price (the price rises until spot demand fits). An emergency allocation law (like the Defense Production Act) can impose a priority list, but needs legislation and costs admin capacity |
| State-guided | China, Russia, Gulf monarchies | A standing priority list of strategic sectors (default: defence, state-owned establishments, energy, chips) is served first, then contracts, then spot by price. The leader changes the list by decree |
| Planned | None at start; command-economy government types | The state sets prices and a full priority order for every good; prices do not move and shortages show as queues (unserved share), like the public-provision rule for services |

- **Contracts:** each corporation buys a share of each input under contract (default 70% for intermediate and advanced inputs, 30% for commodities, *guess*), at the 3-month average price indexed monthly. Contract buyers are served before spot buyers. Pops buy spot.
- **Export buyers** are served after domestic buyers under state-guided and planned regimes, and by price under market (export controls aside).
- **Standing per-good policies** carried over from the scenario, changeable by the player:
  - **Controlled price with quota:** a good sold to pops at a fixed price up to a ration per head, the rest at market (India's subsidised grain, Gulf and Russian domestic fuel and gas, Egypt's bread). The state pays the gap or forces domestic sellers to supply the quota at that price.
  - **Standing export controls:** licences or bans (China's rare-earth licensing, India's periodic rice export bans).
  - **Strategic reserves** (section 9.6).
- **Cost:** one regime value per nation and a few flags per good per nation. The market pass is the same; only the order of buyer groups differs.

### 9.8 Buyer classes and shortage allocation (SPEC-018, resolved 2026-12-14)

`Market.DemandByClass[5]`, in index order:

| Index | Class | Who is in it |
| --- | --- | --- |
| 0 | Contract | Establishment purchases covered by term contracts (9.7 defaults: 70% of intermediate and advanced inputs, 30% of commodities), and export term contracts (SPEC-009 section 5) |
| 1 | Firm spot | Other establishment purchases: recipe inputs and upkeep not under contract, and capital-project materials (10.1). Stored as two sub-totals: **priority** (establishments in a sector on their nation's priority list) and **other** |
| 2 | Pops | Household purchases |
| 3 | State | Procurement (military goods outside backlogs), public provision inputs, government office inputs, state investment capital |
| 4 | Export | Spot export bids from other regions (SPEC-009 section 4.4) |

- **Stockpile buys are not a class.** They run after clearing and take only the surplus (9.6). Releases are supply. Made-to-order goods use backlogs (9.4).
- **When a market is short**, in index order:
  1. Class 0 (contracts) is filled first in every regime; planned economies treat plan orders as contracts.
  2. The rest is split among the region's nations pro rata to their remaining demand, with Export as one more bucket. Supply from sellers in state-guided or planned nations serves their own nation's buyers before the Export bucket; market nations' sellers treat exports like any buyer.
  3. Each nation orders its own share by regime: **market**: firm spot, pops and state pro rata (an emergency allocation law switches named goods to the state-guided order); **state-guided**: state and priority firm spot, then other firm spot, then pops; **planned**: the state's full order for the good (default state, priority firm spot, pops, other firm spot), prices fixed, the unfilled share shows as queues.
- **Controlled price with quota:** the quota part of Pops demand is served right after contracts, in every regime.
- **Consumer subsidies per buyer class** apply to class 2, or to classes 0 and 1 together (firms), chosen per subsidy.
- **Cost:** class totals are summed daily. The per-nation split is computed only for short markets holding more than one nation.

## 10. Capital, finance and the credit cycle (SPEC-006 and finance additions)

### 10.1 Capital stock

| Building class | κ | Spending mix | Build months | Structural wear / yr |
| --- | --- | --- | --- | --- |
| Farms, ranches, plantations, logging | 1.0 | Machinery 60, construction 20, steel 10, cement 5, lumber 5 | 12 | 3% |
| Mines, oil and gas fields | 2.0 | Machinery 50, construction 30, steel 15, cement 5 | 24 | 5% |
| Heavy processing | 1.5 | Machinery 40, construction 30, steel 20, cement 10 | 36 | 3% |
| Light processing and consumer | 0.7 | Machinery 45, construction 30, steel 12, cement 8, glass 3, lumber 2 | 18 | 3% |
| Advanced manufacturing and defence | 1.0 | Machinery 50 (robots up to half at high automation), construction 25, steel 12, cement 8, glass 5 | 24 | 3% |
| Commodity chip fab | 2.5 | Chip tools 65, construction 20, cement 5, steel 5, glass 5 | 36 | 5% |
| Advanced fab | 4.0 | as commodity fab | 36 | 5% |
| Power: gas / coal | 1.5 / 2.5 | Machinery 40/35, construction 30, steel 20, cement 10/15 | 24 / 36 | 3% |
| Power: nuclear | 12 | Construction 40, machinery 30, cement 15, steel 15 | 84 | 2% |
| Power: hydro | 6 | Construction 45, cement 30, machinery 15, steel 10 | 60 | 1% |
| Power: wind / solar | 5.2 / 5.7 | The line's upkeep mix + 15% / 10% construction | 18 / 12 | 4% |
| Data centre | 2.0 | Advanced chips 50, components 15, construction 15, machinery 10, cement 5, steel 5 | 18 | 15% |
| Services and government | 0.6 | Construction 45, consumer electronics 15, cement 10, steel 10, machinery 10, lumber 5, glass 5 | 18 | 2% |
| Residential housing | 20 | Construction 50, cement 15, lumber 15, steel 8, glass 4, plastics 4, household goods 3, copper 1 | 24 | 1.5% |
| Construction company | 0.3 | Machinery 60, vehicles 40 | 6 | 8% |

- Capital under construction W converts to K at W/T a month, buying its spending mix in the region's markets as it goes, so building booms run into construction capacity.
- Paid upkeep (recipe machinery, robots, tools) keeps K at structural wear. Unpaid upkeep wears that share at 10% a year (how a tool embargo erodes fabs).
- Capacity use below 60% for 12 months doubles wear. Six months of losses write K down 2% a month.
- **Refit** (to a newer generation or another line): 60% of new cost, 6 months offline.

### 10.2 Investment and funding (by corporations)

Monthly per corporation (staggered), across its establishments and candidate new ones, ranked by expected return, funded in that order within its total:

```latex
\text{invest per year} = \operatorname{clamp}\big(0.5 (\text{ROIC}_e - \text{WACC}),\ 0,\ 25\%\big) \times K + \text{maintenance}
```

- ROIC_e = trailing 12-month operating profit ÷ K; no expansion below 80% capacity use.
- WACC = 0.4 × cost of debt + 0.6 × cost of equity (target debt share by industry is scenario data). Cost of debt = loan rate, or bond yield for corporations with K > $5bn. Cost of equity = the index earnings yield.
- **New establishments:** monthly per state, if an absent building type would earn more than WACC + 2% at regional prices, the domestic sector corporation (or a named one already in the industry and nation) founds 0.25 levels of capital. Resource buildings need deposits.
- **Funding order:** retained earnings (profit after tax − payout, default payout 50%; buyback tax lowers it), bank loans (10-year), bonds (K > $5bn, 10-year), new shares at index valuation.
- **State investment** by command, funded from the budget, state-owned.

### 10.3 Holders and pensions

| Holder (one book per nation) | Funded by | Default allocation |
| --- | --- | --- |
| Banks | Deposits, created by lending | Loans, government bonds, mortgages |
| Pension funds | Contributions under funded pension rules | Shares 52%, bonds 40%, property 8% (to 12% when equity volatility is high) |
| Asset managers (incl. private equity landlords) | 401k-style and personal savings, capitalists' portfolios | Shares 76%, bonds 19%, property 5% (to 10% with high sentiment) |
| Private credit and hedge funds | 10% of pension fund and asset manager assets ("alternatives") | Loans to firms banks turn away; commodity positions |
| Insurers | Premiums | Bonds 70%, shares 20%, property 10% |
| Sovereign wealth funds | Budget surplus or resource revenue (policy) | Domestic and foreign shares and bonds by return and strategic weights |
| Capitalists | Own savings | Direct stakes, mostly domestic |
| The state | Budget | SOE stakes, bailouts, nationalisations |
| Owner-occupier pops | Savings and mortgages | Housing shares of their own state only |

The private-credit share of pension and asset-manager money rises 1 point per point of bank capital requirement above 10%.

**Pension rules** (policy): pay-as-you-go (payroll tax pays pensions; default US Social Security, most of Europe, China, Russia); mandatory funded (share of wages into pension funds); voluntary funded 401k (contribution by tier: ~2% / 5% / 8% of wages; US default). Retirees draw 4% of fund balances a year, so retiree income moves with markets.

### 10.4 Banks, money and bonds

- **Endogenous money:** a loan creates a matching deposit; repayment destroys it. Money supply = total deposits. Lending is limited by capital, collateral and confidence, not by deposits.
- Lending limit: bank equity ÷ capital requirement c (default 10%, policy 4–20%); each firm's debt ≤ (2 + 2C) × yearly profit; loans ≤ 50% of collateral (K valued at the index P/E).
- Loan rate = policy rate + 2% + (6% − 4% × C). Deposit rate = policy rate − 0.5% (floor 0). Bank payout 50% of profit.
- **Government bonds** fund deficits; bought by banks, pension funds, asset managers, insurers, sovereign wealth funds and the central bank:

```latex
\text{yield} = \text{policy rate} + 1\% + 0.03 \max(0, \text{debt/GDP} - 90) + 0.5 \max(0, \pi^{e} - 2\%) + \text{rating spread}
```

(debt term per percentage point of GDP; rating spreads in 10.11).

- **Starting debt** (% of GDP, firm / household / government): US 80/75/130; Europe 100/55/95; China 160/65/110; Russia 50/25/25.
- **World lending pool** (SPEC-009 section 13): with one currency, banks with surplus deposits lend into a world pool and deficit nations' banks and governments borrow from it at the pool rate + sovereign spread; borrowing freezes when the spread passes 6 points (sudden stop). Debt only; it moves deposits and creates no money.

### 10.5 Equity index, confidence and crises

- **Index** per nation: P/E_fund = 1 ÷ (r + 4.5% − g_e), bounded 8–40, where r = 10-year bond yield and g_e = 3-year average real growth capped at 4%. P/E = P/E_fund × S.
- **Sentiment** monthly: S += 0.3 × 6-month index return + 0.05 × (C − 0.5) − 0.1 × (S − 1), bounds 0.5–2.5.
- **Confidence C** (0–1) monthly: +0.01 per point of 12-month real growth above 2% (negative below); −0.05 per 1% of loans defaulting in the month; −0.01 per 10% index fall over 3 months; +0.02 in a bailout month; −0.1 when a major bank fails; −0.02 × (C − 0.5). Start: US 0.4, Europe 0.5, China 0.45, Russia 0.35.
- **Defaults:** a corporation that cannot service debt for 3 months defaults (lenders recover 40%, owners lose equity).
- **Credit crunch** when C < 0.25: firm debt limit drops to 1 × profit; banks refuse to roll over 2% of loans a month.
- **Investment banks:** earn 2% of issuance and 0.5% of monthly turnover. Unless separated (Glass–Steagall policy), they hold equities at 10× leverage on the bank balance sheet, so index falls hit bank equity.
- **Banking crisis situation** when bank equity < c: **bail out** (state restores c + 2%, adds to debt, C +0.02 a month for 6 months, confidence rises 1.5× faster for 10 years), **nationalise** (shareholders wiped, state-directed lending, admin burden), or **let fail** (uninsured deposits lost, lending stops 12 months, C = 0.1, moral hazard resets). Deposit insurance default: full for tier 1–3 pops, 50% for capitalists.

### 10.6 Housing, mortgages and the retirement-housing loop

Pension and 401k money is the bulk of what asset managers and hedge funds deploy, and they buy property as a "safe" asset. So retirement savings, house prices and credit form one loop: rising markets lift pension wealth, more flows into property and mortgage bonds, house prices rise, collateral and confidence rise, banks lend more; a crash runs it backwards and hits retirees and homeowners at once.

- **House price index** per state:

```latex
\text{value} = \frac{\text{yearly rent}}{\text{bond yield} + 1.5\% - g^{e}_{\text{rent}}} \times S_{\text{house}}
```

g^e_rent = 3-year rent growth; S_house uses the sentiment rule at half speed, bounds 0.6–1.6. Clamp the denominator to at least 2%.

- **Buyers** of housing shares compete monthly for the same stock: owner-occupier pops, pension funds, asset managers. When funds outbid pops, the ownership rate falls and rent flows to fund holders. Start ownership: US 65%, China 90%, EU 70%, Russia 90%.
- **Mortgages:** LTV cap 80% (policy 50–100; banks drift toward the cap as C rises); 25 years; debt service ≤ 40% of income at origination; fixed-rate share US 90%, EU 50%, China 10%, Russia 30% (fixed loans reprice only on sale or refinance, ~5% a year; the rest reprice with the policy rate). **Default** when payments > 50% of income and the home is worth less than the loan, or the pop is jobless past its savings; lenders recover 70% after a 12-month sale, and forced sales press on the price index.
- **Securitisation:** banks sell a policy share of mortgages (default US 30%, others 10%) as mortgage bonds to pension funds and asset managers. Sold loans leave the capital requirement; while C > 0.7, LTV and debt-service caps drift up 5 points per 10% securitised. Defaults then land on retirement funds.
- **Levers:** LTV and debt-service caps, limits on institutional home buying, foreign-buyer tax, rent control (lowers rent, value and building), securitisation rules.

### 10.7 Private credit and hedge funds

Lend to firms banks turn away at loan rate + 3%; no capital requirement but a 2× leverage cap (policy). When their loans default or the index falls 20% in a year, they de-lever: sell shares and call loans (fire sale, sentiment down further); losses pass to pension and 401k balances. Levers: non-bank leverage cap, disclosure (halves the fire-sale effect), crisis access to central bank lending (raises their risk-taking).

### 10.8 Insurers and climate risk

Premiums ~3–4% of GDP (*guess*); property premium = base × (1 + 4 × ClimateRisk). Claims from climate events (the minor climate system). When ClimateRisk > 0.6 or 3-year claims exceed premiums by 50%, insurers withdraw from a state's housing: uninsured homes cannot take mortgages, house values fall 20–30% over two years (*guess*, Florida and California 2023–25), defaults rise. Levers: state insurer of last resort, mandatory cover, building standards, managed retreat.

### 10.9 Commodity speculation

Per benchmark, speculative position S_spec in −1..+1 (held by private credit and hedge funds) follows 3-month momentum and inflation expectations, moving ≤ 0.1 a week, and adds 0.5% × S_spec to the daily benchmark move. A move of more than 15% against S_spec in a month triggers margin calls: they sell equities and equity sentiment falls 0.05. Levers: position limits (cap ±0.5), higher margin requirements.

### 10.10 Sovereign wealth funds

A state holder funded by a policy share of surplus or resource revenue (default Saudi Arabia 30% of oil revenue; others by scenario). Start (*guess*): Gulf ~$5tn combined, China ~$2.5tn. Buys domestic and foreign shares and bonds by expected return plus player-set strategic weights. A stake over 10% of a foreign corporation gives sphere influence over its home nation (finance lever) and a say in its investment ranking. **Investment screening** (policy, CFIUS-style) can block foreign state holders by sector or stake size; blocking costs relations.

### 10.11 Sovereign ratings

Quarterly, AAA to D, from debt/GDP, deficit, growth, inflation, political stability and default history (weights 35/20/15/10/15/5, *guess*). Spread added to the bond yield: AAA 0, AA 0.2%, A 0.5%, BBB 1%, BB 2.5%, B 5%, CCC 10%. Falling below BBB forces pension funds and insurers to sell that nation's bonds. Downgrades are news events and feed the US Debt Reckoning situation.

### 10.12 Central bank and fiscal levers

- **Policy rate** per nation. Independent central bank: Taylor rule 2% + π + 0.5(π − 2%) + 0.5 × output gap, bounded 0–20%; otherwise set by the player. Start: US 5%, Europe 3%, China 2%, Russia 12%.
- **QE:** buying 5% of GDP of bonds lowers yields 0.25 points and raises P/E 5%.
- **Other levers:** capital requirement, LTV, deposit insurance, pension rules, capital gains tax (raises cost of equity by 0.3 × rate), buyback tax, Glass–Steagall, bailouts, deficit spending (crowds out bank and fund demand), **state-directed credit** (lend to listed sectors at the policy rate regardless of return; overcapacity and hidden bad loans that land as one crisis when recognised).

## 11. Trade (SPEC-009, resolved)

Resolved 2026-12-13: all 18 items of the trade proposals review approved. Full rules, numbers and start data are in `spec-009-trade.md`; this section is the summary to build from, and the per-spec file holds the detail.

- **Regions (T1):** 26 Earth market regions (3 US, 5 Europe, 2 Russia, 2 China, and so on), drawn so no two majors share one. Nations in a region share its price; same-region trade between nations is split by partner supply share so tariffs and sanctions still apply.
- **Graph (T2):** 45 nodes (26 regions, 10 chokepoints: Hormuz, Bab el-Mandeb, Suez, Malacca, Taiwan Strait, Panama, Turkish Straits, Danish Straits, Gibraltar, Northern Sea Route; 9 sea junctions). About 60 sea edges, land corridors in three capacity classes, named pipelines (oil, gas, refined fuel) with fixed capacity including the Hormuz bypasses, electricity interconnectors between neighbours, and telecoms links. Chokepoints are Open, Risky, Restricted or Closed. Ports have container, bulk and energy (incl. LNG) capacity with congestion costs. Cheapest-route tables (26 × 26 per mode and access set) are rebuilt only when the graph changes.
- **Freight (T3):** four fleets (container, dry bulk, tanker, gas carrier) built from the ships good; capacity in tonne-km a day calibrated to 80% use at start; rate = base × (1 + 0.1u ÷ (1 − u)), u ≤ 0.97; shipping corporations earn it; ships carry flag and owner nations; a shadow tanker fleet exists.
- **Flows (T4):** gravity seeds 2037 flows only. Commodities and electricity: daily sticky arbitrage per importer, good and its 4 cheapest suppliers by delivered cost (price + route + freight + tariff wedge + finance and insurance), moving 10% toward current × (1 + 5 × margin). Manufactured goods: monthly corporation share shifts with an Armington home-bias weight per good. Fixed index order, fixed point.
- **Term contracts (T5):** long-term deals on top of the rolling contracts in 9.7: volume with take-or-pay, 1–25 years, fixed, benchmark or cross-indexed prices; placed first, freight first, filled before spot; breach penalty; force majeure on war, closure or sanctions.
- **Agreements and trade blocs (T6):** MFN, FTA, customs union (common external tariff), single market (no standards barrier, free services, free movement of pops, common budget), plus economic modules. Each depth has set effects on tariffs, standards barriers, digital access, home bias and labour mobility, scaled by the bloc's implementation quality. Named real blocs exist at the 2037 start (EU single market, EEA, EU–Turkey customs union, USMCA, EAEU, ASEAN, RCEP, CPTPP, Mercosur, GCC, AfCFTA, SACU, ECOWAS, EAC, SAFTA and about 15 bilateral FTAs), each with depth, members, coverage and decision rule; nations form, join, leave and deepen them through the deal builder. Trade blocs are economic only and fully separate from the security layer (T18). Rules of origin are checked monthly from each corporation's input sourcing share. A world **rules-based order meter** (0–100, start 35) falls with breaches and with the retreat of sea-lane guarantors, and sets how costly discrimination is.
- **Barriers (T7):** tariffs, tariff-rate quotas, quotas and bans, standards as tariff equivalents, carbon border charge from production lines, anti-dumping and safeguards, local content, export taxes and bans; set by sector and partner group; one wedge table per importing nation × good × partner group, rebuilt on policy change; every change previews its effects.
- **Sanctions (T8):** embargo, entity list, financial (rail cut-off, reserve freeze), services (insurance ban, price cap) and secondary layers. Corporations comply with secondary sanctions when the sanctioner's market is worth over 3× the target's. Leakage uses the smuggling rule in section 15, scaled by price incentive.
- **Export controls (T9):** per good or technology generation; licence policies; direct product reach above 25% intangible or tool content; effectiveness by coalition coverage of world capacity; target indigenisation drive.
- **Finance and insurance (T10):** monthly wedge per flow from policy rate, country spread, transit days, cargo and war-risk premiums; doubles under a credit crunch; insurance denial; export credit agencies as a sway lever.
- **Services trade (T11):** the services layer's digital trade (4.2) with digital access per partner pair, remote work and licence fees as exports; tourism later.
- **Currency and rail (T12):** a currency id and a payment rail id on every flow and contract; rails live in Phase 1, currencies in Phase 3.
- **Balance of payments (T13):** current account per nation; a **world lending pool** recycles surplus deposits to deficit banks and governments at the pool rate + sovereign spread, with a sudden stop when spreads pass 6 points (debt only; see 10.4). Job losses in tradable sectors are attributed to partners and feed grievances.
- **AI and autopilot (T14):** monthly rule-of-thumb trade stances; players can delegate trade policy with a goal and lock settings.
- **Supply-chain risk (T15):** extends section 16 with per-corporation risk memory and a dependency readout per strategic good.
- **Leverage (T16):** asymmetric dependence gives leverage, informal coercion, anti-coercion pacts, and sway.
- **Readouts (T17):** flow, price, dependency, sanctions and sea-lane map modes; freight panel; policy previews.
- **Sea-lane guarantors (T18):** navies deploy presence on lane segments; security = presence ÷ (presence + threat) sets war-risk premiums. Protectors choose open to all, security escort (defence and escort partners only) or withdrawn per lane group. US open-to-all patrols are a pillar of the rules-based order: as the US withdraws, the meter falls, outsiders pay more on escorted lanes, and trade fragments toward security groupings. This layer is separate from trade blocs; membership in one never implies the other.
- **Cost:** about 1 ms a day in all (SPEC-009 section 20).

**Space hooks:** any node can be a market region (no assumption of a map province or coast); `Launch` edges from spaceport regions cost `LaunchCostPerKg` × the good's mass per lot (2037 ~$1,000–2,000/kg, *guess*); supply carries an origin tag. Phase 1 creates no launch edges and writes only `Earth`.

### 11.1 Trade scenario data (SPEC-012, stopgap approved 2026-12-14)

Approved as a stopgap: the method and values below are used until better data replaces them. Each value lives in scenario data, marked as a stopgap.

| Data | Source and method |
| --- | --- |
| Sea edge lengths | Shortest sea routes between node points from a maritime network (for example Eurostat MARNET, as in the open-source `searoute` library), rounded to 10 km |
| Land corridor lengths | Rail polylines (Natural Earth or OpenStreetMap) between each region's main hubs |
| Port capacity per terminal kind | 2023–25 throughput per region ÷ 0.8 utilisation, grown to 2037 at the region's trade growth |
| LNG terminals | Liquefaction and regasification by country from the IGU World LNG Report and GIIGNL, plus projects under construction, summed by region |
| Electricity interconnectors | ENTSO-E (Europe), NERC and national grid data (North America), State Grid UHV lines (China); estimates elsewhere |
| Gravity seed | CEPII BACI bilateral trade (HS6, 2022–24) mapped to the 49 goods and 26 regions, projected to 2037 by regional GDP growth; empty cells from a PPML gravity fit (distance elasticity about −0.9, *estimate*); then the setting changes below |

**Calibration anchors** (tests should land near these before setting shocks):

| Anchor | Figure | Source |
| --- | --- | --- |
| Hormuz | 20.9 Mb/d oil (1H 2025), about a quarter of seaborne oil; 11.4 Bcf/d LNG | EIA, World Oil Transit Chokepoints |
| Malacca | 23.2 Mb/d, 29% of seaborne oil; 9.2 Bcf/d LNG | EIA |
| Suez and SUMED; Bab el-Mandeb | 4.9; 4.2 Mb/d (1H 2025, reduced by Red Sea attacks) | EIA |
| Danish Straits; Turkish Straits; Panama; Cape | 4.9; 3.7; 2.3; 9.1 Mb/d | EIA |
| Saudi East–West pipeline | 7 Mb/d (reached March 2026) | Bloomberg |
| Container freight | Drewry WCI $4,358 per 40 ft (10 Dec 2026); Shanghai–Rotterdam $4,244; Shanghai–Los Angeles $6,523 | Drewry via ShipUniverse |
| War-risk insurance | Gulf 1–3% of hull value pre-war, 7.5–10% in July 2026; Bab el-Mandeb 0.5% | Al Jazeera, July 2026 |
| LNG | Liquefaction 524.5 Mtpa (end-2025); trade 437 Mt (2025); US exports 110.7 Mt | IGU World LNG Report 2026 |
| World fleet | 2.44 billion dwt, 112,500 ships (1 Jan 2025) | UNCTAD Review of Maritime Transport 2025 |
| Sea distances (*approximate*) | Shanghai–Rotterdam via Suez ~19,500 km, via Cape ~25,500 km; Ras Tanura–Ningbo ~11,000 km; Houston–Rotterdam ~9,300 km; Shanghai–Los Angeles ~10,500 km; New York–Los Angeles via Panama ~9,700 km | Standard routes |

**2037 start values** (*estimates*):

| Item | Value |
| --- | --- |
| Chokepoints | Hormuz risky, war-risk premium 1% of hull value per transit; Bab el-Mandeb risky, 0.3%; Suez, Malacca, Panama, Danish and Turkish Straits open |
| Hormuz bypasses | East–West 7 Mb/d; UAE 3 Mb/d (Habshan–Fujairah plus the planned second line) |
| Freight at start | Container rate index 1.3× its long-run level; tanker and bulk 1.0× |
| LNG liquefaction (Mtpa) | US South and Gulf 230; Gulf 110; Oceania 80; Canada 40; Siberia and Far East 45; West and Central Africa 40; East and Southern Africa 25; Southeast Asia 50; Levant and North Africa 30; Andean 15; Mexico and Caribbean 25 (~690) |
| LNG regasification (Mtpa) | Japan and Korea 300; Coastal China 180; Europe's four regions 260 together; South Asia 90; Southeast Asia 90; others from GIIGNL (~1,300) |
| Interconnectors (GW) | Within Europe 10–25 per pair; Central–Eastern Europe 3; Europe–Russia 0; US regions with each other 10; US–Canada 20; US–Mexico 2; North–Coastal China 80; none elsewhere |
| Gravity seed changes | Russia–Europe trade near zero; Russia's trade redirected to China, India, Turkey and Central Asia; Taiwan folded into Coastal China with fab exports zero; the 2032–36 US tariffs applied |

## 12. Setting and start state

The 2037 start state, from the user's setting decisions and the plausibility review fixes the user approved directly. All values are scenario data (`Sim.Scenario`); numbers marked *guess* need tuning. Other review suggestions are not adopted.

### 12.1 Background the start state must reflect

| Event | Start-state effect |
| --- | --- |
| **2028 crisis:** the long aftershock of the 2026 Hormuz war (LNG shortage, drained strategic reserves), plus an AI investment bubble bursting and an economic crunch | US stagflation into the early 2030s; credit confidence and equity sentiment start below neutral (US confidence 0.4, credibility 0.6, section 10.5 and 9.5); AI-related corporations start with written-down capital; strategic reserves start low |
| **US presidents:** centre-left elected 2028, far-right 2032, far-left 2036 (in office at start) | Starting US policies are the new far-left administration's first settings layered on what the previous two left in force (for example tariffs from 2032–36) |
| **Russia after Ukraine:** Russia holds the land bridge to Crimea | Those occupied states are Russian at start |

### 12.2 Nations

| Nation | Starting conditions |
| --- | --- |
| Russia | **A pariah to Europe** (EU sanctions and embargo stay; Europe's pipeline-gas edges from Russia closed) but **transactionally accepted by the US** (sanctions waivers; US and Global South trade edges open). This is a ready-made US–Europe wedge. Kazakhstan part-way integrated (12.3) |
| Gulf | Split outcome of the Hormuz war. **Saudi Arabia and the UAE won** by routing exports through pipelines that bypass Hormuz (East–West pipeline to Yanbu, Habshan–Fujairah: bypass edges in the trade graph) and post-war prices, so they start with large sovereign wealth funds. **Qatar, Kuwait and Bahrain are damaged** (reduced LNG and oil capacity, smaller funds, weaker budgets). Hormuz is a chokepoint with an elevated risk premium |
| Japan | **Rising rates tied to US yields:** the 10-year JGB yield starts near 3% and follows US yields (each 1 point move in the US 10-year moves Japan's by 0.3 points, *guess*), squeezing a heavily indebted budget. **US Treasuries as a lever:** Japan's state holds about $1.1tn of US government bonds (a foreign holding, using the holder nation id); selling them is a command that raises US yields (+0.05 points per $100bn sold within a quarter, *guess*) at a cost to Japan's relations and to the value of what it still holds |
| China | **Ageing fast** (shrinking population, rising over-60 share; scenario demographic data), but **its size cushions it**: a huge labour force and domestic market slow the damage and fund automation |

### 12.3 Integration and Taiwan

- **Taiwan's fabs were destroyed** when China absorbed Taiwan: Taiwan states start with no fab capacity; their fab sites rebuild at 70% of normal cost. China has no EUV-generation (gen 2) advanced fabs.
- **Taiwan's engineers** were evacuated to the US and Japan, starting there as technologist pops and raising those nations' advanced fab staffing (TSMC's real evacuation planning).
- **Taiwan starts part-way integrated into China**, and **Kazakhstan part-way integrated into Russia** (on purpose, and reversible). Both showcase the integration mechanic; starting values come with that mechanic.

## 13. State finances: taxes, spending, debt and fiscal doctrine

Approved 2026-12-13. This replaces any Victoria II-style budget sliders: revenue comes from real tax bases in the sim, spending buys real goods and services or pays real people, and debt is priced by the bond market.

### 13.1 Taxes

Each nation sets rates by policy. Every tax is levied on a base the sim already tracks.

| Tax | Base | Notes | Start (US / EU / China / Russia, *guesses from 2020s structures*) |
| --- | --- | --- | --- |
| Personal income tax | Wages, by the four income bands of section 7.2 (progressive) | Compliance by employment status: formal 100%, self-employed 70%, gig 30%, informal 0% | Top rate 40% / 45% / 45% / 15% (Russia flat-ish 13–15%) |
| Payroll and social contributions | Formal wages | Funds pay-as-you-go pensions and benefits | 15% / 30% / 25% / 30% |
| Capital income tax | Dividends and realised gains to pops and capitalists | Raises the cost of equity (section 10.12) | 24% / 28% / 20% / 13% |
| Corporate profit tax | Corporation profit by nation | Profit shifting (section 6) erodes it; global minimum tax lever | 21% / 23% / 25% / 25% |
| VAT or sales tax | Pop purchases of goods and services | Exemptions per category (food, healthcare, education, housing) | 7% / 20% / 13% / 22% |
| Property tax | House price index × housing shares | Local; stabilises house prices slightly | 1% / 0.5% / 0% / 0.1% of value |
| Wealth tax (optional) | Pop financial and housing wealth above a threshold | Capitalists move up to 2 × rate of financial wealth a year to havens (avoidance; feeds elite flight) | None |
| Carbon tax or emissions trading | Tonnes of CO₂ from burning coal, gas, crude and refined fuel in recipes | Emission factors per fuel in data; optional border carbon adjustment as a tariff on carbon content of imports | 0 / $120/t (EU ETS) / $15/t / 0 |
| Resource royalties | Value of extraction output | Major revenue for petrostates | Scenario data (Saudi Arabia ~20%, Russia ~30% on oil and gas) |
| Tariffs | Imports (section 9.6) | | Scenario data |

- **Collection efficiency** = (1 − 0.5 × (1 − coverage)) × compliance (section 5.6), with compliance also reduced by friction (5.10).
- **Avoidance:** top personal rates above 45% shift 1% of capitalists' income per point above into capital income or havens (*guess*). Tax havens are small scenario nations that attract shifted profit and wealth.
- Anchors to check the totals against: general government revenue about 27–30% of GDP in the US, 40–45% in the EU, ~25% in China (with fees and land sales), ~33% in Russia (oil-dependent).

### 13.2 Spending

Spending is a set of programmes, each either **mandatory** (set by rules, so it moves with the economy) or **discretionary** (a yearly amount the player or doctrine sets). All of it flows into real markets or to real pops, so fiscal multipliers emerge from the sim instead of being a coefficient.

| Programme | Kind | What it buys or pays |
| --- | --- | --- |
| Pensions (pay-as-you-go) | Mandatory | Replacement rate × wage to retirees |
| Unemployment benefits, UBI | Mandatory | Per rules in section 8.5 |
| Public healthcare and education | Mandatory share of need | Healthcare and education services (section 7.7) |
| Administration | Discretionary | Government office output (wages of officials, inputs) |
| Defence | Discretionary | Military goods by procurement model; military pop wages |
| Infrastructure and state investment | Discretionary | Capital for state establishments and grid, transport, telecom networks |
| Subsidies and price support | Mandatory once enacted | Per policy (section 9.6) |
| Retraining | Discretionary | Education services |
| Stockpiles | Mandatory once targeted | Strategic goods |
| Interest | Mandatory | On government debt at issue yields |
| Bailouts | Event | Bank capital |

- Taxes falling and benefits rising in a downturn give **automatic stabilisers** without any special rule.
- The budget readout shows every programme and tax with its winners and losers (which pops, corporations and regions gain or lose).

### 13.3 Debt dynamics

Deficits are funded by bonds (section 10.4). The sim tracks the debt-to-GDP ratio d, which moves as

```latex
\Delta d \approx \frac{r - g}{1 + g}\, d - \text{primary balance (share of GDP)}
```

where r is the average interest rate on the debt and g nominal growth. Each nation's **r − g** is a headline readout. While r < g, a nation can run primary deficits and still stabilise debt; when r > g at high d, a **debt spiral** can start: yields rise with debt and expectations (section 10.4), ratings fall (10.11), and interest costs crowd out other programmes. This drives the US Debt Reckoning situation in the design doc (trigger: US interest above 20% of revenue, or the rating below AA, or yields up 2 points in a year; *guess*).

### 13.4 Fiscal doctrines

A nation picks a **fiscal doctrine** (a policy, changeable with political cost), which automates the discretionary budget the way the Taylor rule automates the policy rate. The player can override any year. Each doctrine has a different rule and different knock-on effects:

| Doctrine | Budget rule | Effects |
| --- | --- | --- |
| Sound money (austerity) | Structural primary balance ≥ 0; a debt brake cuts discretionary spending when d exceeds a target (default 60%) | Credibility +0.02 a year; the debt term of the bond yield starts at d = 110 instead of 90; but cuts spending in downturns, deepening them (pro-cyclical) |
| Keynesian (counter-cyclical) | Deficit = structural target (default 2% of GDP) + 0.5 × output gap; surpluses in booms | Stabilises output; credibility unchanged if booms really repay, −0.02 a year if the structural deficit drifts above 3% |
| Functional finance (MMT-style) | Spend to reach full employment (unemployment at its structural rate); the stop rule is inflation: discretionary spending is cut when inflation exceeds target + 1% | Needs the central bank to cap bond yields (yield curve control: it buys whatever keeps the 10-year yield at policy rate + 1%), so the central bank cannot be independent; works while real growth from the spending keeps r < g. The cost appears as inflation expectations and credibility (−0.05 a year while inflation is above target). With national currencies (Phase 3), also currency depreciation |
| Developmental state | Spending skews to state investment and state-directed credit to listed sectors (section 10.12) | Fast targeted growth; overcapacity and hidden bad loans; admin burden |

The doctrines are not labelled good or bad: each wins in some conditions (MMT-style spending works when there is idle capacity and stable expectations; sound money wins when credibility is low and yields are high). That is the agency test.

## 14. Energy transition

Approved 2026-12-13. Fossil decline is emergent from prices, generations and policy, not scripted.

- **Electrification of demand:** the EV fleet share (section 5.2) moves pop driving fuel to electricity at 0.6 MWh per barrel. A **heat pump share** per nation does the same for pops' heating fuel (1 bbl for 0.6 MWh), rising with electricity-to-fuel price ratios and subsidies. Industrial electrification comes through generations (hydrogen direct-reduction steel, electric cars and vehicles).
- **Stranded assets:** oil and gas fields, coal mines, refineries and fossil power plants whose use falls below 60% wear at double rate and write down on losses (section 10.1). Their owners' losses hit corporations, pension funds and banks holding them, and the states that host them (jobs, royalties). Carbon taxes speed this up.
- **Grid firming:** in each region, when wind and solar exceed 30% of electricity output, each further 10 points needs storage capacity equal to 5% of average daily demand in MWh (*guess*). Storage is a new **battery storage line** on the power plant (capital in batteries and components, κ ~4, *guess*) that earns by buying cheap and selling dear. A storage shortfall curtails renewables and makes the electricity price swing more (k doubles for that region). Gas peakers can firm instead.
- **Petrostates:** royalty revenue falls with oil demand and price. Their options are already in the sim: sovereign wealth funds, diversification through state investment, budget doctrine, and the Last Petrostate Gamble situation in the design doc.
- **Fusion age (later era):** a fusion line on the power plant, unlocked by the era's key tech, and helium-3 as a good with the space economy. Phase 1 needs only that power plant lines and goods are data-driven, so adding them is data, not code.

## 15. Informal economy, smuggling and gig work

Approved 2026-12-13, lighter weight.

- **Informal and gig work** are employment statuses (section 8.2). In the automation period, workers displaced from formal jobs go to gig work first where platform corporations operate (business services firms flagged as platforms), then informal work, then unemployment. Gig work pays wage × 0.8 with no benefits and little tax, so a rising gig share erodes the tax base and benefits coverage. Levers: platform worker classification (gig becomes formal: pay and tax rise, gig demand falls 30%, *guess*), portable benefits.
- **Smuggling:** when a sanction, export control or tariff above 50% blocks a flow, a share leaks through third countries. Leak share = 20% base (*guess*) + 10% per neutral neighbour of the target + up to 20% more where the enforcing nation's admin capacity is short, minus 15% with secondary sanctions. Leaked goods arrive at a 20–40% premium via the third country, which earns the margin (Russia via Central Asia, Turkey and the Gulf, as in 2022–25). SPEC-009 scales the leak share by price incentive (× min(1, price gap ÷ price ÷ 0.3)) and by export-control coalition coverage, and routes leaked oil on the shadow fleet.
- **Black markets:** under a binding price cap, part of supply is sold off-book at the uncapped price, untaxed (formula in 9.6, SPEC-023). This blunts caps and rewards admin capacity.

## 16. Supply chain resilience

Approved 2026-12-13. Resilience is a firm and national choice. It is **not** a global trade collapse mechanic: the collapse age (an era) abstracts world trade collapse separately and must not be duplicated here.

- **Input inventories:** establishments now hold input inventory as well as output. Each corporation sets an inventory policy per input from **just-in-time** (10 days) to **just-in-case** (60 days). Carrying cost = WACC × inventory value. Shortfalls draw inventory down before production stops, so JIT firms are cheaper in calm times and stop first in a disruption.
- **Disruption memory:** when a corporation suffers an input shortfall, its target for that input rises by 20 days, decaying back over 3 years (*guess*). The 2021–22 shortages reproduce this.
- **Sourcing risk:** corporations pick suppliers by delivered cost × (1 + a risk premium), where the premium rises with poor relations, past sanctions and chokepoint exposure on the route. Firms therefore diversify away from risky partners on their own. SPEC-009 section 15 adds per-corporation risk memory (jumps after a shock, fades over 5 years) and a dependency readout per strategic good.
- **National levers:** reshoring subsidies (producer subsidy for domestic establishments), friend-shoring (tariff preference for a bloc), local content rules, mandated strategic inventories for named inputs, and export controls. All show their costs in the budget and in consumer prices.

## 17. Inequality

Approved 2026-12-13 as a derived readout, not a new system.

- **Income Gini** and **wealth Gini** per nation are computed yearly from pop incomes and wealth (deposits, fund units, housing shares net of mortgages, capitalists' stakes), weighting each pop by size. Cheap: one sort of pops per nation a year.
- **Inequality matters through deprivation, not on its own.** Politics reads inequality only where people are falling behind: radicalism += 2 × max(0, Gini − 0.35) × (share of the nation's pops with unmet needs or falling real consumption) a month (*guess*). If people can afford their needs and their spending is rising, a high Gini has almost no direct effect. The relative-decline rule in section 7.5 already covers falling behind one's own occupation.
- Gini also shows on the census screen and feeds AI and ideology emergence later.

**IP and data** are minor: they live in corporations' intangible capital and licensing (section 6) and in the tech system. No separate economy for them.

## 18. Command authority (SPEC-010)

Resolved 2026-12-13. Every command (architecture rule 5 in `game/CLAUDE.md`) carries the issuing **slot**, and the sim validates it before applying it. An invalid command is rejected deterministically (same result on every client) and logged.

- **Slots map to nations.** Each player slot controls exactly one nation, set in the lobby. Hotjoin takes over an AI-run nation; when a player leaves, the AI resumes. Later, a slot can control a chartered corporation instead of a nation.
- **A slot commands only its own nation:** its states, establishments it owns through the state, budget, taxes, policies, central bank (where not independent), stockpiles and doctrines. Every command checks that its target belongs to the issuing slot's nation.
- **Anything that binds another nation is a proposal.** Trade deals, treaties, licensing, arms sales and bailouts of another nation go through the deal builder and apply only when the other side accepts.
- **Unilateral acts at your own border are allowed** where they are legal in the real world: tariffs, sanctions, export controls, investment screening and asset freezes. They affect foreigners, but they are issued for and applied at the issuing nation.
- **Spheres and subjects:** a sphere leader cannot command a member. It uses levers (finance, licensing, security guarantees) and deals. There is no shared control.
- **Corporation slots** (later) issue commands only for their own corporation and its establishments.
- **Debug commands** are exempt from checks and exist only in development builds; release builds reject them.
- **AI nations** issue commands through the same path and checks as players.

Data: `Command { Tick, SlotId, Kind, TargetId, Payload }`. Validation is a pure function of the current state and the command.

**Slots (SPEC-017, resolved 2026-12-14):** one slot per nation, **slot id = nation id**, each with a controller: AI or Human(player). The lobby assigns players; hotjoin and leaving flip the controller by a command (so it is in the log). Corporation slots take ids `nationCount + corporationId`. Debug uses slot −1, development builds only. A human slot can hand a domain (for example trade policy, SPEC-009 section 14) to the AI by a command setting a per-domain autopilot flag; the AI then runs that domain and respects the player's locked settings.

**Where AI decides (SPEC-017):** inside the tick, deterministically, on every client.

- Order within tick t: apply the log's human commands for t, then the **AI phase**, then the economy. The AI reads state as it stood at the end of t − 1.
- The AI produces `Command` values and passes each through the same `Validate` and `Apply` immediately. They are not stored: the sim keeps no queue, and the caller's log stays human-only (replays regenerate AI decisions).
- Zero delay from AI decision to application. Rules that delay an effect (trade policy from the next month start) store it as pending state on the target (for example a tariff with an effective tick), the same for human and AI commands.
- Stagger: each AI nation's monthly decisions run when `nationId % 30 == tick % 30` (SPEC-015); reactive checks (retaliation, sanctions) may run weekly.
- AI code follows sim rules: fixed point, no allocations in the tick. Budget about 2 ms a tick for the AI phase (*estimate*).
- Automatic rules (Taylor rule, fiscal doctrines, corporation decisions) are sim rules, not AI commands.

## 19. Suggested build order

Each step gets unit tests and must keep the determinism test green.

1. Static data compiler: goods, buildings, lines, generations, reference prices, batches (Appendices A–D) from data files.
2. Fixed-point maths helpers (ln, sqrt, pow, exp) with tests.
3. Establishments with capital, production and recipes, against fixed prices.
4. Markets: gap rule, clearing, allocation regimes, inventory; then benchmarks and basis; then markup pricing and contracts. Then the services layer (capacity, demand, provision, quality, outcomes).
5. Pops: needs, budget shares, durables, savings. Labour: matching, wages, layoffs.
6. Corporations, investment and funding; banks, endogenous money, bonds; equity index and confidence.
7. Housing, mortgages and holders; pensions; private credit; insurers; sovereign wealth funds; ratings; speculation.
8. State budget (taxes, programmes, debt, doctrines), administration, policies, stockpiles, central bank.
9. Energy transition pieces (heat pumps, storage line), smuggling, input inventories and sourcing risk, Gini.
10. Trade: graph and route tables, freight, flows, term contracts, wedge table (tariffs, sanctions, controls), finance and insurance wedges, balance of payments and lending pool, sea-lane security (`spec-009-trade.md`).

**Structural change test (approved 2026-12-14):** the start state should reproduce roughly real service shares of employment (US ~80%, EU ~75%, China ~half, India ~a third, *approximate*), and a long run with rising incomes should raise each nation's share. Mechanisms: budget shares (7.2), the Baumol effect (4.2), trade, and services inside manufacturing (5.1).

**Invariants to test:** money is conserved except where banks create or destroy it (loan and repayment) or the central bank buys bonds; every unit of a good produced is consumed, stored, written off or in transit; no market price leaves 0.2–5× reference; same seed and commands give the same state hash.

**Benchmarks to watch:** per-day cost of clearing (~2,000 markets), monthly corporation decisions staggered over 30 days, monthly pop updates staggered by state.

## 20. Readouts the UI will need (for data shape only)

GDP and growth, inflation and expectations, unemployment and employment status, wages by occupation, prices by region, equity index, house prices and ownership rate, credit confidence, bank capital ratio, debt by sector, bond yield and rating, budget with winners and losers per policy, admin capacity and burdens, trade flows. Store the history needed for sparklines (monthly, 10 years) outside the hot arrays.

## 21. Open and pending

| Item | Status | What to build now |
| --- | --- | --- |
| SPEC-012 trade scenario data: stopgap values in 11.1; replace with compiled real data | Rules resolved; data pending | Graph, freight and solver with test data from `spec-009-trade.md` |
| New service-building recipes (software studio, financial services office, telecoms operator), service outcome coefficients, provision shares, sclerosis rates | First guesses in this spec | Use as data; tune in playtests |
| Militancy and radicalism scales (0–100 assumed); ageing raising healthcare demand | Assumed / open | As assumed |
| Configurable states (provinces changing state over time) | Parked until the states module | Nothing yet; don't hard-code a fixed province-to-state map beyond the start data |
| Admin, friction and digital-government coefficients (5.6, 5.10); corruption and start values per nation | First guesses (*estimates*) | Use as data; tune so start coverage and friction match the stated values |
| Ideology condition signals (5.10) | Stored only | Politics phase reads them |

## Appendix A: reference prices (from SPEC-002)


These prices size the levels and let us check that every recipe makes sense. They are 2020s market prices scaled by about 1.4 for inflation to 2037. They are not the base prices of SPEC-004, which may differ, but SPEC-004 should start from them so the recipes stay consistent.

| Good | Unit | Reference price (2037 $) | Money units per unit |
| --- | --- | --- | --- |
| Grain | t | 300 | 0.300 |
| Livestock | t meat-eq | 4,200 | 4.20 |
| Cotton and fibres | t | 2,400 | 2.40 |
| Timber | m³ | 110 | 0.110 |
| Crude oil | bbl | 105 | 0.105 |
| Natural gas | MMBtu | 9 | 0.0090 |
| Coal | t | 160 | 0.160 |
| Uranium | kg U₃O₈ | 240 | 0.240 |
| Iron ore | t | 140 | 0.140 |
| Copper | t | 13,000 | 13.0 |
| Bauxite | t | 70 | 0.0700 |
| Rare earths | t REO | 7,000 | 7.00 |
| Lithium | t LCE | 20,000 | 20.0 |
| Potash and phosphate | t | 300 | 0.300 |
| Steel | t | 950 | 0.950 |
| Aluminium | t | 3,300 | 3.30 |
| Refined fuel | bbl | 140 | 0.140 |
| Chemicals | t | 1,400 | 1.40 |
| Plastics | t | 1,900 | 1.90 |
| Fertiliser | t | 550 | 0.550 |
| Cement | t | 160 | 0.160 |
| Lumber | m³ | 550 | 0.550 |
| Textiles | t | 10,000 | 10.0 |
| Glass | t | 1,000 | 1.00 |
| Batteries | MWh | 90,000 | 90.0 |
| Processed rare earths and magnets | t | 80,000 | 80.0 |
| Nuclear fuel | kg | 4,000 | 4.00 |
| Commodity semiconductors | wafer | 4,000 | 4.00 |
| Advanced chips | wafer | 40,000 | 40.0 |
| Electronic components | lot | 1,000 | 1.00 |
| Chip-making tools | lot | 1,000 | 1.00 |
| Industrial machinery | lot | 1,000 | 1.00 |
| Industrial robots | robot | 90,000 | 90.0 |
| Vehicles | vehicle | 150,000 | 150 |
| Aircraft | narrowbody-eq | 70,000,000 | 70,000 |
| Ships | 1,000 CGT | 2,500,000 | 2,500 |
| Staple food | t | 900 | 0.900 |
| Processed and premium food | t | 5,500 | 5.50 |
| Clothing | 1,000 garments | 11,000 | 11.0 |
| Furniture and household goods | t | 5,000 | 5.00 |
| Pharmaceuticals | lot | 1,000 | 1.00 |
| Consumer electronics | device | 350 | 0.350 |
| Cars | car | 40,000 | 40.0 |
| Small arms and munitions | t | 100,000 | 100 |
| Armoured vehicles | IFV-eq | 10,000,000 | 10,000 |
| Military aircraft and drones | fighter-eq | 120,000,000 | 120,000 |
| Guided missiles | missile-eq | 2,000,000 | 2,000 |
| Naval vessels | 1,000 t displ. | 300,000,000 | 300,000 |
| Retail and logistics services | lot | 1,000 | 1.00 |
| Business services | lot | 1,000 | 1.00 |
| Healthcare | lot | 1,000 | 1.00 |
| Education | lot | 1,000 | 1.00 |
| Leisure services | lot | 1,000 | 1.00 |
| Administration | lot | 1,000 | 1.00 |
| Housing | lot | 1,000 | 1.00 |
| Construction services | lot | 1,000 | 1.00 |
| Electricity (network) | MWh | 100 | 0.100 |
| Compute (network) | CU | 2,000 | 2.00 |

Heterogeneous goods (electronic components, industrial machinery, chip-making tools, pharmaceuticals, and all services) are counted in **lots** of $1,000 at reference price, because no physical unit fits them. Military goods are counted in platform equivalents, so a "fighter-equivalent" can stand for one 5th-generation fighter or several thousand cheap drones until warfare brings real designs.


## Appendix B: recipes and generations (from SPEC-002)

Per level per day at reference prices. Inputs do not change with automation; upkeep, electricity and compute do (section 5.3). In this appendix "firm" means establishment, and "levels" means capital measured in levels (section 2.3).

### B. Extraction

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Farm | 9,132 t grain | 731 t fertiliser; 274 bbl refined fuel; 36.5 t chemicals; 110 lot business services | 183 |
| Ranch | 652 t meat-eq livestock | 1,957 t grain; 65.2 bbl refined fuel; 13.0 lot pharmaceuticals; 110 lot business services | 196 |
| Plantation | 1,142 t cotton and fibres | 571 t fertiliser; 57.1 t chemicals; 342 bbl refined fuel; 110 lot business services | 571 |
| Logging camp | 24,907 m³ timber | 623 bbl refined fuel; 110 lot business services | 49.8 |
| Oil field | 26,093 bbl crude oil | 261 bbl refined fuel; 52.2 t steel; 7.83 t chemicals; 26.1 t cement; 110 lot business services | 261 |
| Gas field | 304,414 MMBtu natural gas | 60.9 t steel; 9.13 t chemicals; 110 lot business services | 609 |
| Coal mine | 17,123 t coal | 514 bbl refined fuel; 8.56 t chemicals; 34.2 t steel; 85.6 m³ timber; 110 lot business services | 342 |
| Uranium mine | 11,416 kg U₃O₈ uranium | 22.8 t chemicals; 571 bbl refined fuel; 110 lot business services | 571 |
| Metal mine (iron ore) | 19,569 t iron ore | 196 bbl refined fuel; 5.87 t chemicals; 110 lot business services | 196 |
| Metal mine (copper) | 211 t copper | 632 bbl refined fuel; 21.1 t chemicals; 21.1 t steel; 110 lot business services | 843 |
| Metal mine (bauxite) | 39,139 t bauxite | 391 bbl refined fuel; 110 lot business services | 196 |
| Rare earth mine | 391 t REO rare earths | 196 t chemicals; 783 bbl refined fuel; 110 lot business services | 1,174 |
| Lithium operation (brine) | 137 t LCE lithium | 82 t chemicals; 548 MMBtu natural gas; 137 bbl refined fuel; 110 lot business services | 274 |
| Lithium operation (hard rock) | 137 t LCE lithium | 192 t chemicals; 4,110 MMBtu natural gas; 411 bbl refined fuel; 110 lot business services | 1,096 |
| Potash and phosphate mine | 9,132 t potash and phosphate | 91.3 bbl refined fuel; 45.7 t chemicals; 4,566 MMBtu natural gas; 110 lot business services | 274 |

### B. Processing

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Steel mill (blast furnace) | 2,884 t steel | 4,614 t iron ore; 2,596 t coal; 2,884 MMBtu natural gas; 137 lot business services | 433 |
| Steel mill (direct reduction) | 2,884 t steel | 4,182 t iron ore; 28,839 MMBtu natural gas; 137 lot business services | 2,019 |
| Aluminium smelter | 830 t aluminium | 3,985 t bauxite; 14,944 MMBtu natural gas; 374 t chemicals; 137 lot business services | 12,038 |
| Refinery | 19,569 bbl refined fuel | 19,569 bbl crude oil; 4,892 MMBtu natural gas; 137 lot business services | 78.3 |
| Chemical plant | 1,957 t chemicals | 7,828 bbl refined fuel; 58,708 MMBtu natural gas; 137 lot business services | 1,957 |
| Plastics plant | 1,442 t plastics | 1,485 t chemicals; 137 lot business services | 1,154 |
| Fertiliser plant | 4,981 t fertiliser | 49,813 MMBtu natural gas; 2,989 t potash and phosphate; 249 t chemicals; 137 lot business services | 747 |
| Cement works | 17,123 t cement | 1,884 t coal; 171 bbl refined fuel; 137 lot business services | 1,884 |
| Sawmill | 4,981 m³ lumber | 9,963 m³ timber; 49.8 bbl refined fuel; 137 lot business services | 399 |
| Textile mill | 274 t textiles | 151 t cotton and fibres; 164 t plastics; 54.8 t chemicals; 5,479 MMBtu natural gas; 137 lot business services | 1,644 |
| Glassworks | 2,740 t glass | 19,178 MMBtu natural gas; 548 t chemicals; 137 lot business services | 685 |
| Battery plant | 30.4 MWh batteries | 19.8 t LCE lithium; 24.4 t copper; 18.3 t aluminium; 36.5 t chemicals; 9.13 t plastics; 9.13 t steel; 60.9 lot electronic components; 137 lot business services | 1,218 |
| Magnet and rare earth refinery | 34.2 t processed rare earths and magnets | 61.6 t REO rare earths; 22.3 t steel; 103 t chemicals; 685 MMBtu natural gas; 137 lot business services | 856 |
| Nuclear fuel plant | 685 kg nuclear fuel | 7,466 kg U₃O₈ uranium; 3.42 t chemicals; 1.37 t steel; 137 lot business services | 240 |

### B. Advanced

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Commodity chip fab | 685 wafer commodity semiconductors | 137 t chemicals; 219 lot business services | 548 |
| Advanced fab | 68.5 wafer advanced chips | 34.2 t chemicals; 219 lot business services | 274 |
| Chip tool works | 2,740 lot chip-making tools | 411 lot electronic components; 5.48 wafer advanced chips; 27.4 wafer commodity semiconductors; 137 t glass; 1.37 t processed rare earths and magnets; 137 lot industrial machinery; 13.7 t aluminium; 27.4 t steel; 27.4 t chemicals; 219 lot business services | 822 |
| Electronics plant (components) | 2,740 lot electronic components | 164 wafer commodity semiconductors; 16.4 t copper; 82.2 t plastics; 82.2 t glass; 54.8 t chemicals; 13.7 t aluminium; 1.37 t processed rare earths and magnets; 219 lot business services | 822 |
| Electronics plant (consumer electronics) | 7,828 device consumer electronics | 939 lot electronic components; 11.7 wafer advanced chips; 31.3 wafer commodity semiconductors; 0.157 MWh batteries; 2.35 t plastics; 1.57 t glass; 0.783 t aluminium; 219 lot business services | 78.3 |
| Machinery works | 2,740 lot industrial machinery | 201 t steel; 9.13 t aluminium; 5.48 t copper; 457 lot electronic components; 27.4 wafer commodity semiconductors; 5.48 t plastics; 219 lot business services | 548 |
| Robotics plant | 30.4 robot industrial robots | 12.2 t steel; 9.13 t aluminium; 1.52 t copper; 365 lot electronic components; 0.913 wafer advanced chips; 15.2 wafer commodity semiconductors; 0.304 t processed rare earths and magnets; 91.3 lot industrial machinery; 1.52 t plastics; 0.0609 MWh batteries; 219 lot business services | 152 |
| Vehicle plant (cars) | 68.5 car cars | 61.6 t steel; 13.7 t aluminium; 2.74 t copper; 13.7 t plastics; 2.74 t glass; 1.37 t textiles; 2.40 MWh batteries; 205 lot electronic components; 27.4 wafer commodity semiconductors; 0.685 wafer advanced chips; 0.0685 t processed rare earths and magnets; 3.42 t chemicals; 219 lot business services | 171 |
| Vehicle plant (vehicles) | 18.3 vehicle vehicles | 110 t steel; 11.0 t aluminium; 1.83 t copper; 9.13 t plastics; 1.83 t glass; 0.365 t textiles; 1.46 MWh batteries; 146 lot electronic components; 18.3 wafer commodity semiconductors; 0.365 wafer advanced chips; 137 lot industrial machinery; 1.83 t chemicals; 219 lot business services | 110 |
| Aerospace and shipyard (aircraft) | 0.0391 narrowbody-eq aircraft | 0.978 t aluminium; 0.157 t steel; 0.391 t chemicals; 861 lot industrial machinery; 313 lot electronic components; 0.783 wafer advanced chips; 3.91 wafer commodity semiconductors; 0.0783 t textiles; 0.0078 MWh batteries; 219 lot business services | 11.7 |
| Aerospace and shipyard (ships) | 1.10 1,000 CGT ships | 658 t steel; 658 lot industrial machinery; 164 lot electronic components; 8.77 t copper; 5.48 t aluminium; 11.0 t plastics; 8.77 t chemicals; 329 MMBtu natural gas; 219 lot business services | 164 |

### B. Consumer

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Food processor (staples) | 3,044 t staple food | 3,957 t grain; 30.4 t plastics; 60.9 bbl refined fuel; 3,044 MMBtu natural gas; 219 lot business services | 304 |
| Food processor (processed) | 498 t processed and premium food | 249 t meat-eq livestock; 299 t grain; 99.6 t staple food; 24.9 t plastics; 9.96 t glass; 4.98 t chemicals; 1,993 MMBtu natural gas; 24.9 bbl refined fuel; 219 lot business services | 299 |
| Garment factory | 249 1,000 garments clothing | 112 t textiles; 2.49 t plastics; 219 lot business services | 125 |
| Household goods factory | 548 t furniture and household goods | 438 m³ lumber; 110 t steel; 137 t plastics; 27.4 t textiles; 27.4 t glass; 16.4 t aluminium; 274 lot electronic components; 5.48 t copper; 27.4 t chemicals; 219 lot business services | 548 |
| Pharma plant | 2,740 lot pharmaceuticals | 137 t chemicals; 27.4 t plastics; 13.7 t glass; 27.4 t grain; 1,370 MMBtu natural gas; 219 lot business services | 411 |

### B. Defence

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Arms plant (munitions) | 27.4 t small arms and munitions | 16.4 t steel; 2.19 t copper; 164 t chemicals; 0.548 t aluminium; 137 lot electronic components; 1.37 t plastics; 219 lot business services | 219 |
| Arms plant (missiles) | 1.37 missile-eq guided missiles | 411 lot electronic components; 2.74 wafer advanced chips; 13.7 wafer commodity semiconductors; 0.411 t aluminium; 0.411 t steel; 27.4 t chemicals; 0.0068 t processed rare earths and magnets; 137 lot industrial machinery; 0.0068 MWh batteries; 0.137 t plastics; 219 lot business services | 27.4 |
| Armour works | 0.274 IFV-eq armoured vehicles | 16.4 t steel; 0.548 t aluminium; 493 lot industrial machinery; 329 lot electronic components; 0.548 wafer advanced chips; 5.48 wafer commodity semiconductors; 0.0055 t processed rare earths and magnets; 0.274 t plastics; 0.137 t textiles; 0.137 t glass; 0.0137 MWh batteries; 219 lot business services | 16.4 |
| Military aerospace and naval yard (aircraft and drones) | 0.0228 fighter-eq military aircraft and drones | 0.183 t aluminium; 0.0685 t steel; 0.685 t chemicals; 799 lot industrial machinery; 685 lot electronic components; 1.14 wafer advanced chips; 4.57 wafer commodity semiconductors; 0.0023 t processed rare earths and magnets; 0.0023 MWh batteries; 219 lot business services | 18.3 |
| Military aerospace and naval yard (naval vessels) | 0.0091 1,000 t displ. naval vessels | 4.11 t steel; 0.183 t aluminium; 0.137 t copper; 639 lot industrial machinery; 731 lot electronic components; 0.913 wafer advanced chips; 4.57 wafer commodity semiconductors; 0.0913 t plastics; 0.183 t chemicals; 0.0183 t glass; 9.13 MMBtu natural gas; 219 lot business services | 18.3 |

### B. Energy and compute

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Power plant (coal) | 27,397 MWh electricity (network) | 10,959 t coal; 82.2 lot business services | 1,918 |
| Power plant (gas) | 27,397 MWh electricity (network) | 186,301 MMBtu natural gas; 82.2 lot business services | 548 |
| Power plant (nuclear) | 27,397 MWh electricity (network) | 76.7 kg nuclear fuel; 82.2 lot business services | 1,370 |
| Power plant (hydro) | 27,397 MWh electricity (network) | 137 lot industrial machinery; 342 t cement; 82.2 lot business services | 274 |
| Power plant (wind) | 27,397 MWh electricity (network) | 242 t steel; 201 lot industrial machinery; 3.53 t copper; 0.359 t processed rare earths and magnets; 28.8 t chemicals; 180 t cement; 82.2 lot business services | 274 |
| Power plant (solar) | 27,397 MWh electricity (network) | 158 t glass; 28.8 t aluminium; 99.5 t steel; 4.85 t copper; 126 lot electronic components; 23.6 wafer commodity semiconductors; 0.912 MWh batteries; 82.2 lot business services | 274 |
| Data centre | 1,370 CU compute (network) | 27.4 wafer advanced chips; 27.4 wafer commodity semiconductors; 205 lot electronic components; 82.2 lot business services | 1,644 |

### B. Services and government

| Building (line) | Output per level per day | Inputs per level per day | Electricity (MWh/day at 0%) |
| --- | --- | --- | --- |
| Retail and logistics hub | 2,740 lot retail and logistics services | 1,644 bbl refined fuel; 1.10 vehicle vehicles; 27.4 t plastics; 164 lot business services | 411 |
| Business services office | 2,740 lot business services | 137 device consumer electronics; 27.4 lot electronic components | 137 |
| Hospital and care home | 2,740 lot healthcare | 411 lot pharmaceuticals; 54.8 lot electronic components; 27.4 t plastics; 5.48 t textiles; 13.7 t processed and premium food; 137 lot business services | 219 |
| School and university | 2,740 lot education | 137 device consumer electronics; 13.7 t furniture and household goods; 8.22 t processed and premium food; 82.2 lot business services | 137 |
| Hospitality and leisure venue | 2,740 lot leisure services | 110 t processed and premium food; 82.2 t staple food; 274 bbl refined fuel; 13.7 t furniture and household goods; 2.74 t textiles; 110 lot business services | 274 |
| Government office | 2,740 lot administration | 137 lot business services; 82.2 device consumer electronics; 5.48 t furniture and household goods | 137 |
| Residential housing | 2,740 lot housing | 685 t cement; 110 m³ lumber; 54.8 t steel; 27.4 t glass; 27.4 t plastics; 1.37 t copper; 13.7 t furniture and household goods; 13.7 t chemicals; 137 lot business services | 137 |
| Construction company | 2,740 lot construction services | 411 bbl refined fuel; 0.548 vehicle vehicles; 137 lot business services | 27.4 |


### B. Generations


| Building (line) | Generation | Unlock | Changes from the base recipe | Automation ceiling |
| --- | --- | --- | --- | --- |
| Steel mill (both lines) | 1: Legacy integrated | Known | Ore, coal and gas ×1.15; staff ×1.3 | 50% |
| Steel mill (both lines) | 2: Modern (base) | Known | Base recipe | 85% |
| Steel mill (direct reduction) | 3: Hydrogen direct reduction | Tech, pilots in 2037 (Sweden) | No gas; electricity 3.5 MWh per t (hydrogen by electrolysis, ~55 kg H₂ per t) | 100% |
| Commodity chip fab | 1: 200 mm legacy | Known | Output ×0.8; chip-tool upkeep ×0.7 | 70% |
| Commodity chip fab | 2: 300 mm mature (base) | Known | Base recipe | 95% |
| Advanced fab | 1: DUV multi-patterning (7–5 nm) | Known | Output ×0.6; electricity ×1.3; chip-tool upkeep ×1.3; staff ×1.3 | 85% |
| Advanced fab | 2: EUV (3–2 nm, base) | Tech; EUV tools under export control | Base recipe | 95% |
| Advanced fab | 3: High-NA EUV and stacked transistors | Tech | Output ×1.5; electricity ×1.1; chip-tool upkeep ×1.2 | 100% |
| Power plant (coal) | 1: Subcritical | Known | Coal ×1.2 (~30% efficiency) | 60% |
| Power plant (coal) | 2: Ultra-supercritical (base) | Known | Base recipe | 85% |
| Power plant (gas) | 1: Open cycle | Known | Gas ×1.5 (~10,000 Btu/kWh) | 70% |
| Power plant (gas) | 2: Combined cycle (base) | Known | Base recipe | 90% |
| Power plant (nuclear) | 1: Large light-water reactor (base) | Known | Base recipe | 80% |
| Power plant (nuclear) | 2: Gen III+ and small modular reactors | Tech, early units in 2037 | Upkeep ×0.85; fuel ×0.95; staff ×0.7 | 90% |
| Power plant (solar) | 1: Crystalline silicon (base) | Known | Base recipe | 95% |
| Power plant (solar) | 2: Perovskite tandem | Tech | Panel and inverter inputs ×0.75 | 95% |
| Power plant (wind) | 1: Onshore (base) | Known | Base recipe | 90% |
| Power plant (wind) | 2: Large offshore and floating | Tech | Inputs ×0.9; doubles the state's usable wind potential on coasts | 90% |
| Vehicle plant (cars) | 1: Combustion | Known | No batteries; machinery +1.5 lots (engines); copper ×0.4; rare-earth magnets 0 | 85% |
| Vehicle plant (cars) | 2: Electric (base, at 100% electric) | Known | Batteries 0.07 MWh; otherwise base | 95% |
| Vehicle plant (cars) | 3: Autonomous electric | Tech | Advanced chips ×5; compute draw ×3; output value ×1.2 | 100% |
| Vehicle plant (vehicles) | 1: Diesel | Known | No batteries; machinery ×1.2 | 85% |
| Vehicle plant (vehicles) | 2: Electric and hybrid (base) | Known | Base recipe | 95% |

Output multipliers above 1 mean the level makes more wafer-equivalents or vehicle-equivalents of the same good, which counts better chips and cars in value terms.

**Starting generations in 2037** (share of levels; scenario data, first guesses):

| Building | United States | Europe | China | Russia |
| --- | --- | --- | --- | --- |
| Steel mill | Gen 2 | Gen 2, small gen 3 pilots | Gen 2, 25% gen 1 | 50% gen 1, 50% gen 2 |
| Commodity chip fab | 50% gen 1, 50% gen 2 | 50% gen 1, 50% gen 2 | Gen 2 | Gen 1 |
| Advanced fab | Gen 2, enlarged by evacuated Taiwanese engineers | Gen 2 (small) | Gen 1 only | None |
| Power plant (coal) | Gen 2 | Gen 2 | 30% gen 1, 70% gen 2 | 70% gen 1, 30% gen 2 |
| Power plant (gas) | Gen 2, 20% gen 1 | Gen 2 | Gen 2 | 40% gen 1, 60% gen 2 |
| Power plant (nuclear) | Gen 1, early gen 2 | Gen 1 | 70% gen 1, 30% gen 2 | 70% gen 1, 30% gen 2 |
| Vehicle plant (cars) | 60% gen 1, 40% gen 2 | 30% gen 1, 70% gen 2 | 20% gen 1, 75% gen 2, 5% gen 3 | 80% gen 1, 20% gen 2 |

## Appendix C: staffing, automation and base automation 2037 (from SPEC-002)

Machinery is in $1,000 lots. Robots are installed robot systems ($90,000 each); the figure is the 100% value, scaled by max(0, 2a − 1).

| Building (line) | Path | Staff per level at 0% | at 100% | Mix at 0% | Mix at 100% | Machinery upkeep (lots/day, 0% → 100%) | Robots at 100% (per day) | Base automation 2037: US / EU / China / Russia |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Farm | physical | 250,000 | 1,000 | F96 S2 P2 | F55 S20 T15 P10 | 27 → 329 | 0.91 | 75% / 60% / 24% / 50% |
| Ranch | physical | 150,000 | 1,500 | F95 S3 P2 | F50 S20 T15 P15 | 55 → 219 | 0.61 | 74% / 57% / 13% / 44% |
| Plantation | physical | 200,000 | 1,000 | F96 S2 P2 | F55 S20 T15 P10 | 27 → 329 | 0.91 | 79% / 64% / 26% / 53% |
| Logging camp | physical | 60,000 | 300 | F80 L15 S5 | F40 S35 T15 P10 | 82 → 411 | 0.61 | 64% / 49% / 11% / 38% |
| Oil field | physical | 5,000 | 100 | L60 S30 P5 T5 | L5 S45 T35 P15 | 219 → 411 | 0.61 | 72% / 63% / 41% / 52% |
| Gas field | physical | 3,000 | 80 | L60 S30 P5 T5 | L5 S45 T35 P15 | 274 → 438 | 0.61 | 69% / 59% / 35% / 47% |
| Coal mine | physical | 40,000 | 150 | L80 S15 P3 T2 | L5 S50 T35 P10 | 110 → 384 | 0.91 | 75% / 69% / 54% / 61% |
| Uranium mine | physical | 4,000 | 150 | L60 S30 P5 T5 | L5 S45 T35 P15 | 164 → 384 | 0.61 | 58% / 47% / 21% / 33% |
| Metal mine (iron ore) | physical | 15,000 | 100 | L60 S30 P5 T5 | L5 S45 T35 P15 | 164 → 411 | 0.91 | 78% / 71% / 54% / 62% |
| Metal mine (copper) | physical | 30,000 | 300 | L60 S30 P5 T5 | L5 S45 T35 P15 | 219 → 438 | 0.91 | 65% / 57% / 39% / 48% |
| Metal mine (bauxite) | physical | 10,000 | 80 | L60 S30 P5 T5 | L5 S45 T35 P15 | 137 → 384 | 0.61 | 67% / 59% / 42% / 50% |
| Rare earth mine | physical | 15,000 | 200 | L60 S30 P5 T5 | L5 S45 T35 P15 | 164 → 411 | 0.61 | 53% / 45% / 25% / 35% |
| Lithium operation (brine) | physical | 5,000 | 200 | L60 S30 P5 T5 | L5 S45 T35 P15 | 219 → 411 | 0.61 | 53% / 42% / 16% / 28% |
| Lithium operation (hard rock) | physical | 10,000 | 300 | L60 S30 P5 T5 | L5 S45 T35 P15 | 274 → 493 | 0.91 | 60% / 50% / 30% / 30% |
| Potash and phosphate mine | physical | 15,000 | 100 | L60 S30 P5 T5 | L5 S45 T35 P15 | 137 → 384 | 0.61 | 72% / 65% / 48% / 56% |
| Steel mill (blast furnace) | physical | 15,000 | 150 | L55 S35 P6 T4 | L5 S40 T40 P15 | 137 → 329 | 0.91 | 61% / 55% / 44% / 38% |
| Steel mill (direct reduction) | physical | 15,000 | 150 | L55 S35 P6 T4 | L5 S40 T40 P15 | 137 → 329 | 0.91 | 61% / 55% / 44% / 38% |
| Aluminium smelter | physical | 8,000 | 150 | L45 S40 P8 T7 | L5 S40 T40 P15 | 82 → 219 | 0.61 | 61% / 54% / 41% / 35% |
| Refinery | physical | 1,500 | 20 | L30 S50 P10 T10 | S40 T45 P15 | 110 → 219 | 0.30 | 71% / 64% / 52% / 47% |
| Chemical plant | physical | 6,000 | 80 | L35 S40 P15 T10 | S35 T45 P20 | 110 → 247 | 0.61 | 69% / 63% / 51% / 45% |
| Plastics plant | physical | 5,000 | 80 | L50 S35 P8 T7 | L5 S40 T40 P15 | 82 → 192 | 0.91 | 51% / 44% / 32% / 26% |
| Fertiliser plant | physical | 4,000 | 60 | L50 S35 P8 T7 | L5 S40 T40 P15 | 110 → 247 | 0.61 | 62% / 55% / 43% / 37% |
| Cement works | physical | 6,000 | 60 | L50 S35 P8 T7 | L5 S40 T40 P15 | 137 → 274 | 0.61 | 41% / 35% / 24% / 18% |
| Sawmill | physical | 12,000 | 100 | L70 S25 P5 | L10 S45 T30 P15 | 82 → 219 | 0.91 | 37% / 31% / 21% / 15% |
| Textile mill | physical | 100,000 | 500 | L70 S20 V2 P5 T3 | L10 S40 T35 P15 | 82 → 219 | 1.22 | 66% / 62% / 49% / 43% |
| Glassworks | physical | 8,000 | 80 | L50 S35 P8 T7 | L5 S40 T40 P15 | 110 → 247 | 0.91 | 36% / 30% / 19% / 14% |
| Battery plant | physical | 20,000 | 150 | L50 S30 P10 T10 | L5 S35 T45 P15 | 110 → 274 | 1.52 | 47% / 41% / 50%* / 22% |
| Magnet and rare earth refinery | physical | 6,000 | 150 | L40 S35 P10 T15 | S35 T45 P20 | 137 → 329 | 0.91 | 38% / 30% / 16% / 9% |
| Nuclear fuel plant | physical | 3,000 | 100 | L5 S40 P20 T35 | S25 T55 P20 | 219 → 411 | 0.61 | 32% / 24% / 9% / 35%* |
| Commodity chip fab | cognitive | 8,000 | 200 | L10 S35 P20 T35 | S15 T60 P25 | 411 → 822 (chip tools) | 0.61 | 45% / 38% / 27% / 13% |
| Advanced fab | cognitive | 3,000 | 150 | L5 S30 P20 T45 | S10 T65 P25 | 685 → 1096 (chip tools) | 0.61 | 40% / 31% / 17% / 0% |
| Chip tool works | physical | 6,000 | 300 | L5 S35 P25 T35 | S20 T55 P25 | 110 → 274 | 0.91 | 49% / 39% / 25% / 8% |
| Electronics plant (components) | physical | 40,000 | 300 | L60 S25 P8 T7 | L5 S30 T45 P20 | 110 → 274 | 1.83 | 57% / 51% / 42% / 32% |
| Electronics plant (consumer electronics) | physical | 30,000 | 200 | L60 S25 P8 T7 | L5 S30 T45 P20 | 110 → 274 | 1.83 | 50% / 44% / 45%* / 26% |
| Machinery works | physical | 25,000 | 300 | L25 S55 P12 T8 | L2 S35 T43 P20 | 82 → 219 | 1.22 | 44% / 38% / 29% / 17% |
| Robotics plant | physical | 10,000 | 200 | L15 S45 P20 T20 | S25 T50 P25 | 82 → 219 | 1.52 | 44% / 36% / 26% / 13% |
| Vehicle plant (cars) | physical | 25,000 | 300 | L45 S40 P10 T5 | L5 S35 T40 P20 | 110 → 274 | 1.83 | 48% / 41% / 32% / 21% |
| Vehicle plant (vehicles) | physical | 25,000 | 300 | L45 S40 P10 T5 | L5 S35 T40 P20 | 110 → 274 | 1.83 | 44% / 38% / 29% / 17% |
| Aerospace and shipyard (aircraft) | physical | 15,000 | 600 | L15 S50 P20 T15 | S35 T40 P25 | 82 → 219 | 0.91 | 56% / 47% / 34% / 18% |
| Aerospace and shipyard (ships) | physical | 25,000 | 400 | L50 S40 P6 T4 | L5 S45 T35 P15 | 82 → 219 | 0.91 | 30%* / 37% / 45%* / 15% |
| Food processor (staples) | physical | 30,000 | 200 | L70 S20 V3 P5 T2 | L10 S40 T30 P20 | 82 → 219 | 1.22 | 60% / 55% / 42% / 36% |
| Food processor (processed) | physical | 30,000 | 200 | L70 S20 V3 P5 T2 | L10 S40 T30 P20 | 82 → 219 | 1.22 | 46% / 42% / 28% / 22% |
| Garment factory | physical | 150,000 | 1,000 | L85 S10 P3 T2 | L20 S40 T25 P15 | 55 → 164 | 1.52 | 46% / 42% / 28% / 22% |
| Household goods factory | physical | 50,000 | 400 | L65 S25 P6 T4 | L10 S40 T30 P20 | 82 → 219 | 1.52 | 50% / 45% / 31% / 25% |
| Pharma plant | cognitive | 12,000 | 300 | L25 S30 P30 T15 | L2 S20 T48 P30 | 110 → 274 | 0.30 | 51% / 44% / 33% / 19% |
| Arms plant (munitions) | physical | 20,000 | 300 | L60 S30 P6 T4 | L5 S45 T30 P20 | 82 → 219 | 1.22 | 38% / 30% / 19% / 25%* |
| Arms plant (missiles) | physical | 10,000 | 300 | L20 S40 P20 T20 | S30 T45 P25 | 82 → 219 | 1.22 | 40% / 29% / 17% / 10% |
| Armour works | physical | 15,000 | 400 | L35 S45 P12 T8 | L5 S40 T35 P20 | 82 → 219 | 1.22 | 44% / 35% / 22% / 15% |
| Military aerospace and naval yard (aircraft and drones) | physical | 25,000 | 1,000 | L10 S45 P25 T20 | S30 T45 P25 | 82 → 219 | 0.91 | 72% / 60% / 47% / 39% |
| Military aerospace and naval yard (naval vessels) | physical | 25,000 | 600 | L45 S40 P10 T5 | L5 S45 T30 P20 | 82 → 219 | 0.91 | 43% / 34% / 22% / 15% |
| Power plant (coal) | physical | 3,000 | 100 | L30 S50 T10 P10 | S35 T50 P15 | 164 → 329 | 0.30 | 47% / 39% / 24% / 16% |
| Power plant (gas) | physical | 1,500 | 50 | L30 S50 T10 P10 | S35 T50 P15 | 137 → 274 | 0.30 | 59% / 51% / 36% / 28% |
| Power plant (nuclear) | physical | 3,000 | 200 | L30 S50 T10 P10 | S35 T50 P15 | 685 → 959 | 0.30 | 37% / 26% / 30%* / 30%* |
| Power plant (hydro) | physical | 800 | 30 | L30 S50 T10 P10 | S35 T50 P15 | 685 → 822 | 0.30 | 51% / 42% / 27% / 19% |
| Power plant (wind) | physical | 1,500 | 50 | L30 S50 T10 P10 | S35 T50 P15 | 55 → 137 | 0.30 | 47% / 39% / 24% / 16% |
| Power plant (solar) | physical | 1,500 | 30 | L30 S50 T10 P10 | S35 T50 P15 | 55 → 137 | 0.30 | 46% / 38% / 25% / 19% |
| Data centre | physical | 1,000 | 30 | S50 T40 P10 | S30 T55 P15 | 55 → 137 | 0.61 | 54% / 46% / 34% / 20% |
| Retail and logistics hub | cognitive | 30,000 | 500 | V75 L20 P3 S2 | V30 S20 T25 P25 | 82 → 164 | 0.91 | 39% / 32% / 10% / 10% |
| Business services office | cognitive | 25,000 | 300 | P60 V30 S5 T5 | P40 T40 V10 S10 | 27 → 82 | 0.00 | 36% / 30% / 9% / 9% |
| Hospital and care home | cognitive | 20,000 | 1,500 | V55 P40 T5 | V40 P35 T25 | 82 → 192 | 0.30 | 43% / 32% / 0% / 0% |
| School and university | cognitive | 25,000 | 2,000 | P80 V20 | P60 T15 V25 | 27 → 82 | 0.00 | 50% / 39% / 3% / 3% |
| Hospitality and leisure venue | physical | 40,000 | 1,500 | V90 P5 S5 | V60 T15 P15 S10 | 55 → 137 | 0.91 | 45% / 37% / 9% / 9% |
| Government office | cognitive | 30,000 | 1,000 | O80 V15 P5 | O55 T20 P15 V10 | 27 → 82 | 0.00 | 39% / 30% / 3% / 3% |
| Residential housing | physical | 5,000 | 200 | S50 L30 V15 P5 | S40 T20 V20 P20 | 55 → 137 | 0.30 | 61% / 52% / 24% / 24% |
| Construction company | physical | 40,000 | 500 | L60 S35 P3 T2 | L10 S50 T25 P15 | 110 → 274 | 0.91 | 47% / 41% / 20% / 20% |


## Appendix D: price batches (from SPEC-004)


| Good | Class | Daily rate | Price stored per | Reference batch price (money units) |
| --- | --- | --- | --- | --- |
| Grain | Raw | 2% | 100 t | 30 |
| Livestock | Raw | 2% | 10 t meat-eq | 42 |
| Cotton and fibres | Raw | 2% | 10 t | 24 |
| Timber | Raw | 2% | 100 m³ | 11 |
| Crude oil | Raw | 2% | 100 bbl | 10.5 |
| Natural gas | Raw | 2% | 10,000 MMBtu | 90 |
| Coal | Raw | 2% | 100 t | 16 |
| Uranium | Raw | 2% | 100 kg U₃O₈ | 24 |
| Iron ore | Raw | 2% | 100 t | 14 |
| Copper | Raw | 2% | 1 t | 13 |
| Bauxite | Raw | 2% | 1,000 t | 70 |
| Rare earths | Raw | 2% | 10 t REO | 70 |
| Lithium | Raw | 2% | 1 t LCE | 20 |
| Potash and phosphate | Raw | 2% | 100 t | 30 |
| Steel | Intermediate | 1% | 100 t | 95 |
| Aluminium | Intermediate | 1% | 10 t | 33 |
| Refined fuel | Intermediate | 1% | 100 bbl | 14 |
| Chemicals | Intermediate | 1% | 10 t | 14 |
| Plastics | Intermediate | 1% | 10 t | 19 |
| Fertiliser | Intermediate | 1% | 100 t | 55 |
| Cement | Intermediate | 1% | 100 t | 16 |
| Lumber | Intermediate | 1% | 100 m³ | 55 |
| Textiles | Intermediate | 1% | 1 t | 10 |
| Glass | Intermediate | 1% | 10 t | 10 |
| Batteries | Intermediate | 1% | 1 MWh | 90 |
| Processed rare earths and magnets | Intermediate | 1% | 1 t | 80 |
| Nuclear fuel | Intermediate | 1% | 10 kg | 40 |
| Commodity semiconductors | Advanced | 1% | 10 wafer | 40 |
| Advanced chips | Advanced | 1% | 1 wafer | 40 |
| Electronic components | Advanced | 1% | 10 lot | 10 |
| Industrial machinery | Advanced | 1% | 10 lot | 10 |
| Industrial robots | Advanced | 1% | 1 robot | 90 |
| Vehicles | Advanced | 1% | 1 vehicle | 150 |
| Aircraft | Advanced | 1% | 1 narrowbody-eq | 7e+04 |
| Ships | Advanced | 1% | 1 1,000 CGT | 2,500 |
| Chip-making tools | Advanced | 1% | 10 lot | 10 |
| Staple food | Consumer | 0.5% | 100 t | 90 |
| Processed and premium food | Consumer | 0.5% | 10 t | 55 |
| Clothing | Consumer | 0.5% | 1 1,000 garments | 11 |
| Furniture and household goods | Consumer | 0.5% | 10 t | 50 |
| Pharmaceuticals | Consumer | 0.5% | 10 lot | 10 |
| Consumer electronics | Consumer | 0.5% | 100 device | 35 |
| Cars | Consumer | 0.5% | 1 car | 40 |
| Small arms and munitions | Military | 0.5% | 1 t | 100 |
| Armoured vehicles | Military | 0.5% | 1 IFV-eq | 1e+04 |
| Military aircraft and drones | Military | 0.5% | 1 fighter-eq | 1.2e+05 |
| Guided missiles | Military | 0.5% | 1 missile-eq | 2,000 |
| Naval vessels | Military | 0.5% | 1 1,000 t displ. | 3e+05 |
| Retail and logistics services | Service | 0.5% | 10 lot | 10 |
| Business services | Service | 0.5% | 10 lot | 10 |
| Healthcare | Service | 0.5% | 10 lot | 10 |
| Education | Service | 0.5% | 10 lot | 10 |
| Leisure services | Service | 0.5% | 10 lot | 10 |
| Administration | Service | 0.5% | 10 lot | 10 |
| Housing | Service | 0.25% | 10 lot | 10 |
| Electricity (network) | Network | 5% | 100 MWh | 10 |
| Compute (network) | Network | 2% | 10 CU | 20 |


## Appendix E: needs basket (from SPEC-003)

| Good | Per person per year | Per 1,000 people per day | Cost per person per year (2037 $) |
| --- | --- | --- | --- |
| Staple food | 0.2 t | 0.5479 t | 180 |
| Clothing | 0.008 1,000 garments | 0.02192 1,000 garments | 88 |
| Refined fuel | 0.5 bbl | 1.37 bbl | 70 |
| Electricity | 0.5 MWh | 1.37 MWh | 50 |
| Healthcare | 0.3 lot | 0.8219 lot | 300 |
| Education | 0.25 lot | 0.6849 lot | 250 |
| Housing | 0.4 lot | 1.096 lot | 400 |
| Retail and logistics margin (35% of goods) | | 0.3241 lots | 118 |
| **Total** | | | **1,456** |

Anchors: ~$400 a year of housing, roughly rent for basic shelter in a lower-middle-income country in 2037 dollars; ~200 kg a year of staples covers most calories with the rest from processed food; basic household electricity of ~500 kWh a year (lighting, a fridge share, a fan or heater); ~0.5 barrels of fuel for cooking, heating and transport; and minimum health and schooling spending in low-income countries of a few hundred dollars per head.


## Appendix F: source files

Reasoning, anchors and guesses lists: `spec-002-buildings.md`, `spec-003-pop-needs.md`, `spec-004-price-rule.md`, `spec-005-labour.md`, `spec-006-capital.md`, `spec-007-firms.md`, `spec-009-trade.md`, `spec-011-state-and-transition.md`, and the decisions in `resolutions-log.md`. This file wins where they differ.

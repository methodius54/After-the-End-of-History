# SPEC-009: Market regions and trade (Phase 1)

Resolved 2026-12-13. Direction approved as item 10 of the modernisation review; the 17 items of the trade proposals review were approved the same day, and item 18 (sea-lane guarantors) was added from the user's review note. Proposal doc with the reasoning and real-world grounding for every item: https://claude.ai/artifact/95j8Qz5UPWPkHt7hQmcNTd

Numbers marked *guess* are starting values for playtests. Real-world figures quoted as anchors are approximate and still to be verified against sources.

Where this file and `phase1-economy-spec.md` disagree, the consolidated spec wins; its section 11 summarises this file.

## Contents

| # | Topic | Section |
| --- | --- | --- |
| T1 | Market regions | 1 |
| T2 | Transport graph, chokepoints, ports | 2 |
| T3 | Freight market | 3 |
| T4 | Trade flow algorithm | 4 |
| T5 | Term contracts | 5 |
| T6 | Trade agreements, named trade blocs, rules-based order meter | 6 |
| T7 | Tariffs, quotas and non-tariff barriers | 7 |
| T8 | Sanctions, secondary sanctions, leakage | 8 |
| T9 | Export controls | 9 |
| T10 | Trade finance and insurance | 10 |
| T11 | Services and digital trade | 11 |
| T12 | Invoicing currency and payment rail | 12 |
| T13 | Balance of payments and the world lending pool | 13 |
| T14 | AI trade policy and player autopilot | 14 |
| T15 | Supply-chain risk, friend-shoring, reshoring | 15 |
| T16 | Leverage and economic coercion | 16 |
| T17 | Readouts and map modes | 17 |
| T18 | Sea-lane guarantors | 18 |
| | Space hooks | 19 |
| | Tick schedule and budget | 20 |
| | Open items | 21 |

## 1. Market regions (T1)

A market region is one price zone: every good has one price per region (consolidated spec section 9). Nations inside a region share its price but apply their own tariffs, taxes, subsidies and sanctions on top. Housing and services stay per state.

26 Earth regions, drawn so no two major powers share one at the start:

| Id | Region | Main nations | Coast |
| --- | --- | --- | --- |
| 0 | US Northeast and Midwest | US | Yes |
| 1 | US South and Gulf | US | Yes |
| 2 | US West | US | Yes |
| 3 | Canada | Canada | Yes |
| 4 | Mexico, Central America and Caribbean | Mexico and neighbours | Yes |
| 5 | Andean and northern South America | Colombia, Venezuela, Peru, Ecuador, Bolivia | Yes |
| 6 | Brazil and Southern Cone | Brazil, Argentina, Chile, Uruguay, Paraguay | Yes |
| 7 | Atlantic Europe | UK, Ireland, France, Benelux, Spain, Portugal | Yes |
| 8 | Central Europe | Germany, Austria, Switzerland, Poland, Czechia, Slovakia, Hungary | Yes |
| 9 | Mediterranean Europe and Balkans | Italy, Greece, Balkans, Romania, Bulgaria | Yes |
| 10 | Nordic-Baltic | Nordics, Baltic states | Yes |
| 11 | Eastern Europe | Ukraine, Belarus, Moldova | Yes |
| 12 | European Russia | Russia | Yes |
| 13 | Siberia and Russian Far East | Russia | Yes |
| 14 | Central Asia | Kazakhstan, Uzbekistan, Turkmenistan, Kyrgyzstan, Tajikistan, Mongolia | No |
| 15 | Turkey and Caucasus | Turkey, Azerbaijan, Georgia, Armenia | Yes |
| 16 | Gulf | GCC, Iraq, Iran | Yes |
| 17 | Levant and North Africa | Egypt, Maghreb, Libya, Levant, Israel, Jordan, Sudan | Yes |
| 18 | West and Central Africa | Nigeria, Sahel, Congo basin | Yes |
| 19 | East and Southern Africa | Ethiopia, Kenya, South Africa, eastern DRC, others | Yes |
| 20 | South Asia | India, Pakistan, Bangladesh, Sri Lanka, Nepal | Yes |
| 21 | North and Interior China | China (north, west, interior, incl. Tianjin) | Yes |
| 22 | Coastal China | China (east and south coast, incl. Taiwan) | Yes |
| 23 | Japan and Korea | Japan, South Korea, North Korea | Yes |
| 24 | Southeast Asia | ASEAN | Yes |
| 25 | Oceania | Australia, New Zealand, Pacific islands | Yes |

- **Same-region trade between nations is not routed.** Each nation's purchases from its own region are split by partner in proportion to partners' supply in the region. That share pays the nation's tariff or sanction against each partner, so an embargo between two nations in one region still bites without separate prices.
- **Fixed boundaries.** Regions never split mid-game. If a region comes to straddle hostile blocs, the gap shows through tariff and sanction wedges.
- **Space:** region ids are not tied to provinces (section 19).

## 2. Transport graph (T2)

### 2.1 Nodes

- 26 region nodes (section 1).
- 10 chokepoint nodes: Hormuz (HOR), Bab el-Mandeb (BAB), Suez (SUE), Malacca (MAL), Taiwan Strait (TWN), Panama (PAN), Turkish Straits (TUR), Danish Straits (DAN), Gibraltar (GIB), Northern Sea Route (NSR).
- 9 sea junctions: western Indian Ocean (IOW), eastern Indian Ocean (IOE), South China Sea (SCS), northwest Pacific (NWP), northeast Pacific (NEP), Mediterranean (MED), North Atlantic (NATL), South Atlantic (SATL), Cape of Good Hope (CAPE).

45 nodes in all. Edge lengths in km come from the map tool's sea-lane and rail polylines; the scenario compiler stores them.

### 2.2 Sea edges

About 60, undirected:

- Gulf–HOR, HOR–IOW
- IOW–South Asia, IOW–East and Southern Africa, IOW–BAB, IOW–IOE, IOW–CAPE
- BAB–SUE, SUE–MED
- MED–Levant and North Africa, MED–Mediterranean Europe, MED–Turkey and Caucasus, MED–TUR, MED–GIB
- TUR–Eastern Europe, TUR–European Russia, TUR–Turkey and Caucasus (Black Sea coasts)
- GIB–NATL
- NATL–Atlantic Europe, NATL–Central Europe, NATL–US Northeast, NATL–US South and Gulf, NATL–Canada, NATL–Mexico and Caribbean, NATL–Andean, NATL–West and Central Africa, NATL–SATL, NATL–DAN, NATL–NSR, NATL–European Russia (Murmansk)
- DAN–Nordic-Baltic, DAN–Central Europe, DAN–European Russia (St Petersburg)
- SATL–Brazil and Southern Cone, SATL–West and Central Africa, SATL–CAPE
- CAPE–East and Southern Africa
- NATL–PAN, PAN–NEP, PAN–Andean
- IOE–South Asia, IOE–Southeast Asia, IOE–Oceania, IOE–MAL, IOE–SCS via Sunda/Lombok (the Malacca bypass, about 3 days longer)
- MAL–SCS
- SCS–Southeast Asia, SCS–Coastal China, SCS–TWN, SCS–Oceania
- TWN–NWP
- NWP–Coastal China, NWP–North and Interior China, NWP–Japan and Korea, NWP–Siberia and Far East, NWP–NEP, NWP–Oceania, NWP–NSR
- NEP–US West, NEP–Canada, NEP–Mexico and Caribbean, NEP–Oceania

Sea edges have no capacity of their own; capacity comes from the freight market (section 3) and from ports.

### 2.3 Land corridors

Rail and road, all goods, fixed capacity per class (*guess*): major 100 Mt a year, medium 20 Mt, minor 5 Mt.

| Class | Corridors |
| --- | --- |
| Major | US regions with each other; US Northeast–Canada; US West–Canada; US South–Mexico; European regions with their neighbours (Atlantic–Central, Atlantic–Mediterranean, Central–Mediterranean, Central–Nordic-Baltic, Central–Eastern Europe); European Russia–Siberia (Trans-Siberian and BAM); Coastal China–North and Interior China |
| Medium | Eastern Europe–European Russia; Nordic-Baltic–European Russia; European Russia–Central Asia; Central Asia–North and Interior China (Khorgos); Siberia–North and Interior China; Mediterranean Europe–Turkey and Caucasus; Turkey–Gulf (Iraq); Gulf–Levant and North Africa; Coastal China–Southeast Asia (Laos–China railway); Andean–Brazil and Southern Cone |
| Minor | Central Asia–Turkey and Caucasus (Middle Corridor across the Caspian); European Russia–Gulf (North–South Corridor through Iran); Gulf–Central Asia; Gulf–South Asia; South Asia–North and Interior China (Karakoram); South Asia–Southeast Asia; Levant and North Africa–West and Central Africa; West and Central Africa–East and Southern Africa |

Land corridors are built and upgraded by states as infrastructure investment (SPEC-006 capital), one class step at a time.

### 2.4 Pipelines

Crude oil, natural gas and refined fuel only. Fixed capacity; built as investments; cannot move. Starting set for 2037 (*scenario data; capacities from the real pipelines, approximate*):

| Pipeline (real analogue) | From–to | Carries | Capacity |
| --- | --- | --- | --- |
| Druzhba | European Russia–Central Europe | Oil | 1 Mb/d (sanctions state set by scenario) |
| TurkStream | European Russia–Turkey and Caucasus–Mediterranean Europe | Gas | 31.5 bcm/yr |
| Power of Siberia 1 | Siberia–North and Interior China | Gas | 38 bcm/yr |
| Power of Siberia 2 (via Mongolia) | Siberia–Central Asia–North and Interior China | Gas | 50 bcm/yr (scenario flag: built or not) |
| ESPO | Siberia–North and Interior China, and to the Pacific coast | Oil | 1.6 Mb/d |
| Central Asia–China | Central Asia–North and Interior China | Gas; oil | 55 bcm/yr; 0.4 Mb/d |
| CPC | Central Asia–European Russia (Black Sea) | Oil | 1.4 Mb/d |
| Canada–US system | Canada–US Northeast; Canada–US South | Oil; gas | 4 Mb/d; 80 bcm/yr |
| US–Mexico | US South–Mexico | Gas | 70 bcm/yr |
| Norway system, Baltic Pipe | Nordic-Baltic–Central Europe; Nordic-Baltic–Atlantic Europe | Gas | 120 bcm/yr total |
| TransMed, Medgaz | Levant and North Africa–Mediterranean Europe; –Atlantic Europe | Gas | 40 bcm/yr total |
| Southern Gas Corridor (TANAP/TAP) | Turkey and Caucasus–Mediterranean Europe | Gas | 20 bcm/yr |
| Kirkuk–Ceyhan | Gulf–Turkey and Caucasus | Oil | 0.5 Mb/d |
| Myanmar–China | Southeast Asia–North and Interior China | Oil; gas | 0.4 Mb/d; 12 bcm/yr |

**Hormuz bypasses.** Saudi East–West (to Yanbu, about 7 Mb/d) and UAE Habshan–Fujairah (about 1.5 Mb/d) are edges from the Gulf node that skip HOR: East–West joins the sea graph between BAB and SUE, Fujairah joins at IOW. Crude oil only.

The compiler converts real capacities to lots per day with each good's batch and mass.

### 2.5 Interconnectors and the telecoms network

- **Electricity interconnectors** link neighbouring regions only, with capacity in MW (scenario data from real grids; Europe's regions are strongly linked). Electricity flows by the same arbitrage rule as commodities (section 4), daily, capped by interconnector capacity.
- **Telecoms links** (consolidated spec section 4.2) between regions, including undersea cables, carry digital services trade (section 11) and compute. A cable can be cut by sabotage, which removes its capacity until repaired (*guess*: 60 days).

### 2.6 Chokepoint states

| State | Effect |
| --- | --- |
| Open | Normal |
| Risky | War-risk premium per transit (section 10); flows with thin margins avoid it |
| Restricted | Only ships of nations on the controller's list pass |
| Closed | No transit; traffic reroutes |

States are set by the controlling nation's command, by events, or by lane security (section 18). The Northern Sea Route is open only in its season (*guess*: 3 months in 2037), lengthening with the Arctic Opening situation and climate. The Cape is a junction, not a chokepoint.

### 2.7 Ports

Each coastal region has port capacity in three terminal kinds: container (lots a day), bulk (t a day) and energy (oil t a day; LNG export and import terminals in MMBtu a day). Ports are built by investment (SPEC-006, κ about 3, *guess*).

- When a region's sea imports or exports exceed 90% of a terminal kind's capacity, a congestion cost of 5% of value per 10 points over 90% (*guess*) is added to those flows, as at Los Angeles–Long Beach in 2021.
- **LNG:** gas by sea needs export terminals at the origin and import terminals at the destination; liquefaction and regasification add a fixed cost of 35% of gas reference price per lot (*guess*).

### 2.8 Routing

For each mode (sea by fleet, land, pipeline) the sim keeps a 26 × 26 table of cheapest route, length and transit days, found by Floyd–Warshall over the 45 nodes. Edges closed to some flags (restricted chokepoints, sanctions on an edge) need a table per distinct access set: keep at most 8 (*guess*), cached.

Rebuild only when the graph changes: chokepoint state, a new edge, a sanction that bars an edge, the NSR season. About 100,000 operations per table.

Transit days: sea 600 km a day plus 3 days of port handling at each end; land 650 km a day plus 2 days; pipelines 5 days.

## 3. Freight market (T3)

### 3.1 Fleets

| Fleet | Carries |
| --- | --- |
| Container | All goods not listed below |
| Dry bulk | Grain, iron ore, coal, bauxite, potash and phosphate, copper, timber, lumber, cement, fertiliser, uranium, rare earths, lithium |
| Tanker | Crude oil, refined fuel, petrochemicals |
| Gas carrier | Natural gas (LNG) |

Military goods do not use the freight market; arms exports go through the deal builder.

### 3.2 Capacity and demand

- **Capacity** in tonne-km a day per fleet = ships in that fleet (in 1,000 CGT, from the ships good) × a productivity per fleet. The compiler sets the productivities so the 2037 start fleet runs at 80% utilisation against start-state flows (*calibration rule*). World seaborne trade is roughly 100 trillion tonne-km a year (*approximate*).
- New ships are ordered by shipping corporations (SPEC-007) through the made-to-order queue (24-month lead time) and assigned to a fleet at order. Ships last 25 years, then are scrapped.
- **Demand** = Σ over sea flows of (t a day × route km), using each good's mass per lot. Rerouting raises demand without moving more goods.

### 3.3 Rate

Daily per fleet, from utilisation u = demand ÷ capacity:

```latex
\text{rate} = \text{base} \times \left(1 + 0.1 \times \frac{u}{1 - u}\right), \qquad u \le 0.97
```

About 1.2× base at u = 0.7, 1.9× at 0.9 and 4.2× at 0.97 (*guess*, tune against 2021). Above 0.97, flows are cut in ascending order of margin until u = 0.97.

Base rates in 2037 money (*guess*, from 2020s rates × 1.4):

| Fleet | Base, $ per tonne-km |
| --- | --- |
| Container | 0.009 |
| Dry bulk | 0.0014 |
| Tanker | 0.0013 |
| Gas carrier | 0.009 |

Land corridors: $0.03 per tonne-km, fixed. Pipelines: $0.01 per tonne-km, fixed, paid to the pipeline owner.

### 3.4 Owners

Freight revenue goes to the shipping corporations that own the fleets. Each ship holding carries a flag nation and an owner nation; sanctions, restricted chokepoints and guarantor escort (section 18) check both. The **shadow fleet** is tanker capacity whose owners accept sanctions risk: uninsured by the major insurers, 5% higher operating cost, and a casualty event chance of 0.5% a year per 1,000 CGT (*guess*).

## 4. Trade flow algorithm (T4)

Gravity seeds the start, sticky arbitrage moves commodities, and home bias keeps manufactured trade two-way.

### 4.1 Seeding

The 2037 start state loads bilateral flows from a gravity fit to real 2020s trade data, projected forward. Gravity is used nowhere else.

### 4.2 Delivered cost

For a lot of good g from region o to region d:

```latex
C_{o \to d} = P_o + \text{route cost} + \text{freight} + \text{tariff wedge} + \text{finance and insurance} + \text{risk premium}
```

Route cost and freight from sections 2–3; tariff wedge from section 7; finance and insurance from section 10; risk premium from section 15 (corporation-specific, so used for manufactured goods and contract choice).

### 4.3 Candidate suppliers

Weekly, staggered by importer region: for each importer and good, keep the 4 cheapest origin regions by delivered cost (6 for manufactured goods). Ties are broken by region id.

### 4.4 Commodities and electricity (daily)

For each importer d, commodity g and candidate o, in index order:

1. Margin m = (P_d − C_o→d) ÷ P_d.
2. Target = current flow × (1 + 5m), at least a seed of 1% of d's import demand when m > 0.
3. Flow moves 10% of the way to target, bounded by o's exportable surplus, freight capacity (section 3) and edge capacity.
4. A flow with m < 0 for 30 days in a row stops.

Term contract flows (section 5) are placed before these and do not move with margins. Exports enter the origin market as export demand and the destination market as import supply (consolidated spec section 9.4). The basis term then closes the price gap.

### 4.5 Manufactured goods (monthly)

Corporations sell from their establishments into regions (SPEC-007). Each origin's share of a region's purchases follows the buyer rule (consolidated spec 9.3: 10% of share a month per 10% price gap), with an Armington home-bias weight per good:

| Goods | Home-bias weight (*guess*) |
| --- | --- |
| Cement, construction materials | 0.9 |
| Cars, vehicles, furniture, processed food | 0.5 |
| Machinery, pharmaceuticals, consumer electronics | 0.3 |
| Chips, electronic components | 0.1 |

A foreign seller's price gap counts as gap ÷ (1 + weight) in the share rule, so trade stays two-way.

### 4.6 Determinism

Loops run by importer index, then good index, then candidate rank. All arithmetic is fixed point. Truncation leftovers go to the lowest region id.

## 5. Term contracts (T5)

The consolidated spec's rolling input contracts (section 9.7: a share of inputs at the 3-month average price) stay. Term contracts are the long-term deals on top:

| Term | Choices |
| --- | --- |
| Parties | Corporation or state on each side; a state-to-state deal binds named corporations |
| Volume | Lots a day, with a take-or-pay floor (default 80%) |
| Length | 1–25 years |
| Price formula | Fixed; benchmark ± spread; or indexed to another benchmark (gas off oil: $/MMBtu = slope × $/bbl, slope 0.10–0.15) |
| Route | Named route or any; a pipeline contract is tied to its pipeline |

- **Priority:** term flows are placed first (section 4.4), get freight first, and are filled before spot buyers in every allocation regime (consolidated spec 9.7).
- **Breach:** penalty of 6 months of contract value (*guess*) and +1 point on the breaching party's spread for new contracts, fading over 5 years.
- **Force majeure:** war, chokepoint closure or sanctions let either side suspend without penalty. Declaring sanctions frees the sanctioner's firms from contracts with the target.
- **Hedge ratios:** corporations keep a share of their needs under term contract by industry (*guess*): power utilities 70% of gas, refiners 50% of crude, steelmakers 50% of iron ore. Players set ratios for state-owned firms and sign state deals in the deal builder.
- **Sphere lever:** generous long contracts (oil-for-loans, guaranteed offtake) add to sway as a finance lever.

## 6. Trade agreements and the rules-based order (T6)

Trade blocs are economic institutions: they make business easier between members. They are separate from security. Membership in a trade bloc never implies a defence pact or naval escort (section 18), and the reverse holds too; the two layers touch only through prices. Agreements are binding treaties made in the deal builder.

| Depth | Members get | Members give up |
| --- | --- | --- |
| 1. Most-favoured nation | Bound maximum tariffs; no discrimination | Freedom to target one partner without cost |
| 2. Free trade agreement | Zero tariffs on most goods, a sensitive-goods list excluded, rules of origin | Tariff revenue on members' goods |
| 3. Customs union | One common external tariff, no rules of origin needed | Independent tariff policy |
| 4. Single market | Non-tariff barriers removed; services and data flow freely; labour mobility | Regulatory sovereignty; feeds the supernation pipeline |
| Modules | Critical minerals, digital trade, investment, supply-chain resilience | Each a narrow economic chapter added to any depth |

### 6.1 Rules of origin

Lots carry no nation of origin. Monthly, a corporation's output of a good qualifies for an agreement's preference if the share of its input value bought from member nations ≥ the agreement's threshold (default 60%, cars 75%, as in USMCA). Corporations that fall short pay the outsider tariff and consider re-sourcing in their next sourcing review (section 15). Routing through a third nation to dodge a tariff is transshipment, handled as leakage (section 8).

### 6.2 Rules-based order meter

One world value, 0–100. Starts at 35 (*guess*: the WTO Appellate Body has not sat since 2019).

- **Breaches** cost the breaching nation legitimacy and lower the meter: a tariff above a bound rate (−1), discrimination outside an agreement (−1), an export control on non-security grounds (−2), coercion (section 16, −2), seizing a ship or closing a chokepoint in peacetime (−5). *Guesses.*
- **Repair:** multilateral deals signed by 3+ majors (+3 to +10) and reform conferences.
- **Drift** from sea-lane guarantee (section 18): +5 points a year × (G − 0.6) ÷ 0.4, where G is the share of world sea trade on lanes with an open-to-all guarantor.
- **Effects.** Above 60: victims of a breach may retaliate up to the breach's value without legitimacy cost, and breachers lose sway with small nations. Below 30: discrimination is free and AI stances turn protectionist (section 14).
- The meter is one input to the collapse age, not a separate collapse mechanic.

### 6.3 What each depth does in numbers

| Effect | FTA | Customs union | Single market |
| --- | --- | --- | --- |
| Internal tariffs | 0 on the covered sectors; a sensitive list of up to 5 goods keeps its tariff | 0 on covered sectors | 0 on everything |
| External tariff | Each member's own | Common external tariff (CET), one table for the bloc | CET |
| Rules of origin (6.1) | Yes | No (goods circulate freely once inside) | No |
| Standards barrier (section 7) between members | × 0.75 | × 0.6 | 0 (mutual recognition) |
| Digital access (section 11) between members | +10 points | +20 points | 100% |
| Services trade | Digital only, at access | Digital only, at access | Free, including finance and professional services |
| Labour mobility | No | No | Free movement of pops between members |
| Investment screening between members | Normal | Normal | Off, except for state-owned buyers |
| Home bias (4.5) | Unchanged | Unchanged | Members count as home for each other |
| Budget contribution | None | 0.1% of GDP | 1% of gross national income to a common budget, spent on cohesion funds in poorer members |
| Sovereignty cost | Low | Tariff policy pooled | Regulation, competition and trade policy pooled; feeds the supernation pipeline |

- **Coverage:** an agreement lists which sectors it covers (bitmask over the 49 goods). The EU–Turkey customs union, for example, covers industrial goods but not farm goods.
- **Implementation quality** (0–1) per bloc scales every benefit above, because many real agreements are much weaker on the ground than on paper. It rises slowly with admin capacity and time in force (+0.02 a year, *guess*).
- **Trade creation and diversion** follow on their own: members buy more from each other, partly instead of cheaper outsiders, as Viner described. The readout shows both.

### 6.4 Bloc governance, joining, leaving and deepening

| Part | Rule |
| --- | --- |
| Decision rule | Per bloc: unanimity, weighted majority by GDP (EU-style qualified majority) or leader decides (a hub-and-spoke bloc). Sets the CET, the sensitive list and enlargement |
| CET | Proposed by the bloc's decision rule from members' preferred rates; AI members prefer protection for their own big sectors |
| Forming a bloc | Any group of nations through the deal builder: choose depth, coverage, rules of origin and decision rule |
| Joining | Application, then candidacy: the applicant must bring its tariffs, standards (and for a single market, its regulation) toward the bloc's over 2–10 years, paid in admin capacity and lost tariff revenue; members vote under the decision rule |
| Deepening | A treaty moves the bloc one depth up; all members sign. Partial deepening by sector is possible (a customs union for industrial goods only) |
| Leaving | 2 years' notice, then the leaver falls to MFN with the bloc unless it signs an FTA in time. Its corporations lose rules-of-origin preference, home bias inside the bloc and free movement, and some relocate. Brexit-style costs are emergent, not scripted |
| Bloc-to-bloc deals | A customs union or single market negotiates as one party (EU–Mercosur) |
| Players | A player nation can apply, veto as a member, propose deepening, or leave; a bloc leader cannot command members (SPEC-010) |

### 6.5 Trade blocs at the 2037 start

Members are nations in the scenario. Real 2020s blocs, adjusted to the setting (*scenario choices, open to edit*):

| Bloc | Depth | Members (2037) | Notes |
| --- | --- | --- | --- |
| European Union | Single market + customs union | 27 EU members | Quality 1.0. Decision rule: weighted majority for trade. Candidates: Ukraine, Moldova, Western Balkans, Georgia (stalled). Europe's player can drive deepening toward the supernation |
| European Economic Area | Single market (goods outside farming), no customs union | EU + Norway, Iceland, Liechtenstein | Switzerland has an FTA-plus with near-single-market access for goods |
| EU–Turkey customs union | Customs union, industrial goods only | EU + Turkey | Turkey follows the EU's CET without a vote, as in reality |
| EU–UK Trade and Cooperation Agreement | FTA | EU + UK | Zero tariffs with rules of origin; standards barrier stays; a possible flashpoint for UK rejoining or drifting |
| EU–Ukraine and EU–Moldova deep FTAs | FTA, deepening by sector | EU + Ukraine, Moldova | Accession track |
| USMCA | FTA | US, Canada, Mexico | Quality 0.9. Car rules of origin 75% plus a high-wage labour content rule. Renewal review every 6 years: a US government can threaten exit, which is the real lever (2026 review passed in the setting) |
| CAFTA-DR | FTA | US + Central American states, Dominican Republic | |
| Eurasian Economic Union | Customs union + partial single market | Russia, Belarus, Kazakhstan, Kyrgyzstan, Armenia | Quality 0.6. Leader decides in practice (Russia). Labour mobility between members is real. Armenia is drifting toward the EU and may leave; Kazakhstan's integration ties into it |
| ASEAN Economic Community | FTA + partial services and skilled-labour mobility | 10 ASEAN members (+ Timor-Leste) | Quality 0.6; unanimity |
| RCEP | FTA, shallow | ASEAN + China, Japan, South Korea, Australia, New Zealand | Quality 0.5; loose rules of origin (40%) that favour China-centred supply chains. India stayed out |
| CPTPP | FTA, deep (strong rules on services, state firms, digital) | Japan, Canada, Mexico, Australia, New Zealand, Vietnam, Malaysia, Singapore, Brunei, Chile, Peru, UK, Costa Rica | US not a member; China's application blocked |
| Mercosur | Customs union (imperfect) | Brazil, Argentina, Uruguay, Paraguay, Bolivia | Quality 0.5: many CET exceptions. EU–Mercosur FTA in force in the setting |
| Pacific Alliance | FTA | Mexico, Colombia, Peru, Chile | |
| GCC customs union | Customs union + partial labour mobility for citizens | Saudi Arabia, UAE, Qatar, Kuwait, Bahrain, Oman | Strained after the Hormuz war: Saudi Arabia and the UAE dominate; quality 0.5 |
| African Continental FTA | FTA, phased | 54 African members | Quality 0.3 at start, rising with admin capacity; tariff cuts phased to 2045 |
| SACU | Customs union with revenue sharing | South Africa, Botswana, Namibia, Lesotho, Eswatini | South Africa's tariff policy in practice |
| ECOWAS | Customs union (partial) + free movement | Coastal West African states | Mali, Burkina Faso and Niger left in 2025 for their own Sahel alliance (AES) |
| East African Community | Customs union | Kenya, Tanzania, Uganda, Rwanda, Burundi, South Sudan, DRC, Somalia | Quality 0.4 |
| SAFTA | FTA, shallow | South Asian states | Quality 0.2; India–Pakistan trade barely moves |

Major bilateral FTAs at start: EU–Japan, EU–South Korea, EU–Canada (CETA), EU–India (in force in the setting), US–South Korea, US–Australia, US–Israel, US–Japan critical minerals module, China–ASEAN, China–Pakistan, India–UAE, India–UK, India–Australia, Australia–China. About 30 agreements in all at start, so the agreement table stays small.

**AI and blocs:** AI nations score joining or leaving with section 14's rule (trade gain + bloc alignment), and treat a bloc's other members as preferred partners when setting tariffs.

## 7. Tariffs, quotas and non-tariff barriers (T7)

Set per sector (with per-good overrides) and per partner group: MFN, each agreement, the nation's sphere, and up to 8 named nations.

| Tool | Rule |
| --- | --- |
| Tariff | Ad valorem; revenue to the state; costs admin capacity (consolidated spec 5.6) |
| Tariff-rate quota | In-quota and out-of-quota rates; quota rent to the state if licences are auctioned, to importers otherwise |
| Quota or ban | Volume cap or zero |
| Standards and regulation | Tariff equivalent from regulatory distance between two nations: 5–20% (*guess*) per sector; 0 inside a single market |
| Carbon border charge | Charge per lot = carbon price × the exporting region's carbon intensity for that good, read from production lines (coal vs solar power, blast furnace vs direct reduction) |
| Anti-dumping and safeguards | Temporary tariff (up to 3 years) when a partner's import surge cuts a domestic sector's output by over 10% in a year; legitimate under a meter above 60 |
| Local content and procurement | State purchases and subsidies require a domestic share; raises state costs |
| Export tax or ban | On any good; Indonesia-style ore bans push processing into the nation |

- **Wedge table:** per importing nation × good × partner group, the total of tariff, quota shadow price, standards and carbon charges, rebuilt only on a policy change. Flow loops read it.
- **Forecast:** every change shows revenue, the price rise for buyers, jobs protected and partners hit before it is confirmed.

## 8. Sanctions, secondary sanctions and leakage (T8)

| Layer | Effect |
| --- | --- |
| Trade embargo | Bans named goods, or all goods, to or from the target |
| Entity list | Names corporations; nobody in the sanctioner's jurisdiction trades with them |
| Financial | Cuts the target's banks from the sanctioner's payment rail (section 12); freezes the target's reserves held in the sanctioner's bloc |
| Services | Bans shipping insurance, finance and freight for the target's trade; enables a price cap (trade allowed only at or below a set price) |
| Secondary | Any third party trading with the target is barred from the sanctioner's market and rail |

- **Compliance:** each corporation exposed to a secondary sanction compares its revenue from the sanctioner's market and rail with its revenue from the target. It complies if the first is more than 3× the second (*guess*), and then also drops 20% of its legal trade with the target (over-compliance). A nation can pass a blocking statute; its firms still make the comparison.
- **Leakage:** the consolidated spec's smuggling rule (section 15) gives the leak share for each blocked flow. It is scaled by the price incentive: × min(1, (price gap ÷ price) ÷ 0.3), so small gaps leak little. Leaked goods move through hub nations (neutral neighbours of the target), which earn the premium, and oil moves on the shadow fleet (section 3.4).
- **Costs to the sanctioner:** lost exports and contracts, higher domestic prices, and each year a sanction regime runs, its payment rail loses 0.5 points of world trade share to alternatives (*guess*; ties to reserve currency competition).

## 9. Export controls (T9)

| Part | Rule |
| --- | --- |
| Control list | Per nation: a good, or a technology generation (consolidated spec 5.2), against a target list; licence policy deny, case by case (50% approved, *guess*) or allow |
| Licensing | A controlled generation cannot be licensed to a target; espionage is the other route |
| Direct product reach | If the controller's corporations hold over 25% of the intangible capital or tool inputs behind a good, its controls bind third-country exporters of that good, who comply by the section 8 rule |
| Coalition coverage | Effectiveness = the coalition's share of world capacity for the good. Leak share is multiplied by (1 − coverage) ÷ 0.5, capped at 1 |
| Leakage | Section 8, with a 2× premium on small, valuable goods (chips, components, tools) |

- **Indigenisation:** the target's state may fund a drive in the controlled industry, which doubles its learning-by-doing rate there (*guess*) while the control lasts.
- **Lost revenue:** the controller's affected corporations lose sales, cut R&D spending accordingly, and lobby for loosening.
- **Upkeep bite:** fabs pay upkeep in chip-making tools, so a tool control wears down existing fabs over years.

## 10. Trade finance and insurance (T10)

Each route–good flow carries a wedge, recomputed monthly:

```latex
\text{wedge} = \text{value} \times \left[(r_{\text{policy}} + s_{\text{country}}) \times \frac{\text{transit days}}{365} + p_{\text{cargo}} + \textstyle\sum p_{\text{war}}\right]
```

- r policy: exporter's policy rate. s country: importer's sovereign spread (consolidated spec 10.11).
- p cargo: 0.2% of value (*guess*). p war: per chokepoint or lane segment on the route, from lane security (section 18).
- **Credit crunch:** when a nation's bank confidence is below 0.25, the finance term on its exports and imports doubles, and flows to importers with spreads over 5 points are cut by half. A trade collapse emerges from a financial crisis without a separate mechanic.
- **Insurance denial:** a nation hosting major insurers (London's P&I clubs, so the UK, at start) can bar them from a target's cargo, pushing it onto the shadow fleet.
- **Export credit agency:** a state can guarantee exports to chosen partners, removing their country spread, at a budget cost of 1% of guaranteed value a year plus losses on default. Aimed at sphere targets, it adds sway as a finance lever.

## 11. Services and digital trade (T11)

Built on the services layer (consolidated spec section 4.2).

| Mode | How it moves | Limited by |
| --- | --- | --- |
| 1. Cross-border digital | Software and digital, finance, business and professional services over the telecoms network | Telecoms link capacity; cost 3% of value (consolidated spec); digital access; time-zone and language friction 0–30% (*guess*) |
| 2. Consumption abroad | Pops buy leisure, education and healthcare in another region | Later phase (tourism) |
| 3. Commercial presence | Corporations' foreign establishments | Investment screening; shows as primary income, not exports |
| 4. Movement of people | Skilled pops on temporary visas | Migration policy; talent markets |

- **Digital access** per partner pair, 0–100%: data localisation, platform bans, digital services taxes and data adequacy each lower it; a single market or digital module raises it. Imported digital capacity = access × the capacity offered.
- **Remote work:** business and professional demand in one region can be met by service capacity in another, up to access and link limits, so displaced professionals compete across borders.
- **Licence fees** for intangible capital (SPEC-007) are services exports.
- Computed monthly per region pair.

## 12. Invoicing currency and payment rail (T12)

- Every flow cell and term contract stores a **currency id** and a **payment rail id**, one byte each. The rail id is the settlement-rail field the consolidated spec already requires.
- **Phase 1:** one currency, so the currency id is always the world currency. Rails are live: a rail cut by a sanction blocks the flows on it until they switch, which takes one month and costs 1% of the flow's monthly value. A world readout shows each rail's share of trade.
- **Phase 3:** the currency id goes live: chosen by the stronger party's preference, contract terms and reserve currency standing. It then drives exchange rate pass-through, seigniorage, sanction reach through clearing, and invoicing as a sphere lever.

## 13. Balance of payments and the world lending pool (T13)

### 13.1 Accounts

Monthly per nation:

| Line | Source |
| --- | --- |
| Goods | Section 4 flows |
| Services | Section 11 flows, licence fees |
| Primary income | Profits of foreign-owned establishments, profit shifting, interest on pool lending, sovereign wealth fund returns |
| Transfers | Migrant remittances, aid |

Current account = sum. Net foreign assets (NFA) accumulate it.

### 13.2 Phase 1 closure

With one currency, a deficit moves deposits from the deficit nation's banks to the surplus nation's banks. The **world lending pool** recycles them:

- Each month, banks with deposits beyond their lending capacity place the excess in the pool; banks and governments short of funding borrow from it.
- **Pool rate** = deposit-weighted average of lenders' policy rates. A borrower pays the pool rate + its sovereign spread (consolidated spec 10.11), and the spread adds 1 point per 10 points of negative NFA beyond −30% of GDP (*guess*).
- **Sudden stop:** if a borrower's spread passes 6 points or its rating falls below investment grade, its pool borrowing is frozen at last month's level. Its imports must then shrink to what it earns, through the credit crunch rule (section 10) and falling demand: the euro-area crisis in miniature.
- Debt only. Foreign shareholdings stay as the consolidated spec says (sovereign wealth funds only in Phase 1).
- Money is conserved: the pool moves deposits; it creates none.

### 13.3 Import shocks to politics

Monthly, jobs lost in a state's tradable sectors are attributed to partners in proportion to the rise in each partner's import share over 12 months. Pops in that state gain a grievance against each named partner, which feeds protectionist and nationalist ideologies and the regional grievance meters. Readout example: "Coastal China imports cost 120,000 jobs in the US Northeast this year."

## 14. AI trade policy and player autopilot (T14)

Monthly per AI nation, staggered, rules of thumb over existing readouts:

| Decision | Rule (*guesses*) |
| --- | --- |
| Protect | Raise a sector tariff 10 points when its employment share is over 2% and its import share rose over 5 points in a year; more readily when the meter is below 30 |
| Retaliate | Answer a tariff or ban with one of similar value, aimed at the partner's most exposed exporting regions |
| Agreements | Accept a proposal when trade gain + sway gain + bloc alignment scores positive |
| Sanctions | Join the bloc leader's sanctions if aligned and exposure to the target is under 5% of trade; otherwise act as a hub |
| Strategic goods | Contract or stockpile when import dependence on a rival bloc exceeds 50% |
| Sea lanes | Section 18 posture by bloc role and budget |

- **Stance** weights come from ideology, government type and bloc.
- **Player autopilot:** a player can hand trade policy to this AI with a goal (protect jobs, cheap consumer goods, strategic autonomy, maximise sway). The AI proposes; the player can lock any setting. It never acts for another player's state or chartered corporation.
- **Multiplayer:** trade policy changes are commands that take effect at the next month start.

## 15. Supply-chain risk, friend-shoring and reshoring (T15)

Extends the consolidated spec's section 16 sourcing risk.

- **Risk premium** per corporation per supplier nation = base risk × risk memory. Base risk: rival bloc 10%, open sanctions threat 10%, per risky chokepoint on the route 5% (*guesses*). Risk memory starts at 1, jumps by 1 after a shock the corporation suffers (closure, sanction, shortage) and decays back over 5 years.
- Used in candidate ranking (section 4.3) and investment site choice.
- **State levers:** production subsidies for named goods, relocation grants, local content rules, a supplier blacklist for state-funded projects, and the friend-shoring preference.
- **Dependency readout** per nation for each strategic good: share of supply from or through a rival bloc, red above 50%, with the upstream share where a friendly supplier's own inputs come from a rival.

## 16. Leverage and economic coercion (T16)

- **Leverage of A over B**, monthly per pair with trade over 0.5% of either GDP: B's exports to A ÷ B's GDP − A's exports to B ÷ A's GDP + 2 × B's strategic dependence on A (section 15).
- **Coercion** (command): an informal barrier on chosen goods from B. No legal basis needed; costs −2 on the meter and reputation with small nations.
- **B's responses:** concede (sway shifts to A), divert exports (section 4 finds buyers at a discount), or invoke an anti-coercion pact, whose members retaliate together.
- **Sway:** leverage adds to A's sway in B alongside the finance, tech licensing and security levers.

## 17. Readouts and map modes (T17)

Rendering side; the sim exposes data it already holds, once a day.

- Flow map mode: arcs per good or sector, width by value, colour by bloc; chokepoints coloured by state.
- Price map mode: each region by a good's price against the world benchmark.
- Dependency map mode: for a good, each nation by its dependence on the viewer's rivals.
- Sanctions map mode: targets, sanctioners, compliers and hubs, with leakage arrows.
- Sea-lane map mode: lane security and each protector's posture (section 18).
- Freight panel: fleet utilisation and rates with 10-year history.
- Policy previews for every trade command (section 7).

## 18. Sea-lane guarantors (T18)

Open sea lanes are kept open by navies. In 2037 the US is still the world's guarantor, and its patrols keep risk and insurance premiums low for everyone, rivals included. As US power or will wanes and it pulls back, risk rises, regional powers step in or contest the gap, and trade fragments into blocs under their own navies, behind rising barriers. This is one of the pillars of the rules-based order.

### 18.1 Presence and security

- **Lane segments:** every sea edge and chokepoint (section 2), about 70.
- **Presence** per nation per segment = naval vessels (1,000 t displacement) it deploys there, from its stockpile. Deployment costs 5% of deployed value a year (*guess*) on top of upkeep. In Phase 1 deployment is a policy slider per lane group; the warfare phase replaces it with real fleets.
- **Threat** per segment: piracy (from weak coastal states' fragility, scenario data), non-state attackers (event-driven, such as a Houthi-style campaign), and hostile denial capacity (guided missiles and drones held by hostile nations within range, scaled down by distance).
- **Security** S = P ÷ (P + T), from 0 to 1, where P is the presence of the protector whose posture covers the ship (below) and T the threat.
- **War-risk premium** per transit = 0.05% + 1.5% × (1 − S) of cargo value (*guess*: about 0.05% in calm waters, around 1% in the 2024 Red Sea). Cargo losses: 0.1% × (1 − S) of value. When S falls below 0.3 the segment becomes Risky (section 2.6) automatically.

### 18.2 Postures

Each protector sets a posture per lane group:

| Posture | Who is covered | Effect |
| --- | --- | --- |
| Open to all | Every flag | All ships use the protector's presence. Earns sway with every nation using the lane, raises the meter (section 6.2), gives a credible blockade threat in war |
| Security escort | The protector's security partners: defence pacts and escort agreements (made in diplomacy, not trade agreements) | Covered ships use its presence; others use only their own. Pulls trade toward covered partners |
| Withdrawn | Nobody | Saves deployment cost; security falls to threats and whoever else is present |

### 18.3 Dynamics

- **Free-rider readout:** the guarantor sees who benefits from its patrols (value of each nation's trade on its open lanes). In the US, a restraint faction grows with that value going to rivals and with budget strain; the US Debt Reckoning situation can force withdrawals.
- **Rules meter link:** G = share of world sea trade on lanes with an open-to-all guarantor; drift in section 6.2.
- **Fragmentation:** on security-escort lanes outsiders pay higher premiums, so flows (section 4) and risk premiums (section 15) shift toward covered partners, and barriers cost little as the meter falls. Security groupings with their own protectors and lanes emerge rather than being scripted.
- **Separate from trade blocs (section 6):** escort coverage comes from security ties only. A nation can be in the EU single market and under no one's escort, or under US escort without any US trade agreement. The layers interact only through prices: a trade bloc whose members' lanes lose protection trades less, which may push it to seek an escort deal, but nothing joins them automatically.
- **Contested lanes:** two protectors with opposed postures on one segment lower deterrence stability; incidents can start the approved non-ladder escalation.
- **Collapse age:** the share of sea trade on segments with S < 0.3 is an input to the collapse conditions, not a separate mechanic.

### 18.4 Start state (*scenario guesses*)

| Lanes | 2037 posture |
| --- | --- |
| Atlantic, Mediterranean, Gulf, western Indian Ocean, Panama | US open to all |
| Bab el-Mandeb and Red Sea | US open to all, but a standing non-state threat keeps it Risky |
| Malacca, eastern Indian Ocean | US open to all; India and China present |
| South China Sea, Taiwan Strait | Contested: US open to all, China security escort |
| Northern Sea Route | Russia security escort |

Cost: about 70 segments, recomputed weekly. Trivial.

## 19. Space hooks (approved 2026-12-13, unchanged)

Phase 1 has no space content, but nothing in the trade model may block it.

- **Any node can be a market region.** Region and node ids are not tied to Earth geography, so an orbital zone, the Moon or a colony can join the graph as ordinary nodes. The solver must not assume every node has a map province or a coast.
- **Launch ports and launch cost.** An Earth region with a spaceport gets a `Launch` edge to orbital nodes. Cost per lot = `LaunchCostPerKg` × the good's mass per lot. 2037: roughly $1,000–2,000/kg (*guess*). Tariffs, sanctions, guarantors and interdiction apply to launch edges like any other. Phase 1 stores the parameter and the edge kind but creates no such edges.
- **Origin tag** (`Earth`, `SpaceMade`, extensible) on every inventory lot, one byte per lot. Phase 1 only writes `Earth`.

## 20. Tick schedule and budget

| Work | Cadence | Size | Estimate |
| --- | --- | --- | --- |
| Term contract placement | Daily | A few thousand contracts | < 0.2 ms |
| Commodity and electricity flows | Daily | ~3,100 route cells | < 0.3 ms |
| Freight utilisation and rates | Daily | 4 fleets | ~0 |
| Candidate supplier ranking | Weekly, staggered | 26 × 49 × 26 | < 0.2 ms a day |
| Lane security | Weekly | ~70 segments | ~0 |
| Manufactured flows | Monthly, staggered | ~4,000 cells | < 0.1 ms a day |
| Finance and insurance wedges | Monthly, staggered | ~7,000 cells | ~0 |
| Services trade | Monthly, staggered | ~2,000 cells | ~0 |
| Rules of origin, compliance, controls | Monthly, staggered | Up to ~3,000 corporations | < 0.1 ms a day |
| Balance of payments, pool, leverage, AI | Monthly, staggered | ~180 nations, ~3,000 pairs | < 0.1 ms a day |
| Route tables | On graph change | 45 nodes, up to 8 tables | ~0 |

About 1 ms a day in all, by operation count, not measured. Check with the perf-pass skill once built.

## 21. Open items

- Real-world anchor figures (chokepoint shares, freight rates, insurance premiums, pipeline capacities) are approximate and need checking against sources before the scenario data is final.
- Edge lengths, port capacities, interconnector capacities and the gravity seed come from the scenario compiler and real 2020s data.
- The world lending pool (section 13.2) adds a small piece to SPEC-006 finance; the consolidated spec's section 10.4 references it.

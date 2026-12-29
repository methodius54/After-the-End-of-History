# Stopgaps register

Temporary workarounds, placeholders and pinned versions: things we chose to do for now and expect to replace. Each entry says where the stopgap lives, why it exists, what should trigger its removal and how to remove it.

**Rules**

- Every stopgap gets an entry here with the next free id (`SG-###`). Ids are never reused.
- Every code site that is part of a stopgap carries a comment tag: `// STOPGAP(SG-###): <one line>`. Find them all with `grep -rn "STOPGAP(" src tests tools`.
- Config files get the same tag in their own comment syntax (`<!-- STOPGAP(SG-###) -->` in XML).
- When a stopgap is removed, delete its tags and move its entry to "Resolved" with the date and what replaced it.
- A stopgap without an entry here, or an entry whose tags no longer exist, is a bug in this file. Fix it.

## Open

### SG-001: csharp-ls pinned to 0.28.0

- **Where:** the global .NET tool on the dev machine (`dotnet tool list -g`). Noted under "Commands" in `CLAUDE.md`.
- **Why:** csharp-ls 0.29.0 and later ship only for .NET 11. The installed SDK is .NET 10, so they fail to install with a misleading "DotnetToolSettings.xml was not found" error.
- **Remove when:** the dev machine moves to the .NET 11 SDK.
- **How:** run `dotnet tool update -g csharp-ls`. Then delete the pin note in `CLAUDE.md`.

### SG-002: classic `.sln` instead of `.slnx`

- **Where:** `AfterTheEndOfHistory.sln`. Noted under "Project layout" in `CLAUDE.md`.
- **Why:** the .NET 10 SDK defaults to `.slnx`. It wasn't confirmed that csharp-ls 0.28.0 can load `.slnx`, so the classic format was used to be safe.
- **Remove when:** csharp-ls (or the editor in use) is confirmed to load `.slnx`, and there's a reason to switch.
- **How:** run `dotnet sln migrate`, delete the `.sln`, and update `CLAUDE.md`.

### SG-004: hand-written 128-bit multiply and divide in `Fixed`

- **Where:** `src/Sim.Core/UInt128Math.cs` (`Multiply64x64`, `Divide128By32`, `Divide128By64`). Used by `Fixed`'s `operator *` and `operator /`, and by `SimRandom.NextBelow`.
- **Why:** `Sim.Core` targets `netstandard2.1` so Unity can load it, and that framework has no `UInt128` and no 64-bit `Math.BigMul`. Fixed-point `Mul` and `Div` need a 128-bit intermediate.
- **Remove when:** `Sim.Core` can target a framework with `System.UInt128` (.NET 7+). That depends on Unity's runtime supporting it.
- **How:** replace the callers with `UInt128` arithmetic (`(UInt128)x * y / Scale`, `(UInt128)x * Scale / y` and the high half of `(UInt128)r * bound`) and delete `UInt128Math.cs`. Keep the overflow checks in `Fixed.ApplySign`. `FixedTests` (checked against BigInteger) and `SimRandomTests` (checked against reference vectors) verify the swap.

### SG-005: synthetic tick workload

- **Where:** `src/Sim.Core/Systems/SyntheticLoad.cs` (the jobs), its three call lines in `src/Sim.Core/SimTick.cs`, `SimTickTests.Run_MatchesNaiveSchedule`, `Provinces.Scratch` in `src/Sim.Core/Stores/ProvinceStore.cs` (field and visit line), the placeholder pop fields `Wealth`, `Militancy` and `Consciousness` in `src/Sim.Core/Stores/PopStore.cs` (replaced by real ones in M3), and `tests/Sim.Tests/Systems/SyntheticLoadTests.cs`. All tagged.
- **Why:** the Phase 0 exit test (under 100 ms per tick) means nothing with an empty tick, but real economy rules belong to Phase 1. The synthetic jobs do placeholder fixed-point maths and RNG draws over provinces and pops, so the budget measures something like real work. They have no game meaning.
- **Remove when:** Phase 1 adds real daily, weekly and monthly systems.
- **How:** delete the synthetic jobs and the `ProvinceScratch` field. Remove them from the state hash and the save, bumping the save version. Then re-run the budget benchmark, which will now measure real systems.

### SG-007: `main` is protected by a working rule, not by GitHub

- **Where:** the repo `methodius54/After-the-End-of-History` on GitHub. The rule is written under "How to work" in `CLAUDE.md`.
- **Why:** GitHub branch rules and rulesets on a private repo need GitHub Pro (the API answered 403 on 2026-12-13). Until then nothing stops a direct push to `main` or a merge with red CI; only the working rule does.
- **Remove when:** the account moves to GitHub Pro, or the repo becomes public.
- **How:** create a ruleset on the default branch that blocks deletion and force pushes, requires linear history, requires a pull request (0 approvals) and requires the `test` status check, up to date with `main`. Then drop the "can't enforce" sentence in `CLAUDE.md`.

### SG-008: borrowed values for the three new service buildings

- **Where:** `data/lines.csv`, the rows for `software_studio`, `financial_services_office` and `telecoms_operator` (tagged in the file's header comment).
- **Why:** the Phase 1 spec (section 4.2) gives these buildings' outputs, inputs, staffing and mixes, but no machinery upkeep, robots or 2037 base automation, and no electricity for the two offices. They borrow `business_services_office`'s values (electricity 137 MWh, upkeep 27 → 82, no robots, base automation 36/30/9/9%); the telecoms operator borrows `data_centre`'s upkeep, robots and base automation.
- **Remove when:** a design session gives these buildings their own numbers, or playtests tune them.
- **How:** replace the values in `data/lines.csv` and drop the tag from its header comment.

### SG-009: minor nations copy a major's 2037 automation in the test world

- **Where:** `TestWorldGenerator.GenerateEstablishments` in `src/Sim.Core/TestWorldGenerator.cs` (tagged).
- **Why:** the data gives 2037 base automation only for the four majors (Phase 1 spec Appendix C). The spec derives other nations' figures from real output per worker in the scenario compiler (SPEC-016), which doesn't exist yet. The test world's other nations copy China's or Russia's figures (alternately by nation id), the two less automated majors.
- **Remove when:** the real start state (SPEC-016) computes base automation per nation.
- **How:** read base automation per nation from scenario data and delete the copy.

### SG-012: the stand-in final buyer

- **Where:** `MarketStore.StandInBase` (`src/Sim.Core/Stores/MarketStore.cs`), `Markets.StandInDemand` and `Markets.UpdatePrices` (`src/Sim.Core/Systems/Markets.cs`), and `TestWorldGenerator.InitialiseMarkets` (all tagged).
- **Why:** in M2 nothing buys finished goods: no pops spending (M3), no investment (M4), no state procurement (M6), no trade (M8). Without a buyer, consumer, military and capital goods markets would sit at 0.2× reference with everything written off. Decided by the user 2026-12-13. Each goods market and each state's housing market has a stand-in buyer that, at reference price, takes the market's starting surplus (a region's output less what its establishments use; all of a state's housing). It spends a fixed amount, so it buys base × reference ÷ price. When a market is short it gets the same fill ratio as everyone else (it comes last in the share-out, taking the rounding leftovers). It pays nobody: money from nowhere. `StandInBase` is a `SimState` field the spec doesn't name, approved with the mechanism.
- **Since step 3.3a (2026-12-17):** pops buy for themselves through the household purses (`Systems.Spending`). Their money is added to the stand-in's demand at the price they face (so they share its place in the share-out, its caps and its pops subsidy) and they pay from the purses; the generator takes their first month's demand out of `StandInBase` (`TestWorldGenerator.SeedHouseholds`), which keeps only what pops don't buy (the state, investment and exports). That remainder still pays from nowhere, and the pops subsidy on it is charged to the budget like the households' part. Where households want more than the stand-in took, the producers were grown first, so no market starts short.
- **Remove when:** the real buyers arrive. Shrink it as each does: pops (M3, done in 3.3a), investment and capital spending (M4), state procurement (M6), exports (M8). Delete it when the last does.
- **How:** remove `StandInBase`, its demand in `Markets`, and its sizing in the generator; bump the save version.

### SG-013: fixed stock rules

- **Where:** `Production.InputStockDays` and `Production.StockAdjustmentDays` in `src/Sim.Core/Systems/Production.cs` (tagged).
- **Why:** the spec has each corporation set an input stock policy per input from 10 days (just in time) to 60 (just in case), with a disruption memory (section 16), but corporation decisions arrive in M4 and the resilience work later. Until then every establishment aims at 10 days. Separately, the spec counts inventory in market supply (9.4) without saying how fast a seller offers it; offering a 30-day stock at once would swamp a market that balances day to day, so buyers close a tenth of their gap to target a day and sellers offer a tenth of carried stock a day. Both numbers are test values, not spec.
- **Remove when:** corporations set stock policies (M4 or the resilience work), and the offer rate is settled with markup pricing (M2.3) or in a design session.
- **How:** replace `InputStockDays` with a per-corporation, per-input policy (a spec field) and revisit `StockAdjustmentDays`.

### SG-015: a benchmark good's regional basis has no transport or tariff term

- **Where:** `Markets.BasisRule` in `src/Sim.Core/Systems/Markets.cs` (tagged).
- **Why:** spec 9.2's basis is transport cost from the cheapest supplier + tariffs + a shortage term. Goods don't move between regions until trade (M8), and the test world gives every region its own producers of what it uses (M2.1a), so the cheapest supplier is local and transport is zero; tariffs need trade. The plan's "transport term from test-data distances" was dropped: it would be route data M8 replaces, with no flows to use it. Only the shortage term runs, so a region short of a benchmark good can price only 50% above the world price. And with no trade to close regional gaps, the world gap counts unmet demand no other region can serve: on seed 123456789, one region short of livestock (91% of its use) lifts the world livestock price to 2× reference over five years, until the other regions' bases reach −50% and hold their own prices near reference. Balanced seeds (2037, 99) don't show it.
- **Remove when:** M8 (trade flows and routes).
- **How:** add the delivered-cost and tariff terms to the basis from SPEC-009's flows.

### SG-016: a placeholder cost of capital (WACC 8%)

- **Where:** `Pricing.Wacc` in `src/Sim.Core/Systems/Pricing.cs` (tagged).
- **Why:** markup pricing's unit cost includes WACC × capital (spec 9.3), and WACC comes from loan rates, bond yields and the equity index (spec 10, M4), none of which exist yet. 8% is a placeholder, not a spec number.
- **Remove when:** M4 (corporations and money).
- **How:** read each corporation's WACC from its funding costs.

### SG-017: markup pricing terms that wait for later systems

- **Where:** `Pricing` in `src/Sim.Core/Systems/Pricing.cs` (tagged).
- **Why:** spec 9.3's markup has parts whose inputs don't exist yet:
  - **Intangible intensity is 0** (intangible capital arrives in M4).
  - **Expected inflation is taken as under 4% a year**, so the 2%-a-month limit always applies (inflation expectations arrive in M6).
  - **A seller priced 10% above the regional average loses no buyers.** With one corporation per industry per nation, sellers only compete across nations in shared regions; named corporations (M4) are where the rule matters. Sellers keep selling in proportion to their offers.
  - **The unit cost is today's**, worked out from current prices on pricing day, not last month's average, which would need cost and output accumulators the spec doesn't name.
- **Remove when:** each item's system arrives: M4 (HHI with named corporations, intangibles, buyer shares), M6 (inflation expectations).
- **How:** add each term in `Pricing.TargetPrice` and `MoveToward`'s limit, and a buyer-share weight in `Markets` settlement.

### SG-018: the planned regime allocates like the state-guided one, and the priority list's proxies

- **Where:** `AllocationRegime.Planned` in `src/Sim.Core/Stores/NationStore.cs`; the `priority` column of `data/buildings.csv` (tagged in its comments).
- **Why:** under a planned regime the state sets prices and a full priority order for every good (spec 9.7). No nation starts planned and nothing can switch regime yet (reforms, M6), so it is allocated like a state-guided nation (priority list first) and its prices still move. The default priority list names "state-owned establishments", and state ownership doesn't exist until share registers (M4); government offices stand in for them.
- **Remove when:** regime reforms and price controls exist (M2.5 price levers, M6 reforms), and state ownership (M4).
- **How:** give planned nations a full priority order and fixed prices; put state-owned establishments on the list by ownership.

### SG-019: made-to-order goods are rationed, not queued

- **Where:** `Markets.AllocateShortages` in `src/Sim.Core/Systems/Markets.cs`.
- **Why:** spec 9.4 replaces rationing with order backlogs (lead times of 6–36 months) for aircraft, ships, chip tools, armoured vehicles, military aircraft, missiles and naval vessels. Their buyers today are only fabs' chip-tool upkeep, a few makers buying their own outputs, and the stand-in; the real buyers (investment, M4, and state procurement, M6) don't exist yet. Plan step 2.2's backlogs move to M4/M6 (decided 2026-12-14).
- **Remove when:** investment (M4) or state procurement (M6), whichever comes first.
- **How:** an order queue per made-to-order market (the spec's `Establishment.Backlog`), filled in order, with the backlog raising the quoted price.

### SG-020: contract shares fixed by good

- **Where:** `Contracts.Share` in `src/Sim.Core/Systems/Contracts.cs` (tagged).
- **Why:** each corporation chooses how much of each input it buys under contract (spec 9.7, a corporation field). Until corporations make decisions (M4), every establishment contracts the spec's defaults: 30% of commodities (benchmark-priced goods), 70% of everything else.
- **Remove when:** M4 (corporations decide).
- **How:** a contract share per corporation and input, set with its inventory policy.

### SG-021: services layer pieces waiting for later systems

- **Where:** `Systems.Services` in `src/Sim.Core/Systems/Services.cs` (tagged).
- **Why:** spec 4.2's layer leans on systems that don't exist yet:
  - **Outcomes** (death rate and sick share, education mobility, productivity and WACC from software, finance and business services, retail's share of goods reaching buyers, life satisfaction, build speed, admin capacity) are not applied: their consumers come in M3 (pops), M4 (corporations, investment) and M6 (administration). Quality and the served share are computed and stored for them.
  - ~~**Mixed provision**~~ closed 2026-12-28 by step 3.3c (SPEC-039): paying buyers are served first, and pops who can afford it buy their waiting public use privately.
  - **Staff education index** in quality is 1 (the 2037 OECD average) until staffing tracks education (M3). (The staff and compute terms follow SPEC-028 since 2026-12-16.)
  - **Digital trade** (business, finance, software) clears as one pool per region, free; the spec's 3% cost per lot, telecom capacity and digital trade policy, and trade between regions, wait for M8.
  - **Finance demand** from loans and fund assets (spec 10.5) and the state's demand (public provision, administration, construction) wait for M5 and M6; the stand-in buyer stands in for pops and the state (SG-012), and the public part is paid from nowhere.
- **Remove when:** each piece with its system (M3, M4, M5, M6, M8).
- **How:** apply each outcome where its consumer lands; split mixed provision by pops' budgets; replace the index and terms; route digital trade through M8's telecom links.

### SG-022: policies applied in full at once (paid from the budget since 3.2)

- **Where:** `Nations.PolicyCost` and `Nations.FloorCost` in `src/Sim.Core/Stores/NationStore.cs`, the floor payments and storage in `Systems.Markets` (`MarketFloors.cs`), the subsidy payments in `Systems.Markets` (`BuyerPurchases`, `RecordPopsSubsidies`, `SellerPayments`) and the commands' apply in `src/Sim.Core/Commands/CommandProcessor.cs`. All tagged.
- **Why:** the user decided (2026-12-14) that until state budgets (M6) subsidies and support buying are paid from nowhere, with each nation's daily cost per policy recorded so the spec's "every policy shows its budget cost" holds now. The spec also makes policies depend on administration and friction, which have no system yet: each subsidy programme is an admin burden (500 AP, spec 5.6), applies only at the nation's admin coverage share with the newest failing first, and takes 1 + 6F months to reach full effect (5.10). None of that applies yet: a command takes full effect the next day. The pops subsidy's cost is only recorded, because the stand-in buyer it acts through is paid from nowhere anyway (SG-012).
- **Remove when:** M6 brings state budgets, admin capacity and friction.
- **Since step 3.2 (2026-12-17):** `Systems.NationBudgets` charges producer and firm consumer subsidies and floor costs to `Nations.Budget` each day, so they are no longer from nowhere. Since 3.3a the pops consumer subsidy is charged too (households pay the subsidised price from their purses). The stockpile's storage is charged but paid to no one, a small sink.
- **How:** charge the pops subsidy once pops buy (3.3); pay storage to a provider; add each programme to the admin burden; scale each subsidy by coverage (newest first) and ramp it in over the policy lag, holding the pending rate as state on the nation.

### SG-023: price caps without black markets or contract exits

- **Where:** `Systems.Markets` caps (`src/Sim.Core/Systems/MarketCaps.cs`, tagged).
- **Why:** SPEC-023 (2026-12-14) left three parts of a cap for later; electricity was done 2026-12-15, two remain. **Black market:** under a binding cap, an off-book share of the capped nation's supply, min(0.25, 0.5 (P_uncapped ÷ cap − 1)) × (1 − 0.5 min(c, 1)) × (1 + F), sells at the uncapped price, untaxed; it needs admin coverage c and friction F (M6), so there is none, and caps work perfectly. **Contract exits:** a seller may end a contract the cap undercuts at its next renewal; contracts here roll on with no renewal decision, so sellers never end one. (**Electricity**, done 2026-12-15: the same sub-market runs inside `Markets.AllocateNetworks`, with a network's producers' own draws in the contracts' place.)
- **Remove when:** M6 (admin coverage and friction) for the black market; corporations' contract decisions (M4) for exits.
- **How:** move the off-book share of the capped nation's domestic supply to the rest of the region at the market price (untaxed once taxes exist); let sellers drop contracts whose price the cap undercuts.

### SG-024: a stockpile with no targets or releases

- **Where:** `Nations.Stockpile` in `src/Sim.Core/Stores/NationStore.cs` and `Systems.Markets` floors (`src/Sim.Core/Systems/MarketFloors.cs`). Tagged.
- **Why:** spec 9.6 gives each strategic good a stockpile target (0–180 days of national consumption), buying at ≤ 1.0× reference from surplus (≤ 10% of regional supply a day), releasing at ≥ 1.5× reference (≤ 1/30 of the stock a day), and manual release by command. The user decided (2026-12-14) that 2.5c builds only the floor's support buying into the stockpile, with targets and release later. So the stockpile only grows, is never sold (so an intervention floor's price that overshoots the floor, as grain's does when the region stays short and its basis climbs to the +½ world price clamp, isn't pulled back by releases at ≥ 1.5× reference), and storage (0.1% of value a month, valued at reference prices) is paid from nowhere. Its admin burden (200 AP per good, spec 5.6) waits for administration (M6).
- **Remove when:** the stockpile step (targets, release and the `SetStockpileTarget` and release commands), and M6 for the budget and admin burden.
- **How:** add targets and a release pass as supply in clearing; buy toward the target from surplus after the floor's buying; charge storage to the budget.

### SG-025: the test world calibrated to fixed targets

- **Where:** `src/Sim.Core/TestWorldCalibration.cs` (`TestWorldGenerator.Calibrate`, its targets and its filler products), called from `TestWorldGenerator.GenerateEstablishments`. Tagged.
- **Why:** plan step 3.0, option A (the user left the option to Claude, 2026-12-17). Random placement sized by population employed 16% of the world's people, and once pops pay for what they buy (M3.3) most couldn't. The generator now solves the world backward from targets: 90% of each pop's labour force employed (about 44% of the population, the World Bank's world figure), wages scaled per nation to 55% of value added (OECD compensation ~53%), capitalists paid half of profit (D5); producers sized to pops' spending by the household rule (`Systems.Households`) plus firms' use; capital goods, military goods, construction and administration sized to fill the remaining jobs (investment, the state and exports, M4, M6 and M8); each state's occupations reshaped to its jobs. Measured on seeds 2037, 99 and 123456789: 44% employed, 55% labour share, 55% of jobs in services (world 51%), household spending 60% of value added (world ~57% of GDP), nothing short on day 1, no price moving more than 30% over an unshocked year. The world is richer than the real 2037 one ($280tn of value added against $150–200tn of GDP) because the recipes make about twice today's value added per worker. The targets and the filler list are test values; occupation sizes are outputs of the calibration, not data.
- **Since step 3.3a (2026-12-17):** `TestWorldHouseholds.cs` (`SeedHouseholds`) starts the pops spending: incomes from one day of the real systems on a copy of the world (taxes, benefits, pensions and the profit payout included), deposits of 6 months of income (*estimate*; US household deposits are about 10 months of disposable income), and each state's first monthly budget; then four passes regrow producers to that demand (the calibration's settling steps, the filler giving way on all but the last), and the stand-in loses the households' part. Seeds 2037, 99 and 123456789: nothing short on day 1 and no service row waiting.
- **Remove when:** the real 2037 start state (SPEC-016) provides population, employment, wages and capacity from data.
- **How:** delete `TestWorldCalibration.cs` and its call, or keep it only for generated test worlds.
- **Also (step 3.4a):** the calibration staffs establishments at once (`Staffing.FillAtOnce`, the old SG-010 hiring pass), from each pop's labour force at its status shares (working age × (1 − not seeking)); the running sim hires through `Systems.Labour`. The test world's working share was raised from 0.45–0.55 to 0.58–0.68 (real working-age shares are near 65%) so that spec 8.2's 20–26% not seeking leaves about the same labour force (decided by the user 2026-12-17).

### SG-026: one matching efficiency for every labour market

- **Where:** `Labour.MatchingEfficiency` in `src/Sim.Core/Systems/Labour.cs` (tagged).
- **Why:** spec 8.3 sets m = 0.6, raised by job-search services and platforms and lowered by education-job mismatch, with no numbers for either.
- **Remove when:** a spec gives the modifiers (platform corporations arrive in M4).
- **How:** compute m per state and occupation from the modifiers.

### SG-027: staff above target lose their jobs at once

- **Where:** `Staffing.WeeklyState` in `src/Sim.Core/Systems/Staffing.cs` (tagged).
- **Why:** step 3.4a builds matching before layoffs. Until 3.4b, an establishment whose target falls (automation, lost capital) releases the excess the same week, by headcount across the pops holding those jobs, with no severance and no regard to who was hired last.
- **Remove when:** step 3.4b (layoffs: 10% of staff a week, last hired first, union halving, severance).
- **How:** replace the release with 3.4b's layoff rule.

### SG-028: no gig work

- **Where:** `TestWorldGenerator.MajorStatusShares` in `src/Sim.Core/TestWorldGenerator.cs` (tagged).
- **Why:** gig and platform work needs platform corporations (M4, plan step 3.4). Spec 8.2's starting gig shares (US 5%, Europe 3%, China 10%, Russia 3%) are counted as formal work, and nobody moves into gig work.
- **Remove when:** platform corporations (M4).
- **How:** start from the spec's gig shares and let people losing formal jobs move into gig work.

### SG-030: taxes collected in full (no collection efficiency)

- **Where:** `Systems.Incomes` (`src/Sim.Core/Systems/Incomes.cs`), tagged.
- **Why:** spec 13.1 scales every tax by collection efficiency = (1 − 0.5 × (1 − admin coverage)) × compliance, with friction lowering compliance (5.10). Admin coverage and friction arrive with M6, so collection efficiency is 1: payroll and income tax are collected at their compliance by employment status alone.
- **Narrowed 2026-12-17 (step 3.4a):** benefits go only to `Pops.Unemployed` still within `Nations.BenefitMonths` (read from each pop's average spell, `Labour.ShareWithin`); payroll tax falls on formal wages only; income tax is scaled by each status's compliance (`data/employment_statuses.csv`: formal 100%, self-employed 70%, gig 30%, informal 0%).
- **Remove when:** M6 (admin coverage, friction).
- **How:** multiply each tax by the nation's collection efficiency.

### SG-031: durables credited as ordered, with no deferral

- **Where:** `Systems.Spending` (`src/Sim.Core/Systems/Spending.cs`), tagged.
- **Why:** spec 7.3's stocks gain what each pop budgets to buy on its monthly day, after any cut for short deposits. Where a market then fills only part of the purse's order, the money comes back (the purse's leftover, refunded by contribution) but the stock keeps the full purchase, so a durables shortage builds no pent-up demand. Crediting what was delivered would need the purse's fill per product, which isn't kept (a new field). Deferral (7.3's second rule) is not built: it needs credit confidence (M4), real income (the CPI, 3.5) and a slope the spec doesn't give (SPEC-037).
- **Remove when:** SPEC-037 is settled (deferral); a durables shortage that matters (fill per product).
- **How:** deferral by SPEC-037's answer; for deliveries, keep the purse's paid share per state and durable and credit stocks by it at the next monthly day.

## Known limits

- **Savings have no sink until M4 (step 3.3a).** Pops save at their occupations' rates into deposits, and nothing lends or invests them yet (banks and investment are M4–M5), so deposits grow from the start's 6 months of income to about 30 by year 10 (seed 2037). Spec 7.4's wealth effect (3% of deposits a year) turns that into demand, but capacity doesn't grow until M4, and markup goods are priced on cost rather than the gap. After 10 unshocked years 677 of 1,833 markets are short, against 1 on `main` before 3.3a (after 3.4a): housing everywhere by about 1.4% (rent demand rises about 1.3% a year against a stock that only wears down; the gap rule ignores gaps under 1%), and the consumer markup goods in every region by 3–8%; 6 markets under 90% fill. With the wealth effect off the same run ends with 10 short, none under 90%, so the purse plumbing isn't the cause. Revisit when M4 gives savings somewhere to go; capping or tuning the effect would be a new mechanic. Since 3.3b, durables amplify it: a rising durables budget raises each item's target stock by its life × as much, and pops close 20% of the gap a year, so after 10 years cars are 9% short on average (0.94 fill before 3.3b) and 8 regions' car markets fall just under 90% fill.
- **Monthly budgets per pop (step 3.3a).** `Spending.MonthlyState` runs the spending rule for every pop of a thirtieth of the states each day, over every product: a median of 1.63 ms a day on the dev machine (max 2.00), about 0.6 µs per pop. It grows with pops × products; SPEC-035's price weighting will add to it.
- **Daily taxes and transfers over every pop (step 3.2).** `Systems.Incomes` now also withholds income tax and pays benefits and pensions per pop each day: 1.07 ms a day on the dev machine (0.40 in 3.1). Benefits and pensions could be paid monthly per state (a thirtieth of the pops a day) if the daily budget tightens; `Pops.Income` would then need the transfers smoothed separately.
- **Moving people between pops must carry every per-pop field (step 3.4a).** A change of occupation is a move between pops (D1), done by `Labour.MovePeople`: deposits and income move per head, and education, working, retired and status shares are recomputed. A new per-pop field that belongs to people, such as money, debts or contributions, must be handled there too, or a move leaves it behind. Retraining and mobility (3.6) will reuse it. Since 3.3a it also moves `Pops.Contribution` per head, so the purse's refund follows the people who paid in; since 3.3b, `Pops.DurableStocks` per head.
- **Daily income loop over every pop (step 3.1).** `Systems.Incomes` visits all ~90,000 pops a day (0.40 ms on the dev machine), unlike the monthly pop jobs. Paying monthly would need a saved per-state wage accumulator. Revisit if the daily budget tightens.
- **A day's profit is the change in a corporation's cash (step 3.1).** That counts stock building as a loss and run-downs as gains (they even out over a year: the payout measured 1.000 × half of positive net profit on the test world). Once M4 adds investment, loans and share issues, cash change stops being profit, and the payout must use a profit figure instead.
These aren't stopgaps (nothing to remove), but they limit how far the current design scales. Revisit them when a feature runs into one.

- **Fixed corporation count.** Corporations are allocated once (one domestic sector corporation per building type per nation, D5). Named corporations (M4) and new ones founded in play need either spare rows or a layout decision. Establishments don't have this limit: every state has a row for every building type, idle until it has capital.
- **Service shortfalls don't stop production.** Firms buy service inputs (business services in recipes) and pay for what they're served; a shortfall acts through price, waiting and (once applied) outcomes, as spec 4.2 models it, not as a missing recipe input. If outcomes prove too weak a brake, firms' output could be limited too.
- **Network producers run on their own supply.** Power plants, data centres and telecom operators are never held back by a network shortage (Production's first pass runs them before networks are shared out, so supply is known). If a network can't cover even its producers' own draws, they buy only their grant and run in full anyway. Real grids do serve station load first, but a data centre in a blackout would need its own power; measured 2026-12-14 on seed 2037: network producers (power plants' own load, data centres, telecom operators) draw 12.9% of firms' electricity demand (up to 15.6% in a region) and 2.7% of compute, all served ahead of the priority list. Revisit if that share grows with data centres (the AI arc).
- **One contract price per input stock row.** Like asking prices, the spec's per-corporation `ContractPrice` is held per establishment and input (`Establishments.ContractPrice`); jointly owned establishments (M4) need a rule for whose contract applies.
- **One asking price per line row.** The spec's `Corporation.PriceByGoodRegion` is held per line row (`Establishments.Price`), because each establishment has one owner until M4. Establishments with up to 4 owners (M4) need a decision: whose price a jointly owned row sells at. `Pricing` also finds a domestic sector corporation's establishments from its id (nation × building type), which named corporations won't follow.
- **Fixed pop count.** Pops are stored contiguously by province with start/count ranges, so creating or removing pops (migration, births of new groups, assimilation splits) needs a layout decision: spare capacity per province, periodic compaction, or something else. Since M0.5 (D1) a province's identity groups are also fixed at generation: people move between a group's 9 occupation pops (sizes can reach zero), but a culture, language or religion not already present in a province cannot appear there until this is solved (migration, assimilation; M5 at the latest).
- **Hand-registered fields.** Each array appears in three places in its store (`src/Sim.Core/Stores/`): its declaration, its allocation in the constructor, and one line in the store's `VisitArrays` (which feeds the hash, the save and the load). Stores keep each system's fields together, so adding or removing a system touches its own store and one line in `SimStateFields.Visit`, not a shared list. `SaveTests.Visit_CoversEverySimStateField` and `StateHashTests.EveryField_AffectsTheHash` look inside every store and catch an array left out.
- **Hash cost grows with state size.** About 3.2 ms for the Phase 0 state (~3.5 MB). Hashing every tick for desync checks may need a cheaper or partial hash later.
- **One RNG stream.** Every system draws from the one `SimRandom`, so a new system that draws shifts all later draws. The same seed won't give the same game across code versions, only within one version. Never pin a test to a literal state hash; compare two runs instead.
- **Late commands are the caller's problem.** `CommandLog.Add` accepts any command in (tick, slot, sequence) order, including one stamped for a tick the sim has already run, which would never be applied. Phase 0 callers (tests, Bench) don't do that. `Sim.Net` must stamp commands for a future tick (the input delay) and reject late ones before logging them.
- **Loads check structure, not value ranges.** `SimStateLayout` rejects saves whose ranges or references are inconsistent, but a save with an absurd value (say militancy at the maximum `Fixed`) loads and then throws inside a tick. Saves come from our own code or the host, so this is acceptable for now. Add per-field range checks when saves can come from untrusted sources.
- **A compressed save takes about 50 ms.** That's half a tick's budget (raw: about 4 ms each way). Autosaves and hotjoin saves must run outside the tick, or on another thread working from a copy of the state.
- **Only Production decides who is active.** Production's first pass lists the establishments that aren't idle (`SimScratch.Active`, added 2026-12-14 for speed), and network allocation, Markets' demand and buyer settlement, and Services' firm loops walk only that list. Today only Production writes orders, so idle establishments never have any. A later system that makes an idle establishment buy (say a construction or stockpiling order before staff arrive) must add it to the list, or its orders are silently skipped.
- **The test world has 4 slots.** Slot id = nation id (SPEC-017), but the generator makes slots only for the 4 majors, so only they can issue commands; the other 46 nations have no slot until the AI phase gives every nation one.
- **Stagger balances states, not pops.** Weekly and monthly buckets each hold a fixed share of states, but states have different pop counts, so some days do more work than others.

## Resolved

### SG-010: staff hired straight from the state's labour force (resolved 2026-12-17)

- **Where:** `Staffing.WeeklyState` in `src/Sim.Core/Systems/Staffing.cs` (tagged).
- **Why:** the labour market (spec 8.3: vacancies, matching, wages, education eligibility, employment status) is M3. Until then each occupation's labour force in a state (size × working share) is shared among the state's establishments in proportion to their targets, capped at the target. No one moves between states, and wages don't affect who is hired.
- **Remove when:** M3's labour matching replaces the hiring pass.
- **How:** keep the target pass; replace the hiring pass with the M3 matcher.
- **Replaced by:** `Systems.Labour` (step 3.4a): monthly matching per state and job occupation, hires = min(V, A, ⌊0.6 √(A V)⌋), own occupation first, then qualified people from other occupations (moving up into a better-paid occupation's pop, or underemployed in their fallback job); `Pops.Unemployed`, `MonthsUnemployed`, `Underemployed`. The old pass survives as `Staffing.FillAtOnce` for building the test world only (SG-025).

### SG-011: wages reach no pop (resolved 2026-12-17)

- **Where:** `Production` in `src/Sim.Core/Systems/Production.cs` (tagged).
- **Why:** goods and housing go through markets since M2.1, networks since M2.4a and services since M2.4b, so every product now has a counterparty. Wages still leave the owners' cash but reach no pop until M3. D5's payout of 50% of profit to the nation's capitalist pops is deferred to M3 too, since pops have no deposits to receive it yet; corporations keep all profit meanwhile.
- **Remove when:** M3 (wages and the D5 payout paid to pops).
- **How:** pay wages into pops' deposits.
- **Replaced by:** `Systems.Incomes` (step 3.1), daily after services: each state's wages by occupation (recorded by Production in `Scratch.WagesPaid`) go to its pops by headcount employed (`Pops.Employed`, from Staffing), and each corporation pays half of a positive day's cash change to its home nation's capitalist pops by size, into `Pops.Deposits`; `Pops.Income` is the smoothed yearly rate.

### SG-006: debug command (resolved 2026-12-14)

- **Where:** `CommandType.DebugSetPopWealth` in `src/Sim.Core/Commands/CommandType.cs`, its factory in `Command.cs`, its cases in `CommandProcessor.cs`, and `tests/Sim.Tests/CommandTests.cs`, which uses it to test the command path. All tagged.
- **Why:** Phase 0 has no real player actions, but the command path (validation, ordering, apply, replay) needs a command to test with. It skips command authority (SPEC-010).
- **Remove when:** the first real command lands (Phase 1). Possibly keep it later as a developer console command, if that becomes a feature.
- **How:** rewrite `CommandTests` against the real command, then delete the enum value (leave its number unused, never reuse it), the factory and the processor cases.
- **Replaced by:** the first real commands in step 2.5a, `SetSubsidy` and `SetServicePublicShare`, with command authority (the slot must control a nation, and every target must be that nation's). `CommandTests`, `DeterminismTests` and `SaveTests` use them; `CommandType` value 1 is left unused.

### SG-003: placeholder benchmark (resolved 2026-12-12)

- **Was:** `tools/Bench/Program.cs` printed a placeholder line because there was no tick loop.
- **Replaced by:** the real budget benchmark (Phase 0 step 5), which runs N game years and reports tick times, allocation and bucket load.

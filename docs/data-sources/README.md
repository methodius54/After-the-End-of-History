# Data sources

Real-world data behind numbers in `data/*.csv` and the specs. Raw downloads go in `raw/`, which git ignores (some are over 50 MB); this file records what each one is, where it came from and what was taken from it, so the numbers can be checked or rebuilt. Small extracts of the rows actually used are committed beside this file.

When you add a source: put the download in `raw/` under a descriptive name, add a row to the table below, and, if a number in the game comes from it, say which number and how it was derived.

## Sources

| File in `raw/` | What it is | Where from | Used for |
| --- | --- | --- | --- |
| `oecd-value-added-by-activity-table6.csv` | OECD "Annual value added and its components by economic activity" (Table 6A, `DSD_NAMAIN10@DF_TABLE6`): output, intermediate consumption, gross value added, compensation of employees, by ISIC Rev. 4 activity, current prices, 2021–2025, 53 areas | OECD Data Explorer, downloaded 2026-12-17 | `quality_ref_use` (service shares of value added); labour share for M3's calibration. Extract: `oecd-value-added-2022-us-ea20.csv` (US and euro area, 2022, B1G, P1, D1) |
| `oecd-health-at-a-glance-2025.pdf` | OECD Health at a Glance 2025 | OECD | Healthcare use per head: 9.3% of GDP in 2024 (about $6,000 a head at PPP), less retail pharmaceuticals ($766 a head in 2023) |
| `oecd-education-at-a-glance-2025.pdf` | OECD Education at a Glance 2025 | OECD | Education use per head: 4.7% of GDP primary to tertiary (2022), plus 0.59% for ages 3–5 (indicator C1, C2) |
| `oecd-education-at-a-glance-2026-us-note.pdf` | Education at a Glance 2026, United States country note | OECD | Not used yet |
| `oecd-national-accounts-at-a-glance-2015.pdf` | OECD National Accounts at a Glance 2015 (2012 data) | OECD | Superseded by the Table 6A download; kept for reference |
| `worldbank-gdp-per-capita-NY.GDP.PCAP.CD.zip` | World Bank GDP per capita, current US$ (NY.GDP.PCAP.CD), all countries | World Bank WDI | OECD members' GDP per head: $48,882 in 2024 |

## Derived numbers

### `quality_ref_use` in `data/products.csv` (SPEC-028)

OECD-average use of each service per head, in lots ($1,000) a year: share of GDP × OECD GDP per head in 2037 ÷ $1,000. GDP per head is the World Bank's OECD-members figure for 2024, $48.9k, grown 1.5% a year real to 2037: $59.3k (the growth rate is an assumption).

Value-added shares are 2022, the mean of the US and the euro area (EA20), as shares of total gross value added (taxes on products are ignored, as in the earlier figures). The US/euro-area mean matches a_ref, which is the mean of US and European base automation.

| Category | Activities (ISIC Rev. 4) | US | EA20 | Mean | Lots a year |
| --- | --- | --- | --- | --- | --- |
| Retail and logistics | G, H | 14.63% | 16.39% | 15.51% | 9.2 |
| Business services | M, N | 12.32% | 12.08% | 12.20% | 7.2 |
| Finance | K | 7.75% | 4.40% | 6.08% | 3.6 |
| Software and digital | J less J61 (telecoms is a network product) | 5.75% | 4.25% | 5.00% | 3.0 |
| Leisure and hospitality | I, R | 3.74% | 3.76% | 3.75% | 2.2 |
| Construction | F | 4.42% | 5.24% | 4.83% | 2.9 |
| Administration | O | 7.85% | 6.43% | 7.14% | 4.2 |
| Healthcare | spending, not value added (above) | | | 8.1% of GDP | 4.8 |
| Education | spending, not value added (above) | | | 5.3% of GDP | 3.1 |

Healthcare and education use spending because it measures what is bought; their value added (US: Q86 6.0%, P 5.0%) leaves out purchased inputs.

**Known bias.** Value added leaves out what a service industry buys from others, so it understates the gross output a game lot stands for; gross output (also in the download) overstates it, because it counts purchases inside the same industry. For the US, output is 1.6–2× value added in these industries. A direct check would compare the staff these references imply with real employment by industry (see "Wanted" below).

### Labour share (for M3 step 3.0)

Compensation of employees ÷ gross value added, 2022: US 53.7%, euro area 52.8%. This excludes the self-employed's mixed income, so the full labour share is a few points higher, which supports the ~55% target proposed for the test world.

## Wanted

- OECD employment by economic activity (persons, ISIC Rev. 4, same detail as Table 6A), US and euro area: checks each category's staff reference against real staff per head.
- World Bank WDI (the bulk CSV covers all of these): employment to population (SL.EMP.TOTL.SP.ZS), labour force participation (SL.TLF.CACT.ZS), employment in services, industry and agriculture (SL.SRV.EMPL.ZS, SL.IND.EMPL.ZS, SL.AGR.EMPL.ZS), self-employment (SL.EMP.SELF.ZS), unemployment (SL.UEM.TOTL.ZS), population by age (SP.POP.0014.TO.ZS, SP.POP.1564.TO.ZS, SP.POP.65UP.TO.ZS), birth and death rates and fertility (SP.DYN.CBRT.IN, SP.DYN.CDRT.IN, SP.DYN.TFRT.IN), health spending (SH.XPD.CHEX.GD.ZS), education spending (SE.XPD.TOTL.GD.ZS), Gini (SI.POV.GINI).
- OECD: union density, minimum wage relative to median wage, household saving rates, net replacement rates of unemployment benefits; Pensions at a Glance (pension replacement rates). ILOSTAT: informal employment shares.
- UN World Population Prospects (SPEC-033).

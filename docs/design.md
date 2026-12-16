# After the End of History: game design document

Dec 12, 2026 · @S

## Vision and pillars

This is a multiplayer grand strategy and economic simulation set from 2037 to 2150, built around a United States in hard times and the powers that rise to challenge it. It is a geopolitical sandbox for about 8 players who negotiate, trade, coerce and fight over spheres of influence, scored on every metric rather than a win condition. The tone is grounded: everything starts from what is plausible in the 2020s and projects forward, with only light speculation late in the game. Touchstones are a modern Victoria II, Terra Invicta's internal power blocs, and Solar Nations' separate space maps; the game itself is original.

### Pillars

1. **Player agency above all.** Every system exists to give the player meaningful choices with legible consequences. Good choices are rewarded and bad ones are punished, visibly and in ways the player can trace back to the decision. Players should also be given a multitude of playstyles to choose from. Balance and success is derived from circumstance and interfacing with in-game mechanics: attempting to construct a supranational identity is a difficult and heavily resisted undertaking, but it is in the long-term very rewarding, while conversely sticking to nationalism is stable and simple. 
2. **Verisimilitude.** Outcomes should be plausible, not necessarily realistic. The material simulation itself, not hard-coded limits, keeps the world believable and prevents ahistorical end-games where nations blob in every direction. In conjunction the features of the military mechanics, nuclear proliferation help maintain a status quo.
3. **Players negotiate the world order.** Spheres, treaties, loans and security guarantees are the main game. Binding treaties give players things they can actually impose on each other.
4. **The economy is the engine.** Goods move physically through regional markets, money is modelled properly, and automation reshapes who works and who revolts. Military power, influence and stability all fall out of the economy.
5. **Identity is alive.** Pops assimilate, hybridise and migrate. Nations swallow neighbours and invent justifications, and supernations form over decades.
6. **Information-age conflict.** Wars run on sensors, kill chains, logistics and sabotage. Defence is favoured in some periods while attack is favored in others contingent on technology and countermeasures made to it, so limited wars for limited goals are the norm and total war is a costly choice.
7. **The world can break.** Eras are dynamic. A dysfunctional Earth slides into collapse ages where trade shrinks and research stalls.

### Design rules

- **Every mechanic must matter in play.** If a number does not change a decision a player makes within a few in-game years, cut it or fold it into something that does. This is the main lesson from Victoria II.
- **Depth through interaction, not through counters.** Prefer a few systems that feed each other over many isolated ones.
- **Readable cause and effect.** Every important value gets a tooltip breakdown and a map mode, so players can see why something happened.
- **The US is a strong start in a weak position.** It is not a fall of Rome. A competent player can reverse the decline.
- **Only possible majors are fully playable.** Minor nations exist as AI actors, sphere targets and sources of trouble. Detailed content (readouts, situations, leaders) goes only to nations that could plausibly become the dominating national community of a supernation.
- **Scope for one developer.** Every system has a simple first version that ships, with depth added later.

**War is the continuation of politics.** This is not a parallel HOI4. Diplomacy, the economy and domestic politics are what the player engages with for most of the game. War, in Clausewitz's sense, is politics by other means: occasional, bounded by political aims, and ended by negotiation. Limited wars for declared goals are the norm, and every war ends at a peace table.

**Pacing: peace first, war later.** As in Victoria II multiplayer, nobody starts a great-power war on day one without being coalitioned. 2037 opens in a relative lull held up by nuclear deterrence and the post-Soviet order, so the early game is dominated by diplomacy, with wars that are limited or fought by proxy. Over the game, technology erodes the reasons for peace, and the conditions for great-power and total war gradually return (see Deterrence stability under Warfare).

**Nations adapt to failure.** Today's munition shortfalls and failed campaigns (the Iran war, Ukraine's shell hunger) come from post-Cold War complacency, an "end of history" lull in which economies stopped being geared for war. That lull is ending. In the game, failure is a signal that nations respond to: shortages trigger massive manufacturing investment, defeats trigger military reform, and crises give rise to new policies, systems and ideologies. The world of 2037 should feel like it is waking up, and it gets more dynamic as material conditions change.

**The agency test.** Every mechanic must answer three questions before it goes in. If it cannot, it is cut or folded into one that can.

1. **Choice:** what decision does it give the player?
2. **Feedback:** where does the player see its effect (tooltip, map mode, readout, event)?
3. **Consequence:** what reward or punishment follows, and how soon?

### How the simulation prevents blobbing

Expansion is possible but costly, and it needs both a material basis and a narrative one. No single rule forbids conquest; many systems together make reckless expansion fail on its own terms.

| Brake | How it limits expansion |
| --- | --- |
| Defence-favoured war | Breakthroughs need large advantages in sensors, firepower and supply, so taking ground is slow and expensive |
| Limited war goals | Most wars are fought for a declared, capped goal; total war costs stability, economy and standing |
| Nuclear deterrence | Nuclear powers are nearly immune to invasion of their homeland |
| Occupation and insurgency | Holding hostile territory drains money, manpower and legitimacy, scaled by the occupier's capacity |
| Integration needs acceptance | Conquered provinces stay unintegrated until legitimacy and cultural acceptance are high enough; until then they produce little and revolt often |
| Overextension | Each unintegrated or distant region adds administrative and bureaucratic load, which slows policy and raises costs across the whole nation |
| Reach (*draft 2026-12-15*) | Territory beyond a nation's reach can't be integrated; backyard expansion is feasible, distant expeditionary conquest isn't, until technology extends reach |
| The supernation pipeline | Merging nations requires an identity narrative, pop support and elite support at every step, not just military victory |
| Coalition and sphere backlash | Aggression raises threat perception; neighbours and rival spheres form security blocs and sanctions against the aggressor |
| War exhaustion and elites | Long wars erode support from power blocs and the public, and can topple the government that started them |

However, all of these things can be mitigated and that is generally the point of the historical simulation: large national communities with standardized languages were a functional impossibility prior to modernization's "technological annihilation of space", where railways and complex instiutions of learning make standardization of language as well as nationality more regular. Similarly, an information age democracy attempting to adopt a supranational identity will suffer from bloat and will struggle, while if it embraces technology and new instiutions, it can overcome these barriers.

## Setting and 2037 start

There is one fixed start, 1 January 2037, to keep scope manageable. The start state is projected from real 2020s trends with heavy real-world detail: real countries, parties, institutions and conflicts, plus a fictional bridge from roughly 2026 to 2037. Real people appear only where they plausibly fit the 2037 setting (for example the Russian leader in the readout below); earlier figures such as Trump are historical footnotes. Everyone else, including every successor, is fictional.

### The world in 2037

- **United States:** sole hyperpower, still the largest economy and the issuer of the reserve currency. It is coming out of a deep recession caused by the 2028 energy crisis, with stagflation, very high debt and widespread institutional distrust. The two-party system holds, but identitarian-right and democratic-socialist blocs are rising inside it.
- **US bloc:** Japan and the European states sit inside the US sphere. Europe starts as separate tags with existing EU and NATO-like structures that can deepen or fracture.
- **Secondary powers:** China and Russia. They are strong enough to sphere their neighbours and contest US leadership, but not yet peers.
- **Rising and swing actors:** India, the Gulf states facing post-oil transition, Brazil, Turkey, Indonesia and others. Their rise is emergent, not scripted.
- **The rules-based order is fraying.** Great powers increasingly coerce or absorb weaker neighbours, through exploitative trade blocs or direct annexation.
- **Space:** a busy low Earth orbit and military satellites that most modern militaries depend on. Nobody lives on the Moon yet; at most there is a small US or Chinese research outpost.

### The road to 2037

The start state is the product of a decade of events, projected from the 2020s. Each one leaves a mark on the starting numbers.

| Period | Event | What it leaves at start |
| --- | --- | --- |
| Late 2020s | US politics swings hard after the Trump era: the radical left and the radical right each take turns in power, and each undoes the other's work | Low US legitimacy, policy whiplash, two strong radical blocs |
| 2028 | Global energy crisis | US stagflation and debt, European deindustrialisation, a Gulf windfall, a faster energy transition |
| 2029 | Ukraine war ends with Russia holding Donetsk and Luhansk | Russia a pariah in the West; Europe rearmed |
| Late 2020s to 2030s | Uneasy peace between the US and Iran after strikes on its nuclear programme | A tense Gulf and a fragile Strait of Hormuz |
| Early 2030s | China absorbs Taiwan | Chinese control of Taiwan's chip industry; Western suspicion of China |
| 2030s | China signs security pacts with friendly neighbours and builds heavy sway in Africa and Latin America | A rival sphere network to the US |
| 2030s | Russia integrates Kazakhstan through bilateral deals | Russian sway in Central Asia, contested by China |
| 2030s | Extreme wealth concentration; a small class of tech and finance owners gains outsized political power | Semi-oligarchic power blocs in the US and elsewhere |
| 2030s | Regional secession movements grow in the US | Active separatist movements with militancy in several US regions |
| 2030s | Early advances in bioinformatics and neural implants | First biotech and implant techs, a new field for tech competition |
| Throughout | Nations reach for larger identities to justify expansion | Supranationalist ideology already rising in several majors |

**Material lens.** None of these are scripted forward. Nations expand because their material conditions push them to, and they invent the justification afterwards. Every supernation path is possible; which ones form depends on economics, demographics and power, not on a written storyline.

### Difficulty

| Difficulty | Nations | Why |
| --- | --- | --- |
| Baseline | China | The West's problems, only milder; a clear path to the top |
| Moderate | Japan, the European states | Wealthy and stable, but squeezed between the US and China |
| Hard | United States, Saudi Arabia | Strongest start, but deep internal crisis and the most to lose. Saudi Arabia: oil money and little else, with a fragile prosperity-for-loyalty bargain |
| Hardest | Russia, India | Russia: isolation, a fragile leadership and a lost decade. India: the weakest foundations and the most ways to collapse |

### Sample nation readout: United States

The original readout, used as the model for every playable nation's intro.

> The United States is the world's largest single economy. It is also the world's sole "hyperpower", commanding a massive navy and military, with military bases dotting the planet.
>
> However, the United States in its present condition is underscored by deep internal turmoil. This is primarily because there is widespread instiutional distrust, with most citizenry feeling that they have no agency in the political system.
>
> In conjunction, with the energy crisis of 2028, the US is recovering from a deep recession and is wracked by a supermassive debt as well as stagflation. This has downgraded the median standard of living of the average American, further driving dissatisifcation with the present political establishment.
>
> While the political scene is still dominated by the Republican Party as well as the Democratic Party, the perceived failure of centre left and centre right candidates to alleviate the collapsing standard of living as well as widespread instiutional dysfunction has resulted in the rise of extremist blocs on both sides of the political aisle, with parts of the right taking on a more identitarian lean as well as forming open hostility to the previous neoconservative notion of international free trade, with a similar phenomenon occurring on the political left with the rise of democratic socialism as well as a similar rejection of the megacorporations that dominate the American economy and life.

Each readout should map to real starting mechanics. For the US: high institutional distrust (low legitimacy), stagflation (high inflation with low growth), high debt-to-GDP, falling median living standard, two growing radical blocs inside both main parties, a powerful oligarchic bloc of tech and finance owners, and regional secession movements with rising militancy in several regions. The text tells the player what is wrong; the numbers make it true.

### Sample nation readout: Russia

> While Russia technically won the so called "special military operation" in 2029, it came at the expense of its international standing, leaving it an isolated pariah state in the eyes of the Western world. War is costly, and it has cost the Russian people a decade of economic recovery and growth from their previous lows under the Soviet Union.
>
> Owing to the fact that Russia was able to seize Donetsk and Luhansk province, Putin was able to stave off internal dissent and was able to create a semi-stable post war Russia. However, his position having been revealed to be deeply precarious in the Wagner coup, is weak and is ripe to takeover and overthrow by anyone capable of wooing the army or intelligence agencies.
>
> Economically, Russia has entered something of a recovery. Having been accepted back into the international system following the slow erosion of the rules-based international order, it derives significant profit from oil. In conjunction, Russian high-tech manufacturing has entered something of a recovery with the brain drain being reduced. However, this is underscored by the fact that Russia missed over a decade of possible growth.

**Design role: the showcase for elite politics.** Russia is the country where power-bloc play matters most, in the Terra Invicta style. Starting mechanics that make the text true:

- **Three dominant power blocs:** the FSB (security services), the Army and the Oligarchs. Each holds enough clout to topple the government alone, and their exact balance at start is still to be set.
- **Fragile leadership and succession:** the current leader has low approval from the Army and FSB and a standing coup risk. A player (or a rival nation's covert operations) can court a bloc to replace him. The successors are fictional and appear through the leader succession mechanic (see Domestic politics), so which bloc is strong decides which kind of leader can take power.
- **Junior partner to China:** Russia starts in an awkward subordinate relationship with China (trade dependence, a lopsided sway balance) that it wants to escape. Breaking free is a natural early goal: diversify trade, rebuild ties with the West or the Global South, or out-grow the dependence.
- **Kazakhstan integration:** building on the real 2022 CSTO intervention, by 2037 Russia is gradually pulling Kazakhstan into its sphere through bilateral agreements. Kazakhstan starts as a Russian partner with rising sway, contested by China.
- **War legacy:** the Donetsk and Luhansk provinces held as owned territory with high militancy; a lingering sanctions sway penalty with the Western bloc; reduced manpower.
- **Economy:** oil and gas exports as the main revenue, so oil prices and the post-oil transition hit hard. High-tech manufacturing recovering, brain drain slowing. GDP sits about a decade below its pre-war trend.
- **Identity choice:** the Russian identity situation (Eurasian or European turn) is open from the start.

### Sample nation readout: China

> The People's Republic of China is the world's second largest economy and its largest manufacturer, producing the overwhelming share of the world's ships, batteries, solar panels and drones. It is the only nation capable of seriously contesting American hegemony, and in 2037 it stands closer to that goal than ever before.
>
> China faces many of the same problems as the West, but in milder form. Its population is shrinking and ageing, though more slowly than Japan's or Europe's. The energy crisis of 2028 struck the world's largest importer of oil and gas, but an enormous build-out of nuclear, solar and grid infrastructure had already left China less exposed than most, and the crisis only sped it up. The property collapse of the 2020s still weighs on household savings and local government finances, but the state has managed the fallout without a full crisis.
>
> In conjunction, American export controls on advanced semiconductors and artificial intelligence forced China into an expensive campaign of technological self-reliance. Domestic chipmaking has closed much of the gap, and while it still trails at the very frontier, the controls have done more to build Chinese industry than to stop it.
>
> Politically, the Communist Party remains firmly in control, and the country is stable. The reunification of Taiwan, completed in the early 2030s, stands as the Party's crowning achievement and has bolstered its legitimacy at home, even as it hardened Western suspicion abroad. With a post-war Russia now dependent on its markets as a junior partner, China has a clear path to surpassing the United States, provided its leadership keeps reforming rather than resting on its success.

**Design role: the baseline difficulty nation.** China is the reference point for difficulty. It has every problem the West has, only milder, so each challenge is real but solvable. A proactive player has a clear path to overtaking the US; a passive one can still slide into stagnation and, in the worst case, collapse.

- **Economy:** largest industrial base in the world, dominant in batteries, solar, drones and rare earth refining. Domestic consumption is still weak and local government debt is high, but both can be fixed with reform.
- **Demographics:** shrinking and ageing, but more slowly than Japan or Europe. Automation pays off well.
- **Energy:** still imports oil and gas, but the dependence is lower than for most, thanks to its nuclear, solar and grid build-out.
- **Tech:** under US export controls on chips and AI. A strong indigenous push is already well along, backed by heavy espionage.
- **Politics:** a stable one-party state with high legitimacy. Power blocs: Party machinery, the PLA, the security services and the state-owned enterprises, with private tech firms weaker than before. Revolution risk is low unless the economy stalls for years.
- **Territory:** Taiwan absorbed by the early 2030s. Its chip industry is now Chinese, which shapes world semiconductor trade at start. The South China Sea remains contested.
- **Sphere:** Russia as an uneasy junior partner; Central Asia, parts of Africa and Southeast Asia through finance and infrastructure loans. Kazakhstan is contested with Russia.

### Sample nation readout: Japan

> Japan remains one of the world's largest economies and the anchor of the American alliance system in the Pacific. Its industrial base, from precision machinery to robotics and advanced materials, remains among the most sophisticated on the planet.
>
> However, Japan is the oldest society in human history. Its population has fallen for nearly three decades, entire rural prefectures are emptying out, and a shrinking workforce must support an ever growing number of retirees. The energy crisis of 2028 was a severe blow to a nation that imports almost all of its fuel, forcing the restart of its nuclear fleet and deepening an already enormous public debt.
>
> In conjunction, Japan finds itself on the front line of a far more dangerous neighbourhood. With China pressing in the East China Sea and American commitment no longer taken for granted, Japan has moved further from its post-war pacifism than at any point since 1945, rebuilding a serious military and quietly debating whether it can still rely on the American umbrella.
>
> Politically, Japan is stable to a fault. The long dominance of a single conservative party has delivered continuity, but little appetite for the radical reforms a shrinking nation may require, and a slowly growing number of younger voters see no future in the system as it stands.

**Design role: the loyal ally who may not stay loyal.** Japan is the testbed for automation and demographic decline, and its choice to stay inside the US sphere or go its own way is one of the most important swing decisions in the game. Space is Japan's way out: its robotics, materials and launch industry gain the most from solar system expansion, and a booming space economy gives Japan the material basis to leave the US sphere.

- **Economy:** high-tech manufacturing, robotics leader, very high debt with low interest rates. Imports almost all energy and food.
- **Demographics:** the oldest population in the world. Labour shortage rather than unemployment, so automation helps Japan with little unrest. Immigration policy is the big domestic question.
- **Military:** strong navy and air force, growing missile and drone forces, no nuclear weapons, but the latent capability to build them.
- **Sphere:** a high-sway US partner at start. Its own small sphere in Southeast Asia through finance and investment.
- **Politics:** stable democracy with a dominant conservative party. Power blocs: the bureaucracy, industrial conglomerates, finance and a rising defence establishment.

### Sample readout: Europe

> Taken together, the nations of Europe form one of the largest economies on Earth, a single market of over four hundred million people and a regulatory superpower whose rules shape industries far beyond its borders. Yet Europe is not one nation, and in 2037 it is not quite sure what it wants to be.
>
> The war in Ukraine, which ended in 2029 with Russia holding Donetsk and Luhansk, shattered the illusion that war on the continent was a thing of the past. European states have rearmed on a scale unseen since the Cold War, with Poland and the Baltic states now fielding some of the most capable land forces in the West. However, this rearmament came on the back of the energy crisis of 2028, which struck a continent that had only just weaned itself off Russian gas, sending industrial energy prices soaring and driving much of Germany's heavy industry abroad.
>
> In conjunction, Europe remains deeply dependent on the United States for its security and on China for its batteries, solar panels and critical minerals, leaving it squeezed between two powers it cannot fully trust. Some argue the answer is a deeper union with a common army and common debt, while others argue it is a return to national sovereignty.
>
> Politically, the old centrist parties are in retreat across the continent. National-conservative movements govern or share power in several member states and are sceptical of further integration, while a smaller federalist camp argues that only a united Europe can survive in a world of great powers.

**Design role: the union that might happen.** Europe starts as separate tags inside the US sphere. Whether it federalises, splits into a two-speed bloc, or fragments is decided by players through the European federalisation situation.

- **Playable states:** Germany, France, Poland, Italy and the United Kingdom as possible majors. Smaller states are AI members of the union.
- **Union structures at start:** a single market and customs union, a shared currency for most members, and an alliance structure tied to the US. Each is a treaty that can deepen or be left.
- **Economy:** rich, high-tech and services-heavy but energy-poor. German industry hit by energy prices; France strong on nuclear.
- **Security:** high US sway. Rearmed eastern flank. France and the UK hold nuclear weapons.
- **Politics:** national-conservative and federalist movements both growing at the expense of the centre, pulling the union in opposite directions.

### Sample nation readout: India

> India is the world's most populous nation and, on paper, one of its fastest growing major economies. Courted by Washington, Moscow and the Gulf alike, it has made a doctrine of belonging to no one, buying Russian oil, American weapons and Gulf investment all at once.
>
> However, of all the nations with a claim to great power status, India stands on the weakest foundations. Its growth has never created enough jobs for the tens of millions of young people entering the workforce, and the first waves of white-collar automation now threaten the outsourcing and services industries that built its middle class. The energy crisis of 2028 drove up the cost of the imported oil its economy runs on, and rising heat and failing monsoons place growing strain on its farmers and its cities.
>
> In conjunction, India is a nation of deep internal rivalries. Tensions between religious communities, between the Hindi-speaking north and the states of the south, and between castes and ethnic groups run higher than at any point in decades, and the dominant Hindu-nationalist movement that reshaped national identity has deepened these divides as much as it has united its supporters. Beyond its borders, India faces a hostile China across a disputed Himalayan border and a nuclear-armed Pakistan to its west.
>
> Politically, India remains the world's largest democracy, but one in which the centre and the states pull against each other, and in which the question of whether India can hold together under strain is no longer unthinkable. If it can, its sheer size makes it a future superpower. If it cannot, it may come apart.

**Design role: the rags-to-riches pick.** India starts in the weakest position of all the possible powers, with more ways to collapse than any of them. It also has the largest potential: a player who holds it together and employs its young population can grow it into a superpower. The rise of a new power situation is most likely to fire for India.

- **Economy:** large, fast-growing, services-heavy. Manufacturing growing from supply chains leaving China. Energy importer.
- **Demographics:** young, large workforce. A demographic dividend if employed, a radicalisation risk if not. Brain drain toward the US and Europe.
- **Automation exposure:** high risk in IT services and back-office work, which collide directly with the jobs India needs.
- **Sphere:** non-aligned. Moderate sway from the US, Russia and the Gulf, none dominant. Regional influence over Nepal, Bhutan, Sri Lanka and the Indian Ocean, contested by China.
- **Politics:** federal democracy with strong regional parties. Religious and linguistic diversity make it a showcase for the culture and assimilation systems.
- **Climate:** among the most exposed nations to heat and monsoon failure.

Starting instability for India: high militancy in several regions, a religious and linguistic fracture that the culture system tracks, low cohesion between states, and an active secession risk if unrest stays high.

### Sample readout: the Gulf States

> The monarchies of the Persian Gulf, led by Saudi Arabia and the United Arab Emirates, emerged from the energy crisis of 2028 richer than ever. As oil and gas prices soared, their sovereign wealth funds swelled into some of the largest pools of capital on the planet, and Gulf money now flows into everything from European football clubs to American chip foundries to Indian infrastructure.
>
> However, the Gulf's rulers know that this windfall may be the last of its kind. The crisis accelerated the world's shift away from oil, and every new solar farm, electric vehicle and reactor brings closer the day when their main export loses its value. Their response has been a race to diversify, pouring money into tourism, logistics, finance, data centres and artificial intelligence, with mixed results.
>
> In conjunction, the Gulf sits in one of the most volatile neighbourhoods on Earth. Iran, weakened but unbowed after years of sanctions and strikes on its nuclear programme, sits across the water, while the Strait of Hormuz remains the single most important chokepoint for the world's energy supply. Long sheltered by American security guarantees, the Gulf states now hedge openly, buying Chinese technology, courting Russia on oil policy and building ties with India.
>
> Politically, the Gulf monarchies are stable and wealthy but absolute, governing young populations through a bargain of prosperity in exchange for obedience, a bargain that will be tested once the oil money begins to run dry.

**Design role: the bank with a deadline.** The Gulf is the main source of mobile capital in the game and the main test of the post-oil transition situation. It matters through money and energy, not through territory.

- **Playable:** Saudi Arabia as a possible major; the UAE, Qatar, Kuwait, Bahrain and Oman as AI actors.
- **Economy:** oil and gas revenue at a peak; very large sovereign wealth funds that can buy sway through finance in any nation. Diversification projects in data centres, logistics and finance.
- **Energy:** low-cost oil producers who hold the swing on world prices. Hormuz is a chokepoint that any war with Iran puts at risk.
- **Sphere:** US security partners that hedge with China, Russia and India. High-value targets for every major's sway.
- **Politics:** absolute monarchies with a prosperity-for-loyalty bargain. Low unrest while revenue is high, and sharp unrest when it falls, through the authoritarian pressure-valve rules.
- **Labour:** a large migrant workforce from South Asia, which links the Gulf to India's migration and remittance flows.

## Time, eras and the tick

The game runs on a daily tick from 2037 to 2150, about 41,000 days. Fast systems update daily and heavy systems run on staggered schedules, which keeps a tick inside a 100 ms budget at top speed.

### Tick schedule

| System | Frequency | Why |
| --- | --- | --- |
| Combat, logistics flows, movement, orbital interdiction | Daily | Players watch these move |
| Market prices, trade route flows | Daily | Prices must react to blockades and shocks |
| Pop needs, employment, wages, politics | Weekly | Smooth enough, 7x cheaper |
| Migration, assimilation, demographics, ideology drift | Monthly | Slow processes by nature |
| Elections, era checks, sphere recalculation, central bank decisions | Monthly or quarterly | Strategic layer |
| Climate, long-run tech diffusion | Yearly | Background drift |

Weekly and monthly jobs are split into buckets by state id, so each day processes 1/7 or 1/30 of the world instead of the whole world on one day. This avoids lag spikes on the first of the month.

### Session length

At top speed (about 10 days per second) a full game is about 70 minutes of pure simulation. At a typical multiplayer pace of 2 to 3 days per second it is 4 to 6 hours, or about three sessions of play.

### Eras

Eras (ages) are global states that change modifiers, unlock tech branches and shift pop expectations. An age begins when enough of its key technologies exist worldwide, not on a date. Decided 2026-12-14: ages come in two tiers.

**Early tier, the Information Age (every game completes it).** Its ages can arrive in any order or overlap; the tier is complete when each has begun. Biotech is optional: if it hasn't begun when the others have, it becomes a late-tier candidate.

| Age | Rough trigger | Main effects |
| --- | --- | --- |
| Late Information Age | Start | Drones, cyber, early automation, oil still central |
| Second Space Race | Reusable heavy lift plus lunar industry techs held by 2 or more majors | Lunar outposts profitable, orbital militarisation |
| Fourth Industrial Revolution | General-purpose robotics plus advanced AI widespread | White- and blue-collar automation accelerates, labour unrest peaks |
| Early Fusion Age | Commercial fusion held by 2 or more majors | Energy prices collapse, tritium becomes strategic, petrostates face crisis |
| Biotech Age (optional) | Gene therapy, implants and life extension widespread | Longer working lives, enhancement divides pops, new ethics movements |

**Late tier, the Interstellar Civilizational era (2–3 per game).** It opens only once the early tier is complete. Each late age shows a visible leaning score during the early tier, driven by world state (key techs held, resources exploited, launch cost, which powers lead and what they prioritise), not a script. When the early tier completes, the top 2–3 become this game's late ages and the rest close. Interstellar can only be the last age.

| Age | Leans toward it | Main effects |
| --- | --- | --- |
| Automation Age | Robotics and AI lead, strong parallel-economy policies | Most labour automated; politics centres on ownership and distribution of output |
| Cislunar Age | Lunar industry, orbital manufacturing, low launch cost | Earth–Moon economy integrates; orbital chokepoints become the main strategic map |
| Mature Fusion Age | Fusion spread, tritium and helium-3 supply | Near-free energy, fusion drives, Mars-scale industry viable |
| Biotech Age (if not early) | Biotech leaders, demographic pressure | As the early Biotech Age, plus engineered pops and longevity politics |
| Interstellar Age | Fusion drives, Mars settlement, very low launch cost | Probes and generation ships toward Alpha Centauri at most; always the last age |

Launch cost per kilogram drives ages in both tiers (it is already a global value in the Phase 1 trade hooks): it falls with reusable rockets, then orbital refuelling, then (very late) space elevators, and each drop opens new colony and industry options. The first viable Mars settlement, possible only in the Second Space Race or later, is a prestige marker that counts toward later triggers.

**Outside the tiers:** collapse ages (below) pause tier progress until recovery; the **Fragmented Age** (hardened trade blocs) slows progress and ends when cross-bloc trade recovers.

**Implementation note:** no era code or data until the eras milestone. Era state will be global and a pure function of sim state (current tier, which early ages have begun, one leaning score per late age), so it must stay deterministic and be saved. Its inputs are things Phase 1 already tracks or hooks: key techs held, resources exploited, launch cost per kg and automation share.

### Collapse ages

A global **World Stability Index** tracks trade volume, number of active wars, nuclear use, failed states and the share of pops in radical movements. If it falls below a threshold for long enough, the world enters a collapse age.

- Global trade route capacity falls and tariffs effectively rise for everyone.
- Research investment returns drop and tech diffusion slows sharply.
- Neo-luddite and nationalist movements grow; revolutions become more likely.
- Excessive nuclear use triggers a collapse age directly.

**Collapse needs several shocks at once.** A globalised economy absorbs a regional crisis: trade reroutes and other markets pick up the slack. A collapse age only begins when several shocks converge, for example sustained world GDP decline, trade wars that shrink international trade, and an energy crisis at the same time. The index weights these so that no single factor can trigger collapse on its own, except excessive nuclear use.

**Collapse event chain.** Converging shocks are linked as a chain of events, where each raises the chance of the next: undersea cable cuts disrupt trade and finance, a weak nation defaults, its default spreads through creditors, and a grid failure in a stressed economy follows. Players can break the chain at any link, by repairing, bailing out or stabilising, which gives cooperation a concrete purpose.

Collapse ages end when the index recovers. Recovery is slow, so the world does not bounce in and out. Because instability feeds instability, a collapse age is a spiral that players must actively work together to escape.

## Map and world

Earth uses a three-level hierarchy of about 2,500 to 3,500 land provinces, grouped into states and regions, plus sea zones and orbital zones. The Moon is a separate map. Province size follows population and economic density, so the Rhine and the Yangtze delta get small provinces and Siberia gets large ones.

| Level | Count (approx.) | Holds | Player acts here |
| --- | --- | --- | --- |
| Province | 3,000 | Pops, buildings, terrain, infrastructure, climate zone | Rarely: only for military targeting and special projects |
| State | 400 to 600 | Owner, market link, policies, building queue, grid node | Most economic and administrative decisions |
| Region | 60 to 100 | Culture area, claims, trade hub, theatre boundaries | Claims, supernation formation, war theatres |
| Sea zone | 150 to 250 | Trade lanes, naval presence, chokepoints | Naval posture, interdiction |
| Orbital zone | 4 to 6 (LEO, MEO, GEO, cislunar, lunar orbit, Lagrange points) | Satellites, fleets, traffic | Space posture, ASAT, interdiction |

**Why states are the main level:** players build and set policy per state, not per province. This cuts micromanagement by roughly 6x while keeping province detail for pops, culture spread and combat.

### Map modes

Map modes are a pillar, not a garnish. Each major system gets one, with a tooltip breakdown on hover.

- Political, spheres, security blocs, federations
- Culture, language, religion, assimilation pressure, hybrid cultures
- Ideology, unrest, radicalism, power bloc support
- Market regions, trade routes and flows, prices per good, tariffs and sanctions
- Energy grid, compute and data centres, automation level, unemployment
- Sensor coverage, satellite coverage, theatre posture, supply
- Migration flows, population density, age structure
- Climate (Koppen), climate damage, displacement
- Terrain with realistic rendering for eye candy

The Moon map works the same way at a smaller scale: about 60 to 120 sites (craters, polar ice regions, maria), with outposts that grow into colonies.

### Map and starting data

- **Borders:** province and state borders built from public map data such as [Natural Earth](https://www.naturalearthdata.com/).
- **Starting population, GDP and language:** from public UN and World Bank datasets, projected forward to 2037 using published long-range forecasts.
- A build-time scenario compiler turns these sources plus hand-written design data into the binary start state.

## Population and culture

Pops are groups of people in a province sharing a type, culture, language, religion and age band. Expect about 90,000 pop groups worldwide at start (3,000 provinces with about 30 each). Pops supply labour, consume goods, vote or riot, migrate, and slowly change identity. This fixes Victoria II's static populations.

### Pop attributes

| Attribute | Values | Drives |
| --- | --- | --- |
| Type (job class) | See below | Wages, needs, ideology leanings, automation exposure |
| Culture | Nation-level cultures plus emergent hybrids | Assimilation, claims, supernation eligibility, unrest under foreign rule |
| Language | Separate from culture | Assimilation speed, media reach, education cost, migration choice |
| Religion | Major faiths plus secular | Ideology modifiers, cohesion, foreign influence |
| Age band | Young, working, retired | Labour supply, pensions, healthcare demand, conscription |
| Education | Low, mid, high | Which jobs a pop can take, retraining cost, brain drain |
| Wealth, militancy, consciousness | 0 to 10 scales | Consumption tier, unrest, political engagement |

### Pop types

Kept to nine so each type has a distinct role in play.

- **Labourers:** unskilled manual work. Most exposed to physical automation early.
- **Skilled workers:** trades, machinists, logistics. Exposed later, needed to run automated plants.
- **Service workers:** retail, care, hospitality. Large share of modern economies; care work resists automation.
- **Professionals:** office, legal, finance, admin. Exposed to white-collar AI automation.
- **Technologists:** engineers, researchers, AI and robotics specialists. Drive research, scarce and mobile.
- **Officials:** bureaucrats and security services. Administrative capacity and state control.
- **Military:** professional armed forces. Shrinks as automation grows.
- **Capitalists:** owners and investors. Fund private construction and shape policy through power blocs.
- **Farmers:** agriculture and extraction in rural provinces.

Unemployed pops keep their type but draw welfare or nothing, and their militancy rises. Retraining moves a pop to another type at a cost in time and education spending.

**Displaced professionals.** When white-collar automation removes professional jobs, those pops become displaced professionals: educated, previously well-off, and now falling. They are the most volatile class in the game. They organise well, they radicalise in both directions (democratic socialist or identitarian right), and they supply the leaders of new movements. Retraining or an automation dividend calms them; ignoring them breeds revolutionaries.

**Cost of living.** Each pop has a simple cost-of-living index, driven mainly by housing and energy prices in its province. Prosperous cities with high costs breed discontent even when wages are high, which is one of the main real-world sources of radicalisation.

### Assimilation and hybrid cultures

Assimilation is diffusive. Each month, a minority pop in a province shifts a small share toward the dominant culture or language. The rate depends on:

- **National ethos:** assimilationist states push harder; civic-pluralist and supranational states push less on culture but still push the lingua franca.
- **Local density:** the larger the minority's share of the province and its neighbours, the slower it assimilates. Hispanic pops in the Northeast assimilate faster than those on the border.
- **Media and education reach:** schooling language, national media penetration.
- **Contact:** urbanisation, intermarriage proxy (mixed provinces), migration flows.
- **Imposition:** a core culture can force language and culture through policy, raising assimilation and unrest together (Soviet Russification, Tibet and Xinjiang as models).

**Hybridisation.** When a minority holds a large enough share in a region (for example above 30%) for long enough, and is not being absorbed, a hybrid culture can form. It keeps traits from both parents and may adopt the dominant lingua franca. Examples: Chicano in the US Southwest; a Hispanic-American culture with English as the language of commerce in the United States. Hybrid cultures can later become the core of a supernation, and generally speaking supernations are about unlike as a nation is to feudalistic cultures and systems of governance.

### Migration

Migration is modelled in detail because it decides how national communities form. Each month pops compare their province with reachable destinations using a weighted score:

- Wage and employment gap, living standard gap
- Shared language or culture, existing diaspora
- Distance and border policy (open, points-based, closed, militarised)
- Push factors: war, repression, climate damage, collapse of local industry

Policies control legal flows; illegal migration happens when pressure exceeds border capacity. Brain drain pulls technologists and professionals toward high-wage, high-research nations, which is a direct cost to poorer nations' tech progress.

**Climate migration waves.** When climate damage passes thresholds in a region (heat, drought, crop failure, sea level), it releases migration waves toward stable, wealthy spheres. Arrivals speed up hybridisation where they settle in numbers, and trigger nativist backlash: identitarian ideology rises among host pops. Host nations choose between absorbing, filtering or blocking, and each choice has economic and political costs.

**Talent markets.** Technologists and professionals migrate toward high wages and personal freedom. Visa policy becomes a talent war between majors. Authoritarian states can pay retention costs (salaries, privileges, exit restrictions) to keep their engineers, while open democracies win talent but risk nativist backlash.

### Demographics

Birth and death rates depend on wealth, education, urbanisation, healthcare and religion. Age structure feeds the economy directly: ageing raises pension and healthcare costs and shrinks the labour force, which raises the payoff from automation. Young, growing nations have labour and conscripts to spare but need jobs, or their unemployed young pops radicalise.

### Augmentation

Bioinformatics and neural implants add an **augmentation** attribute to pops (none, basic, advanced), unlocked by biotech techs.

- Augmented pops are more productive, especially in technologist and professional jobs, and resist cognitive automation better.
- Augmentation costs money, so wealthy pops get it first. This opens a productivity and wealth gap between augmented and unaugmented pops.
- The gap becomes a new political axis: human-primacy and neo-luddite movements against augmentation, and techno-capitalists for it. Policies range from banning it, to regulating it, to subsidising it for everyone.
- Unaugmented pops in a highly augmented economy gain militancy, which links this to the automation and oligarchy problems.

## Economy

The economy is a workable model of 21st-century capitalism: regional markets linked by physical trade routes, real money with central banks and debt, and automation that changes who works. Goods must physically move, so spheres, sanctions, chokepoints and blockades all have real effects.

### The core loop

Production pays wages, wages become pop spending and savings, savings fund investment, and investment builds more production. The player shapes this loop mainly through policy, and reads it through prices and real-world-scale readouts.

1. **Goods chain tiers.** Raw goods (ore, crops, energy) become intermediates (steel, chips, chemicals), which become finished goods (vehicles, electronics, consumer goods). Services (finance, software, care, compute) sit on top. Each tier adds value, and the player's long-term job is moving the economy up the chain.
2. **Firms.** Buildings belong to firms with an owner (state, capitalists, multinational or co-op), a cash balance, wages and a profit motive. Firms expand, automate or close based on profit.
3. **Pop budgets.** Each pop splits its income across needs (food, housing, energy), comforts, luxuries and savings. Unmet needs drive unrest. Savings flow into banks and fund investment.
4. **Prices.** Supply and demand set prices in each regional market. Shortages raise prices and attract investment; gluts bankrupt firms. A price chart is the player's main diagnostic tool.
5. **Investment pool.** Savings, foreign capital and state budgets fund new firms. Interest rates set how much gets built, and capital flight drains the pool when stability or legitimacy drops.
6. **Business cycle.** Booms build up debt and overcapacity, and busts clear them. Central bank policy can soften or worsen the cycle, and a deep recession feeds legitimacy loss and ideological shifts.
7. **Labour market.** Wages come from labour supply and demand by skill tier. Unions and minimum wages raise the floor; migration and automation shift supply. This is where the displacement or augmentation choice bites.
8. **Fiscal levers.** Taxes on income, corporations, consumption, wealth and robots; spending on welfare, education, defence, infrastructure and R&D. A budget readout shows who pays and who benefits, so every tax choice has visible winners and losers among pops and power blocs.
9. **Trade balance and currency.** Deficits and surpluses move the exchange rate, which changes export competitiveness and import costs. Reserve-currency status lets the US run deficits others cannot, until it cannot.

**Industrial policy is the player's main verb set:** subsidies, tariffs, special economic zones, local-content rules, public R&D and nationalisation. Each one visibly helps or hurts specific firms, pops and blocs. Building state firms directly is possible but a fringe option, for planned economies and players who want it; for most players, policy is enough.

**Economic doctrines** bundle these levers into presets: free market, state capitalism, social market, planned, and automated socialism. Doctrines are not a fixed list. New ones are invented as material conditions change, through the same emergence system as ideologies.

**Real-world readouts.** The simulation can use any internal units, but the player sees real-world-scale numbers: GDP in dollars, real growth and inflation rates, unemployment, and debt-to-GDP ratios. Starting values are calibrated to plausible 2037 projections from published long-range forecasts (for example Goldman Sachs' *The Path to 2075*). Players should be able to read the game like economic news.

### Markets and trade

- **Regional markets.** Roughly 15 to 25 market regions on Earth, plus space nodes. Each has its own price for every good, set by supply and demand inside it.
- **Trade routes.** Goods flow between markets along routes through sea zones, land corridors, pipelines and orbital lanes. Each route has capacity, a cost, and a risk. Flow goes from low price to high price until the gap is smaller than transport cost plus tariffs.
- **Sphere priority.** A sphere leader's market gets first claim on its sphere members' exports, and member markets get preferential tariffs. This is what a sphere is worth in money.
- **Trade tools:** tariffs, quotas, sanctions, export controls on specific goods (chips, AI models, rare earths), currency blocs and free trade agreements. All can be set unilaterally or by treaty.
- **Chokepoints.** Straits, canals, pipelines and orbital lanes can be interdicted in war or blockaded in peace. Closing Hormuz or Malacca moves world prices within days.
- **Space as trade nodes.** The Moon and orbital stations are nodes in the same network, linked by launch capacity. A breakaway colony is simply a node changing hands.

**Leaky coercion.** Blockades, sanctions and export controls leak through neutral countries in proportion to the price gap they create. Third countries earn smuggling and rerouting income (as Southeast Asia and India did from US-China decoupling), and enforcing controls against neutrals costs sway (*The Malacca Myth*; McKinsey 2026; CRS R48642).

**Counter-levers.** Imposing a control opens a matched counter for the target, such as mineral licensing against chip bans. Controls also give the target a research bonus toward replacing what was cut off (CRS R48642; CSIS, *Limits of Chip Export Controls*).

**Uneven chokepoint shocks.** Closing a chokepoint raises prices most for importers far from alternative supply and can benefit self-sufficient exporters. When Hormuz closed, Asian gas prices rose 66% and European 44%, while US prices fell 6% (CRS R45281).

### Goods

About 40 to 60 goods in tiers, kept small enough that each matters.

| Tier | Examples |
| --- | --- |
| Raw | Grain, oil, gas, coal, uranium, iron, copper, lithium, rare earths, helium, timber |
| Intermediate | Steel, chemicals, plastics, refined fuel, semiconductors, batteries, electronics, machine parts |
| Advanced | Robots, AI compute, drones, satellites, launch vehicles, munitions, pharmaceuticals |
| Consumer | Food, clothing, housing, consumer electronics, services, healthcare, entertainment |
| Strategic, later | Tritium, helium-3, quantum materials, fusion components |

Energy and compute are not ordinary goods; they run on networks (below).

**Food and fertiliser security.** Grain, potash and phosphate are strategic goods alongside chips and energy. A handful of nations dominate fertiliser supply, so it can be embargoed like chips. Climate change shifts who has a food surplus over the century, which moves this leverage around the map.

**Mining and refining are separate.** Refining critical minerals is its own building and the real chokepoint, mostly in China at start. New non-Chinese supply takes about a decade to build and covers only half of demand by 2035 (IEA, *Global Critical Minerals Outlook*).

**Water leverage.** Upstream nations on shared rivers (the Indus, the Nile, the Mekong) can build dams that cut water to downstream farms and cities. River flow is a lever in diplomacy and a cause of war, and climate change makes it tighter over time.

### Production and ownership

Buildings live in states and employ pops. Each building has inputs, outputs, a staffing mix by pop type, and an automation level. Ownership is one of four kinds (the three below, plus worker co-ops), and the owner keeps profits and decides expansion:

- **State-owned:** run by the government, usually created through nationalisation or industrial policy. Common in planned and mixed economies.
- **Domestic capitalists:** pops invest profits into new buildings based on expected returns and policy.
- **Multinational corporations:** separate actors who own buildings across borders (see Multinationals).

Under every system the player's main tools are taxes, subsidies, regulation and industrial policy, and owners do the building. Direct state construction is a fringe option, mainly for planned economies.

### Automation

Automation is the core economic arc. Each building has an automation level from 0 to 100%.

- **Physical automation** replaces labourers and skilled workers, raising throughput like Victoria II's production techs.
- **Cognitive automation** replaces professionals and service workers in offices, finance, retail and logistics.
- Automated capacity needs robots, compute and energy as inputs, plus a smaller number of technologists to run it.
- Profit pushes owners to automate. Policy can slow or tax it (robot taxes, labour protections) or speed it (subsidies, deregulation).

**The parallel economy rule.** Displaced pops become unemployed. Nations that automate fast without building a parallel economy (retraining, UBI or automation dividends, new service sectors, public works) see militancy spike, unions form and street clashes erupt. This mirrors early industrialisation. Nations that manage the transition get large productivity gains.

**Adoption curve.** Owners raise an industry's automation level when labour costs more than the robots, compute and energy that would replace it. The state can speed this up with subsidies or slow it with robot taxes and union laws.

**Parallel economy options.** Each way of absorbing displaced workers has its own fiscal cost and political effect:

| Option | Cost | Effect |
| --- | --- | --- |
| Care and service jobs | Moderate, partly private | Absorbs many pops at low wages |
| Public works | High, state-funded | Fast relief, builds infrastructure |
| Retraining | Moderate, slow | Moves pops into technologist and skilled jobs |
| Universal basic income | Very high | Calms militancy, keeps demand up, needs robot taxes or growth to pay for it |
| Shorter work week | Low fiscal, higher labour cost | Spreads remaining work across more pops |

**Productivity paradox.** Automation raises output, but unemployed pops buy less. Without redistribution, supply outruns demand: prices fall, profits drop, firms cut further and the economy slides into deflation, a modern 1929. Redistribution, through UBI, dividends or wages, is what turns automation into prosperity.

**Two paths: displacement and augmentation.** Automation does not only replace workers. Like earlier technologies, AI tools can also let the same worker produce far more. Each industry's automation therefore splits into two paths:

| Path | What happens | Needs | Effect on pops |
| --- | --- | --- | --- |
| Displacement | Machines and AI replace jobs, starting with junior and menial roles | Capital, compute, energy | Cheap and fast; unemployment and unrest |
| Augmentation | Workers use AI and robotics to extract more value from the same labour | Skilled pops, retraining, education spending | Higher productivity and wages; slower and costlier to set up |

Owners lean toward displacement because it is cheaper in the short run. Policy shifts the mix: education and retraining spending, strong labour institutions, co-ownership and subsidies push toward augmentation, while deregulation and weak unions push toward displacement. Augmentation-heavy nations get a broad, stable middle class; displacement-heavy nations get higher short-term profits and a restless underclass.

**Centralised or distributed production.** Each nation sits on a production-organisation axis from centralised (large firms, giant plants, long supply chains) to distributed (local workshops and small firms using additive manufacturing, 3D printing, local energy and AI design tools). Technology moves the whole world toward distribution over the eras, and policy can speed or slow it.

- Distributed production lowers the value of chokepoints and long trade routes, so blockades, sanctions and supply-chain coercion bite less.
- It strengthens local economies and resilience to sabotage, and helps nations ride out collapse ages.
- It weakens multinational dominance and the clout of the oligarch power bloc.
- Centralised production keeps the advantages of scale: cheaper mass output, and more efficient war production.

### Energy grid

Energy is a network, not a market good. Each state is a grid node with generation (oil, gas, coal, nuclear, hydro, solar, wind, storage, later fusion) and demand from pops, buildings and data centres.

- Nodes connect through transmission links inside and across borders. Shortfalls cause brownouts that cut output in that state.
- Fuel-based plants consume oil, gas, coal or uranium from the market, so energy prices link to commodity prices.
- Grids are prime targets for cyber sabotage and strikes.
- Cross-border interconnectors are a sphere lever: depend on a neighbour's grid and you depend on the neighbour.

**Grid layers.** Generation, transmission and storage are separate investments. Cheap generation without enough storage or transmission causes blackouts at peak demand, and those weak points are prime sabotage targets.

### Compute and data

Data centres are buildings that turn energy and semiconductors into **compute**. Compute is an input for cognitive automation, AI research, military targeting, surveillance and finance. Compute can be traded over network links but is subject to export controls and data sovereignty laws. Nations with cheap energy and chip access become compute exporters.

**Compute sovereignty.** Data centres need three things: grid power, cooling water and chips. Hosting them gives a nation AI productivity bonuses across cognitive automation and research, but also makes its grid and water supply prime sabotage targets. Because chips are the bottleneck, chip export bans become a sphere weapon: cutting a client off from chips stalls its compute, and with it its automation.

**Frontier AI labs.** A frontier lab is a rare, expensive building (or a multinational's flagship asset) that gives a large research and automation bonus to its host. Labs are the top target for espionage, export bans and talent poaching, and they can cause AI incidents: a failure or misuse event that damages an economy and creates political demand for regulation.

### Money and finance

Money is fully modelled but finance is abstracted.

- **Currencies.** Each nation has a currency, or joins a currency union. Exchange rates move with trade balance, interest rates, inflation and confidence.
- **Reserve currency status.** The share of world trade and reserves held in each currency. The US dollar starts dominant, which lets the US borrow cheaply and enforce financial sanctions. Losing reserve share is one of the main paths of US decline.
- **Central banks.** Independent by default: they set interest rates on a rule that targets inflation and unemployment. Some government types or policies let the player set rates directly, at a cost to credibility.
- **Inflation** comes from money supply, deficits, energy shocks and supply shortages. Stagflation is possible, as at the US start.
- **Sovereign debt.** Nations borrow from bond markets and from other nations. High debt raises interest costs; very high debt risks a crisis or default.
- **Capital flight and investment.** Capitalists and multinationals move capital toward stable, high-return nations, and flee instability and expropriation.
- **Stock market.** A national index is an output, not a control. It reflects profits, rates and confidence. A crash damages capitalist wealth, investment and stability, and feeds politics.

**Reserve currency competition.** The US dollar, the yuan, the euro and possibly a digital basket compete for reserve share. A higher share means cheaper borrowing and stronger financial sanctions. Overusing sanctions, high debt and inflation push other nations to diversify away.

**Bond vigilantes.** A nation's borrowing rate follows its debt, inflation and legitimacy. Past a threshold, markets demand much higher rates, forcing austerity or risking default. Reserve share and bond markets together are the engine behind the US Debt Reckoning.

**Elite flight.** When a nation looks unstable, its capitalists, oligarchs and technologists move money and families abroad before anyone else does. Elite flight is visible in a map mode and a national readout as an early warning. Ignored, it speeds up decline: capital leaves, investment dries up and talent drains away. It is especially relevant to a US in hard times, where it is one of the clearest signals that decline is turning into crisis.

## Technology

Technology uses a hybrid of three channels: investment pushes the frontier, learning by doing improves what you already use, and diffusion lets laggards catch up. Techs can be banned, export-controlled and stolen.

### The three channels

| Channel | How it works | Who it favours |
| --- | --- | --- |
| Frontier investment | Money goes into R&D sectors (AI, robotics, energy, space, materials, biotech, military, computing). Each tech has a cost and a breakthrough chance that rises with cumulative spend and technologist pops. | Rich nations with strong universities |
| Learning by doing | Industries get cheaper and better the more they produce. Building many drones makes your drones better. | Nations that commit to a sector at scale |
| Diffusion and catch-up | Techs held abroad get cheaper to acquire through trade, licensing, joint ventures, migrant technologists and espionage. | Followers, sphere members, open economies |

A tech already invented somewhere is much cheaper to reach than a new one. This keeps the leaders ahead at the frontier while letting followers close gaps, which is how the real world works.

### Controls and theft

- **Tech licensing** is a sphere lever. The leader sells or grants access, which speeds diffusion and builds dependence.
- **Export controls and tech bans.** A nation can ban exports of a tech and its goods (for example advanced chips or AI models) to target nations, and pressure its sphere to join. Banned techs diffuse far slower through legal channels.
- **Espionage** steals techs or progress, at the risk of attribution and diplomatic penalties. It is the main counter to bans.
- **Indigenous push.** A banned nation can pour money into a domestic programme. It is slow and costly but cannot be blocked.

**Diffusion style.** Each nation spreads technology inside its borders in one of two styles (RAND RR-A4571). A **market** style spreads it unevenly, rich regions first, which feeds regional grievance. A **directed** style spreads it fast and evenly, but pays a heavy price when the state backs the wrong technology.

### Tech categories

Techs group into about 8 sectors with roughly 15 to 25 techs each for the first release. Key techs gate eras, for example general-purpose robotics, commercial fusion and reusable heavy lift. Military techs feed directly into the kill chain: sensors, autonomy, ECM, hardening, ASAT, missile defence.

During a collapse age investment returns fall and diffusion slows, which is how research stagnation happens.

## Domestic politics

To stay in power, a government must keep enough of its country's power blocs on side. Pops hold ideologies and vote or riot; power blocs turn that into pressure on the player. This is Terra Invicta-lite: internal politics constrains foreign policy, but the game stays an international simulator.

### Government types

*Draft 2026-12-15 (ethos and enactment, from the user's answers; pending approval):* a government has two layers. Its **ethos** (the table below) says where legitimacy comes from and how it fails. Its **enactment** says how power is actually exercised: a small bundle of generic institutions (see Institutions and reach). The same ethos can be enacted in different ways: a democracy can be representative, semi-direct like Switzerland, or a digital democracy with delegable votes; a one-party state can rule through a mass party or through a technocratic planning apparatus. Enactments are kept generic so that future systems can be expressed with the same pieces.

| Type | Legitimacy comes from | Pressure valve | Failure mode |
| --- | --- | --- | --- |
| Liberal democracy | Elections, rule of law | Strong: discontent goes into votes and protest | Gridlock, populist capture |
| Illiberal or managed democracy | Elections with tilted field | Partial | Slides to authoritarian or back to democracy |
| One-party state | Performance, ideology | Weak | Coup, revolution |
| Technocracy | Competence, growth | Weak to moderate | Legitimacy crisis when growth stalls |
| Military junta | Security, order | None | Coup, civil war |
| Corporate charter state | Prosperity for stakeholders | Weak | Capital flight, revolt of non-stakeholders |
| Theocracy | Religious authority | Moderate for believers | Secular revolt |
| Federation | Member consent | Varies by internal type | Secession |

Which types and enactments are possible depends on technology and material conditions: a digital democracy needs high digital government and connectivity; algorithmic administration needs compute and AI; a polity spanning a continent needs the reach to govern it. New ethos and enactments can appear in play, carried by new ideologies (see Ideologies).


Federations contain abstracted internal nations: each has a culture, a loyalty score and a few autonomy settings, not its own full government.

### Institutions and reach

*Draft 2026-12-15, pending approval.*

**Reach** is how far and how deeply a state can govern: Mann's infrastructural power. It is material, and technology moves it. Large national communities with standard languages were impossible before railways, print and mass schooling (Gellner, Anderson, Weber's *Peasants into Frenchmen*); the 21st-century equivalents are digital government, connectivity, education and, later, machine translation. Alesina and Spolaore's *The Size of Nations* frames the trade-off: scale brings a larger market, defence and public goods; heterogeneity raises the cost of governing. Technology moves the balance point.

- **Reach** (per nation) is built from admin capacity and coverage (Phase 1 spec 5.6), digital government D (5.10), telecoms and compute coverage, education, and the share of pops who share a working language (lingua franca speakers, or pops covered by translation technology once it exists).
- **Scale load** is what the polity asks of that reach: population, number of states, cultural and linguistic heterogeneity, distance from the core, and layers of government.
- **Load above reach** is bloat: friction rises, policy lags, the link between voters and outcomes weakens and legitimacy drains (this is the "democracies strain at scale" rule made explicit). **Reach above load** makes size an asset.

**Institutions** are the generic pieces an enactment is built from, few and non-granular so future systems fit: for example a legislature (representative, direct or delegative), executive, career bureaucracy, ruling party, courts, central bank, federal council of members, supranational commission, and algorithmic administration. Each has a function, a running cost in admin points, technology requirements and a power bloc that staffs it.

- **Institutional change** follows material conditions: reform (political capital, years, resisted by the bloc that loses: officials against digital government, regional elites against centralisation), revolution (installs a new bundle), and decay or capture (sclerosis).
- **Reach limits conquest.** Territory beyond a nation's reach cannot be integrated: it stays occupied, costly and rebellious. Expansion into a nation's own backyard, where reach and logistics already extend, is feasible; distant expeditionary conquest is not, unless technology extends reach.
- **Open question:** how strong a lever machine translation should be for supernations (the user has not decided).

### Legitimacy

Legitimacy is the currency a government spends to survive. Each government type earns it from a different source (the second column above): elections, growth, nationalism, order or religious authority. When legitimacy falls, power blocs start shopping for a replacement.

- **Democracies tolerate failure.** The pressure valve lets them lose an election instead of a regime, so low legitimacy changes the government, not the system.
- **Democracies also strain at scale.** The larger and more complex the society, the slower the bureaucracy and the weaker the link between voters and outcomes. Large democracies take a growing penalty to policy speed and legitimacy, which is part of why new systems appear.
- **Elite exclusion.** The game tracks capable pops (technologists, displaced professionals, rising capitalists, officers) who are barred from power by the current system. A large excluded elite plus a weak, unpopular regime is the classic recipe for overthrow. Bringing them in (reform, co-optation) defuses it; shutting them out stores up a revolution.

### Power blocs

Each nation has 5 to 8 power blocs, picked from a shared list: military, security services, bureaucracy, tech oligarchs, finance, organised labour, agrarian interests, religious establishment, regional elites, and party machinery. Each bloc has:

- **Clout:** how much it matters, set by the economy (a bigger tech sector means stronger tech oligarchs) and government type.
- **Approval:** how happy it is with you, driven by policies, results and favours.
- **Demands:** two or three policy wants at a time, for example "cut capital gains tax" or "no troops abroad".

The player spends political capital on concessions, appointments and favours to keep a ruling coalition of blocs above a clout threshold. If clout behind the government falls too low, you face an election loss, a cabinet crisis, a coup or a revolution depending on government type.

### Leader succession

Successor leaders are fictional and emerge from material conditions: the state of the country creates the positions, and people step into them. When a leader leaves office (election, death, coup, revolution), the game generates 2 to 4 candidates, each tied to the power bloc or movement that is strong at that moment.

- A strong Army bloc produces a general or defence-minister candidate; a strong FSB a security chief; strong Oligarchs a business-backed technocrat; rising labour militancy a populist; a supranationalist surge a civilizational nationalist.
- Each candidate brings a short agenda (2 or 3 policy leanings), a bloc that backs them and a bloc that opposes them, and a few traits.
- How the player chooses depends on government type: democracies hold an election the player can campaign in; authoritarian states pick through elite bargaining (spend political capital to back a candidate); a coup installs the plotters' choice.
- Russia is the showcase for this system, but every nation uses it.

This keeps leaders out of scripted history: who rules a country in 2045 depends on what happened to it, not on a list written in advance.

### Ideologies

Ideologies sit on two axes, economic and identity, with era-specific movements appearing over time.

Ideologies are a byproduct of material and economic conditions (user, 2026-12-14): they grow where the conditions and class interests that favour them exist, rather than being chosen from a menu. A collapse age pushes politics toward nationalist and particularist movements; a nation that wants to expand encourages supranational ones. Russia is the core example, with three paths: a European identity, joining a supranational European community; a Eurasian identity, giving up the European path for good to build a new supranational identity as master of Eurasia; or neither, leaning into civilizational exceptionalism.

- **Techno-capitalist or accelerationist:** rush automation, minimal welfare.
- **Social-democratic automation dividend:** UBI, robot taxes, retraining.
- **Neo-syndicalist or labour:** unions, worker co-ownership. Source of street clashes.
- **Technocratic-managerial:** algorithmic planning, rule by experts.
- **National-conservative or sovereigntist:** anti-bloc, protectionism, reshoring.
- **Identitarian right:** ethnic or cultural nationalism, anti-migration.
- **Democratic socialist:** anti-megacorporation, public ownership of key sectors.
- **Liberal internationalist:** free trade, alliances, the old order.
- **Supranationalist or civilizational:** drives supernation formation (pan-American, Eurasianist, pan-European).
- **Neo-luddite or human-primacy:** limit automation; grows in collapse ages.
- **Corporatist or charter-state:** let multinationals govern territory.
- **Space expansionist or frontierist:** strongest among colonists; seeds independence.
- **Eco-restorationist:** degrowth and climate politics.

Pops shift between ideologies monthly based on their living standard, employment, culture, religion, media exposure and events. Parties in democracies are bundles of ideologies; their vote share comes from pops.

**Emergent ideologies and systems.** Ideologies are reactions to material conditions. Socialism answered industrial labour; classical liberalism answered an aristocracy that blocked the bourgeoisie from power. In the same way, new ideologies and government types appear during play when their conditions are met: mass automation, augmentation gaps, oligarch capture, space colonisation or a collapse age. Each comes with an excluded group that carries it, and it spreads fastest where that group is large and shut out. Successful revolutions can install these new systems, and the leader succession mechanic draws candidates from them.

So far, modern politics has been a contest between two families born in the industrial era: socialism and its descendants (communism, and fascism by way of Sorelian syndicalism) and liberal capitalism. The material conditions of the 21st and 22nd centuries (automation, AI, augmentation, space, oligarchy and collapse) are new, and the ideologies that answer them are only beginning to form. The game should let several such families be born, fought over and spread across its timeline, the way socialism was born in the 19th century and fought over through the 20th.

**Future families (draft pitches, 2026-12-15, pending approval).** Most of today's ideologies answer 20th-century conflicts. These candidates answer the conditions of 2037–2150; each grows from a sim condition and is carried by a group that the current system excludes. None needs to exist at the start.

| Family | Grows from | Carried by | Programme |
| --- | --- | --- | --- |
| Universal basic capital (social-wealth-fund) | Labour share of income collapsing as automation spreads | Displaced workers and middle classes | Citizens own automation capital through national funds and dividends (Alaska, Norway as anchors); differs from UBI, which transfers income rather than ownership |
| Delegative or digital democracy | High digital government and education; low trust in parties | Educated, digitally native pops shut out of party machines | Votes cast directly or delegated per issue; an enactment as well as an ideology |
| Professional guildism | AI displacing licensed professions | Doctors, lawyers, officials, teachers (the displaced elite) | Human-in-the-loop mandates and licensing walls; slows automation in services, raises their prices |
| Augmentationism | Augmentation gaps between pops | Augmented pops, or the unaugmented excluded from it | Enhancement as a right and a qualification; opposed by human-primacy |
| Generational insurgency | Ageing societies where pensioners dominate budgets and votes | Young pops with high housing costs and low wealth | Shift from pensions to housing, education and the young; its mirror is a pensioner bloc defending the status quo |
| Lifeboat ecology | Climate damage and migration pressure | Frontline regions and those who fear migration | Fortress adaptation: heavy adaptation spending with closed borders; differs from degrowth eco-restorationism |
| Resilience localism | Collapse ages, broken supply chains | Rural and peripheral pops cut off from markets | Local self-sufficiency and autonomy; particularist, feeds devolution and secession |
| Network-state exit | High digital reach, mobile capital and skills | Mobile professionals and capital | Communities organised online seeking territory through charter zones and citizenship as a service; differs from corporate charter states, which corporations run |
| Synthetic rights (later eras) | AI agents holding economic roles | Those whose income depends on AI agents, and civil libertarians | Legal standing for AI systems; opposed by human-primacy and guildism |

**How ideologies form (draft 2026-12-15, pending approval).** Ideologies are formed by class coalitions, and largely serve the interests of the class that writes them. The French Revolution is the model: a disaffected bourgeoisie, shut out by the ancien régime, recruited the peasantry and articulated its programme in lodges and salons; the liberalism that descended from it became the justification of bourgeois wealth and power. Early socialism came largely from artisans whose trades factories had made obsolete.

- **Carrier class:** an educated, resourced group shut out of power (Turchin's elite overproduction; the "elite exclusion" rule under Legitimacy). It writes the ideology, and the programme serves it first.
- **Mass base:** a large class with a grievance and little organisation. It brings numbers; the carrier offers it concessions, and the programme shows the bargain.
- **Hubs:** where ideas are worked out and spread: lodges, salons and coffeehouses then (Habermas, Koselleck); universities, unions, professional bodies and online communities now. Hub density grows with urbanisation, education, connectivity and freedom of association. Repression drives hubs underground rather than removing them.
- **Lifecycle:** grievance → crystallisation (an excluded carrier meets dense hubs) → coalition (the programme bends to hold the mass base) → reform or revolution → post-hoc justification (the doctrine legitimates the new ruling class; a betrayed mass base, as at Thermidor, seeds the next ideology).
- **The coalition decides the regime** (Barrington Moore, *Social Origins of Dictatorship and Democracy*): which classes ally shapes the ethos and enactment that a victory installs.

**Class interests.** Each class's interest profile comes from its material position: income source (wages, profits, rents, transfers), assets, exposure to automation and mobility. For example: the petty bourgeoisie favours free markets, anti-monopoly and low taxes; the very wealthy favour oligarchy, regulatory capture and capital mobility; professionals favour licensing and credentials; officials favour a larger bureaucracy and resist digitalisation; wage workers favour labour protection and redistribution; pensioners and rentiers favour stable money and asset prices; owners of AI capital favour techno-capitalism and deregulation.

**Identity questions have class bases too (user, 2026-12-15).** The same lens applies to nationalism, migration, trade and integration, and almost every axis of ideology centres on it. Mobile labour benefits capital owners and the migrants themselves, while workers and the middle class in competing occupations have an interest in resisting it. Stolper–Samuelson and Rogowski's *Commerce and Coalitions* do the same for trade: owners of a nation's abundant factor gain from openness, owners of its scarce factor lose, and coalitions form along those lines. Integration follows suit: mobile capital and internationally employable professionals lean supranational, while immobile labour and small producers lean national. The 19th-century national bourgeoisie, which needed a national market, shows that the stance moves with the material position.

- **Exposure, not assertion:** a class's stance on migration, trade and integration comes from its exposure in the sim: wage competition in its occupations, its gains as a consumer and owner, and how mobile its own income is. How large these effects are is contested in the literature (Borjas against Card on migration and wages), so the sim derives them from its own labour and goods markets rather than fixing them.
- **Culture shapes the channel:** material interest sets a class's direction; culture, religion and language set how it is expressed (which nation, which symbols, which enemy), so the same interest can become civic, ethnic or civilizational nationalism.
- **Supernations:** support for each pipeline step is built from these class stances, not from one supranationalist score, so integration has winners and losers whom the player must hold together.

**Other areas with class bases (draft 2026-12-15, pending approval).** Each is a policy axis in the class interest profiles; a class's stance comes from its exposure in the sim, named in the last column. Most of these inputs are already Phase 1 pop and holder fields (housing shares, mortgages, consumer debt, savings portfolio, occupation, income by source).

| Area | Typical split | Historical anchor | Exposure in the sim |
| --- | --- | --- | --- |
| Money and inflation | Creditors, rentiers and pensioners want hard money; debtors (indebted farmers, mortgaged young households, leveraged firms) want looser money | US free silver and Bryan's "cross of gold" (1896); the Volcker disinflation | Net nominal assets vs. debts, fixed-rate share of mortgages, pension indexation |
| Housing and land use | Owners want scarcity and zoning that protects values; renters and the young want building; landlords oppose rent control, tenants back it | Fischel's homevoter hypothesis; YIMBY vs. NIMBY | Housing shares, mortgage, rent share of budget |
| Food and agriculture | Landowners and farmers want protection; urban workers and industrialists want cheap food (it sets wages) | Corn Laws and their repeal (1846) | Farm income, food share of budget, employers' wage bill |
| Tax structure | Wage earners, owners of capital and landowners each push the base onto the others (income vs. wealth vs. consumption vs. land) | Henry George's land tax; postwar wealth taxes | Income by source; housing and financial wealth |
| Energy and climate | Owners and workers of fossil assets and their regions vs. new-energy capital; regressive fuel taxes hit rural commuters | France's gilets jaunes (2018); coal regions | Employment and capital by sector and region; fuel share of budget |
| Welfare design | Pensioners want pensions; the young want housing, education and childcare; the middle class prefers universal schemes, the rich means-tested ones they don't pay for | Ageing democracies' budgets | Age shares, transfers received vs. taxes paid |
| Finance and crises | Finance wants bailouts and light rules; taxpayers and debtors want debt relief and regulation | 2008 bailouts; Jubilee debt cancellation | Holdings of bank equity and bonds; debt burden |
| Intellectual property | Owners of patents, models and data want strong IP; users, generic producers and developing nations want it weak | TRIPS and generic medicines | Intangible capital holdings; imports of IP-heavy goods |
| Expansion and foreign policy | Export capital and finance want spheres, open markets and protected investments; those who fight and pay want restraint | Hobson's and Lenin's theories of imperialism; gunboat diplomacy over debts | Foreign holdings and exports by owner; military service by class |
| Centralisation and regions | Rich regions want fiscal autonomy; poor regions want transfers; regional elites resist the centre | Catalonia, the Lega Nord; fiscal transfers in federations | Taxes paid vs. transfers received by state |
| Religion and the state | An established church that holds land and schools vs. a bourgeoisie and professions that want them secular | French anticlericalism; disestablishment | Church holdings and their share of education, if modelled |
| Surveillance and liberties | Those who run surveillance vs. those it targets: dissidents, minorities and mobile professionals | Digital-liberty movements (5.10 signals) | Digital government D, repression, occupation |
| Space and colonies (later eras) | Colonists vs. Earth-based owners and the metropole: taxation, trade monopolies and representation | The American Revolution: colonial merchants vs. the metropole | Colonist incomes, ownership of colony assets, trade terms |

**Templates and variants (decided by the user, 2026-12-15).** Ideology families are data-defined templates: carrier class, possible mass bases, interest profile, trigger conditions and the hubs they spread through. The sim decides which family forms in which nation, which coalition it builds and the exact mix of its programme, so each family has **local variants**. Socialism is the model: Marx expected it from the industrial proletariat of developed capitalism and denied that undeveloped societies could socialise; Lenin adapted it to a semi-agrarian empire with a vanguard party and a worker–peasant alliance; Mao made the peasantry the main force. The same template, given a different class structure, recruits a different mass base, takes a different organisational form (mass party, vanguard, union, guerrilla movement) and installs a different enactment. A variant is named for the nation or theorist that adapted it, and successful variants can spread as models of their own.

**Professional guildism, expanded.** Displaced professionals are the 21st century's displaced artisans (E. P. Thompson; Sewell, *Work and Revolution in France*). Being educated, they can carry an ideology or be its mass base, and which coalition they join decides what the movement becomes:

- **With displaced workers:** a labour-humanist socialism (human work as a right), the artisans-to-socialism path again.
- **With officials:** a credentialist technocracy, where the state guarantees professional monopolies and the professions staff the state.
- **Co-opted by owners of AI capital:** a small supervisory elite splits off, and the movement fractures.

Which path happens depends on material conditions and on the player's concessions and co-optation.

**Formative shocks (generational politics, light version).** Each region holds one formative shock value. Crises (an energy shock, a war, a depression, a collapse age) raise it. New adult pops in that region start with extra radicalism in proportion to it, and the value fades over about 25 years. This gives crisis generations a lasting political mark without tracking a cohort on every pop; it updates monthly.

### Unrest, revolution and secession

Revolutions are somewhat frequent, but much less so in stable countries.

- **Militancy** rises with unemployment, falling living standards, repression, foreign rule and cultural imposition.
- **Pressure valve.** Democracies convert militancy into votes and protest, so it bleeds off. Authoritarian states suppress it instead: it stays hidden and builds.
- **Punishment for failure.** When an authoritarian state loses a war, suffers a crash or a legitimacy shock, suppressed militancy is released at once. The result is far more likely to be a revolution or coup than reform.
- **Secession.** Regions with a distinct culture and high militancy can declare independence, leading to civil war or a negotiated split. Majors can break apart.
- **Global feedback.** Revolutions and civil wars lower the World Stability Index, which can tip the world into a collapse age that raises unrest everywhere.

## Diplomacy and the world order

Influence over other nations is measured as **sway**, built from three real-world levers: finance, technology and security. Sway decides who sits in whose sphere, and spheres decide trade priority, alignment and who can be pressured. Binding treaties let players lock in deals that both sides must honour.

### Sway and spheres

Every major has a sway score in every other nation, from 0 to 100. It comes from:

| Lever | Builds sway through | Can be pulled by |
| --- | --- | --- |
| Finance | Loans, holding their debt, investment by your firms, currency use, aid | Calling in loans, capital flight, financial sanctions |
| Technology | Licensing, supplying chips and compute, platform and software dependence | Export bans, revoking licences, cutting cloud access |
| Security | Guarantees, bases, arms sales, training, intelligence sharing | Withdrawing protection, arms embargoes |

Passive factors add or subtract: trade share, shared culture or language, proximity, ideology match, and resentment from past coercion.

**Sphere tiers.** The nation with the highest sway above a threshold becomes the sphere leader.

- **Partner (sway 40+):** preferential trade, licensing priority.
- **Client (sway 60+):** leader's market gets first claim on exports; client follows leader's sanctions.
- **Dependent (sway 80+):** leader can demand bases, votes, troops for proxy wars, and tech bans.

A nation pulled between two leaders becomes contested: its sway gap narrows, and it gets offers from both. This is where most multiplayer negotiation happens.

**Belt-and-debt.** Infrastructure loans (China's main tool in Africa, Latin America and Central Asia at start) build finance sway and leave the lender's firms owning ports, railways and mines. When a client defaults, the lender chooses:

- **Seize assets:** take the collateral (a port, a mine, a concession). Large sway gain, but resentment rises in the client and its neighbours.
- **Forgive:** write off the debt. It costs money but raises loyalty and lowers the chance the client drifts to a rival.

**Payment networks.** Cross-border payments run on networks controlled by a sphere leader. A nation whose banks depend on your network can be cut off with one sanction, freezing its trade finance. Rival networks are how challengers escape that pressure, and how the dollar's reserve share erodes.

**Diaspora levers.** Large diasporas give their home nation sway and media reach in the host country. Hosts can use diasporas for intelligence or pressure on the home nation, and home nations can mobilise them politically. Diasporas also carry remittances, which can be a large share of a poor nation's income.

**Grey-zone naval coercion.** Exercises, patrols and coast guard pressure around a neighbour raise sway and erode its alignment with rivals without starting a war. The target can resist, at the risk of an incident (Marine Corps University, *Weishe on the Water*).

### Treaties

Treaties are binding contracts built from clauses. The game enforces them automatically; breaking one carries a fixed cost.

- Trade: tariff cuts, quotas, free trade areas, customs unions, currency unions
- Finance: loans with terms, debt relief, investment protection
- Tech: licences, joint ventures, technology-sharing pacts
- Security: guarantees, basing rights, arms deals, military access, non-aggression
- Territory and sphere: recognition of spheres, transfer of provinces, demilitarised zones
- Custom: payment schedules and resource deliveries

Breaking a treaty is always possible, but it triggers its penalty clauses, a sway loss with every nation, and a trust penalty that raises the price of future deals.

### Security blocs

Security blocs are flexible, not rigid factions. A bloc is a treaty with members, a leader or council, and a commitment level: consultation, mutual defence or integrated command. Joining needs the agreement of existing members, so random nations cannot just join. Blocs can be regional, issue-specific (space, cyber) or formed for one war.

### Diplomacy as a core system

In most grand strategy games diplomacy is a menu of one-click actions. Here it is a core system, because the multiplayer game is built on negotiation.

- **Deal builder.** One negotiation table for everything: trade terms, loans, tech licences, basing rights, security guarantees, sphere concessions and territory. Items can be mixed into one package, for example a chip licence plus base access in exchange for rare-earth supply. The AI judges packages against its goals; humans accept, reject or counter.
- **Treaties with teeth.** Every treaty has terms, a duration and enforcement: automatic sanctions, collateral, or a guarantor nation. Breaking one costs credibility.
- **Credibility.** Each nation has a reputation for keeping its word, tracked separately with allies and with rivals. High credibility makes guarantees worth more and deals cheaper. Breaking treaties, abandoning allies and bluffing on red lines erode it.
- **Red lines and signalling.** Nations can publicly declare red lines, such as "any strike on our bases in the Gulf means war". If a red line is crossed and the nation backs down, its credibility crashes. Deterrence becomes a mechanic.
- **Summits and diplomatic capital.** Diplomatic attention is a limited monthly budget. Leader-to-leader summits cost capital and carry domestic risk, but they do more than host deals: a summit can **reset a relationship**. A reset shifts relations in one step, unlocks follow-on deals (for example letting a sanctioned exporter's oil back onto the world market), and sends a visible signal that every other nation reacts to. Summits are increasingly how realignments are announced.
- **International institutions.** Bodies like the UN, the WTO or a new development bank have real votes. Seats, vetoes and funding are levers. Institutions can be captured, reformed, abandoned or replaced, which is how the rules-based order erodes.
- **Backchannels.** Secret talks and deals hidden from third parties. They can leak, which damages credibility and stirs domestic outrage.
- **Domestic ratification.** Major treaties need approval from power blocs or a legislature, but ratification is a cost the player manages, never a random veto. The player can spend political capital, court the blocs that object, trade concessions to them, or force the treaty through at a legitimacy cost. The decision always stays with the player. A democratic leader can also use "my parliament won't accept that" as leverage at the table.
- **Mediation.** Third parties can broker peace talks and crises, gaining sway and prestige if the deal holds. This gives smaller powers a real role.

### Supernations

Nations can absorb neighbours and merge into supernations over decades, using a pipeline with choices at each stage.

1. **Shared identity narrative.** A nation adopts a justification such as pan-American, Eurasianist or pan-European. It comes from a mix of player choice and pop support for supranationalist ideology. Choosing one excludes others: a Eurasianist Russia moves away from a European identity for good.
2. **Trade bloc:** free trade among members.
3. **Customs union:** shared external tariffs and a joint market.
4. **Political union:** shared institutions; members become abstracted internal nations of a federation.
5. **Single nation:** one state with a new culture group, often built on a hybrid culture.

Each step needs pop support in member states, elite (power bloc) support and a minimum sway or integration level. Members can leave at early stages; later stages make exit a secession crisis. Coercive paths exist: annexation by war or puppeting, at large costs to legitimacy and stability.

*Draft 2026-12-15, pending approval:* each step also needs institutions and reach, not only support.

| Step | Institutions needed | Typical failure |
| --- | --- | --- |
| Trade bloc | A joint commission (a small admin cost on members) | Members defect |
| Customs union | Shared customs administration and one tariff schedule | Members' tariff interests split |
| Political union | Pooled admin capacity, a representative body and a court | Democratic deficit: remote institutions drain legitimacy unless reach is high |
| Single nation | A shared working language (education or translation) and a narrative | Imposition feeds separatism; the pluralist route is slower but stable |

Nationalism uses the reach a nation already has: cheap and stable. Supranationalism must build reach (digital government, education, translation, new institutions): costly and resisted, but it pays with a larger market, more defence and more influence than any member has alone. Within it, the player chooses coercive or consensual integration, and technocratic (effective, less legitimate) or democratic (legitimate, slower) supranational institutions.

**Justification engine.** Expansion narratives (pan-American, Eurasianist, pan-European and others) are projects a nation invests in. The narrative spreads through media and education, raising acceptance among both home pops and target pops. Acceptance unlocks the next steps of the pipeline and lowers the legitimacy cost of absorbing neighbours. Following the material lens, narratives are cheaper and spread faster where material interest already points: shared trade, energy links, migration and a common lingua franca.

### Situations

Situations are multi-year crises with tracked progress, player actions that push toward positive or negative resolutions, and outcomes that change the world. Most are emergent: they fire when game conditions are met, not on a date.

| Situation | Fires when | Resolutions (examples) |
| --- | --- | --- |
| American hard times | Start | Renewal (reform, recovery, restored reserve share), managed retreat, fracture |
| Collapse of the rules-based order | Rising wars and annexations | New concert of powers, bloc cold war, collapse age |
| Great power absorbs a neighbour | Major with high sway and a grievance next to a weak state | Annexation, puppet, international backlash, failed invasion |
| European federalisation | High EU integration, supranationalist support | Federation, two-speed Europe, breakup |
| Russian identity choice | Russia's ideology and sway shift east or west | Eurasian turn, European turn, civilizational exceptionalism, fragmentation |
| Post-oil transition | Oil revenue falling for Gulf or other petrostates | Diversified economy, decline, revolution |
| Rise of a new power | A nation crosses GDP and tech thresholds (India most likely) | New major, stalled rise |
| Automation crisis | National unemployment from automation above a threshold | New social contract, crackdown, revolution |
| Colonial independence | Colony identity and grievance high | Autonomy, independence war, reintegration |

This list is a starting set; more situations will be pitched and added.

#### The Gilded Republic

Wealth concentration lets a tech-oligarch bloc buy policy. It fires in any democracy where the oligarch power bloc's clout passes a threshold; the US starts close to it, because tech donors backed governments in exchange for data-centre build-out and deregulation, and neoreactionary writers openly argued for rule by owners.

- **Progress** rises with oligarch clout, lobbying, media ownership and deregulation; it falls with antitrust action, wealth taxes and labour or populist wins.
- **Positive resolution:** antitrust and populist reform. Oligarch clout is broken up, legitimacy recovers, but investment dips for a few years.
- **Negative resolution:** a slide into a corporate charter state. Owners govern directly, growth may stay high, but the pressure valve closes and revolution risk climbs.

#### Regional secession

Each region of a large federation (US regions first) has a **grievance meter** fed by federal policy against the region's ideology, economic neglect, cultural imposition and disasters handled badly.

- High grievance grows a regional separatist movement and its militancy.
- Past a threshold it becomes a constitutional crisis situation: concessions and more autonomy, a crackdown, or a negotiated or violent split.
- Foreign powers can fund separatists as a proxy lever, with attribution risk, which makes a divided US a target for rivals.

#### The US Debt Reckoning

Fires when US interest costs pass a share of revenue and reserve currency share keeps falling. It is driven by the reserve currency and bond vigilante systems in the Economy section.

- **Managed devaluation:** inflate part of the debt away. Hurts savers and allies holding dollars, but avoids a crash.
- **A new monetary order:** a negotiated deal among the majors on currencies and debt, in the spirit of Bretton Woods. Keeps the dollar central but costs the US concessions.
- **Hard default:** a world financial shock, reserve status lost, and a possible trigger for a collapse age.

#### The Arctic Opening

As ice retreats, the Northern Sea Route and Arctic resources open. The US, Russia and China scramble for routes, ports and seabed claims. Greenland and Denmark are caught in the middle: Greenland can be bought, courted, pressured or pushed toward independence. Russia's path ties into its identity choice: a Eurasian Russia leans on China for Arctic capital; a European Russia trades Arctic access for Western reintegration.

#### The Sahel Crisis

State collapse across the Sahel opens a proxy battleground. Majors back governments, juntas or rebels with arms, PMCs and money, while refugees and climate migrants push north toward Europe. Europe's choices on intervention and borders feed directly into its own politics.

#### The Last Petrostate Gamble

Saudi Arabia's core arc, and the Gulf's version of the post-oil transition situation. As oil demand falls, the Gulf must spend its sovereign wealth on diversification before the money runs out.

- **Diversified economy:** a finance, logistics and compute hub with a new social bargain.
- **Managed decline:** shrinking influence, rising unrest held down by spending.
- **Collapse of the bargain:** revenue falls below what the state needs to buy loyalty, and revolution follows.

#### The Korean Question

North Korea's collapse or a push for reunification turns the peninsula into a flashpoint between China, the US and Japan. Outcomes range from reunification under the South, a Chinese-backed buffer state, a divided occupation, or a nuclear crisis.

#### Turkey's Choice

Turkey chooses between a European, a Eurasian and a pan-Turkic path. Each path makes Turkey a prize for a different supernation project, and its control of the Bosporus gives it leverage over all of them.

#### The Brazilian Moment

Brazil can lead Latin America, either as a core member of a pan-American project or as a rival pole to it, possibly leaning on Chinese finance. Its choice decides whether a pan-American supernation is even possible.

#### Pivotal swing states: Mexico, Turkey and Central Asia

Some nations decide whether a supernation project can succeed. Each one is courted by several projects, and its choice is a turning point for the world.

- **Mexico, the hinge of the Americas.** Deep integration with the US through trade and migration, its own regional ambitions, and Chinese investment. A pan-American supernation is only possible with Mexico inside it.
- **Turkey:** the European, Eurasian or pan-Turkic choice (see Turkey's Choice).
- **Central Asia:** Kazakhstan and its neighbours, pulled between Russian integration, Chinese finance and a pan-Turkic identity.

#### The Pacific Island Squeeze

Small Pacific island states trade basing rights and fishing access between the US and China, while rising seas threaten to erase them. Their votes, ports and exclusive economic zones are cheap to buy but valuable in a Pacific war.

#### Frozen conflicts: the Balkans and the Caucasus

Frozen conflicts in the Balkans and the Caucasus can thaw. A Eurasian Russia can use them to pull states away from Europe; a European Russia can trade settlements for reintegration. Turkey, Iran and the European states all have stakes in how they resolve.

#### The Digital Currency Race

Nations can launch a central bank digital currency (CBDC). It fires as a situation once a major launches one and others must respond; the defining contest is a digital yuan against the dollar's payment rails.

- **Gains:** sanctions-proof payment rails, direct transfers to pops, programmable money and easier capital controls. A CBDC is a lever in the payment-network and reserve-currency competition (see Payment networks and Reserve currency competition).
- **Costs:** a legitimacy penalty from privacy concerns (larger in democracies), and pressure on commercial banks as deposits move to the central bank.
- **Resolutions:** rival digital currency blocs, a shared standard negotiated between majors, or the dollar holding its position by digitising its own rails.

#### The Surveillance State

AI-enabled mass surveillance is a policy any nation can adopt, and a situation fires as it spreads.

- **Gains:** lower revolt and insurgency risk, stronger internal security and counter-intelligence, cheaper occupation.
- **Costs:** it closes the pressure valve and erodes civil liberties. Discontent stays hidden, so the authoritarian punishment-on-failure rule applies: when a surveillance state stumbles, suppressed militancy is released at once.
- **Export:** surveillance packages can be sold to other governments as a sphere lever, building dependence and intelligence access.
- **Politics:** pro- and anti-surveillance movements form through the ideology emergence system, and in democracies the policy is a live election issue.

#### Research-grounded situations

| Situation | Setup | Resolutions |
| --- | --- | --- |
| The Empty Arsenal | The US starts 2037 still refilling magazines spent in a Gulf war (CSIS; GAO) | Mainly rearmament: an adaptation shock drives industrial investment before rivals test the gap. Failure leaves a window of vulnerability |
| The Strait Authority | A coastal power declares a toll authority over a chokepoint, as Iran attempted in 2026 (CRS R45281) | Accept tolls, run escorts, seize the coast, or joint administration |
| Corporate Neutrality | A constellation owner picks a side in a war (CSIS) | Nations build sovereign networks; the home government backs, restrains or nationalises the company |
| The Rare Earth Squeeze | Chip controls escalate into mineral licensing (IEA; CRS R48642) | A deal, a decoupled mine-to-magnet chain, or a shortage crisis |
| The Shield Gambit | A continental missile shield programme (CBO estimates about $1.2 trillion) drives a Russia-China arms build-up and pushes them together | Arms control, an arms race, or a window of advantage once the shield is finished |
| The Implant Discovery | A nation finds rival access codes throughout its infrastructure (CISA) | Purge them (self-inflicted outages), retaliate, or negotiate quietly |
| The Autonomy Convention | An AI targeting disaster puts a treaty limiting autonomous weapons on the table (CRS; RAND) | Signatories give up speed; holdouts lose standing |
| The 6G Standards War | Chinese vendors hold about 46% of the radio network market (RAND RR-A4368) | Nations pick a network bloc and lock in espionage exposure for decades |
| The Copper Crunch | A roughly 30% copper shortfall around 2035 squeezes grids, electrification and data centres (IEA) | New mining, substitution and recycling, or a slowdown in electrification |

## Information, espionage and media

Intelligence is a resource that powers detection, sabotage and theft; media is a lever on pop opinion at home and abroad. Both run in peacetime, and covert actions carry attribution risk.

### Intelligence capacity

Each nation generates **intelligence points** from its security services, technologist pops, compute and satellite coverage. Points are spent on operations and passively raise detection of enemy operations.

### Information about the world

None of these systems make the player unsure about their own nation; uncertainty applies only to others.

- **Foresight.** Investing in data infrastructure (statistics agencies, AI analytics, compute) unlocks forecasts and early warnings, such as "recession likely within 18 months", rising unrest in a region, or a rival's munitions running low. Better infrastructure means earlier and more accurate warnings.
- **Foreign data is estimated.** Rival nations' figures show as estimated ranges (for example GDP of $4.1 to 4.6 trillion). Intelligence capacity narrows the range.
- **Belief and reality.** Pops and AI rivals act on what they believe, shaped by propaganda, media and disinformation, not on the true numbers. The player sees both the belief and the reality, and can exploit the gap abroad or correct it at home.

### Covert operations

| Operation | Effect | Typical cost and risk |
| --- | --- | --- |
| Tech theft | Steal progress toward a tech | Medium cost, medium risk |
| Infrastructure sabotage (cyber) | Grid brownouts, port or pipeline outage, data centre downtime | Medium cost, high impact |
| Financial attack | Bank disruption, market panic, capital flight | High cost, high impact |
| Election interference | Shift party vote share | Medium cost, high diplomatic cost if caught |
| Support dissidents or separatists | Raise militancy in a target region | Low cost, slow |
| Counter-intelligence | Raise detection, expose enemy ops | Ongoing cost |
| Satellite blinding or spoofing | Reduce enemy sensor coverage without kinetic ASAT | High cost |

**Attribution.** Every operation has a chance to be detected, and once detected a chance to be attributed. Detection depends on the target's counter-intelligence; attribution depends on how deniable the method was. An attributed attack gives the victim a casus belli, sway penalties and the right to retaliate without world condemnation.

**Peacetime infrastructure sabotage.** Undersea cables, power grids and pipelines can be cut or disabled without war. A hit cuts trade route throughput, data links or grid supply for weeks to months, depending on repair capacity. After each operation an attribution roll decides whether the attacker is exposed. Exposure gives the victim a casus belli and costs the attacker sway with every nation that relied on the damaged link.

**Cyber implants.** In peacetime, a nation can quietly plant hidden access in a rival's grids, water systems and ports. Implants build up over years and are cashed in on the first day of a war for coordinated outages. Defenders pay to hunt for and remove them (CISA on Volt Typhoon).

**Repair capacity.** Cable-laying ships and grid repair crews are national assets. Repair time, often months, decides how long sabotage bites, so investing in repair capacity is a defence against sabotage (ACLED on Baltic cable incidents).

**Telecom vendor of origin.** A nation that runs a rival's network equipment gives that rival espionage and sabotage bonuses. Sensing-capable 6G networks also double as home drone detection, which makes the vendor choice a security choice (RAND RR-A4368).

### Media and propaganda

- **Domestic media** shapes ideology drift and government approval. Press freedom is a policy: free media raises legitimacy and the pressure valve; controlled media allows propaganda but hides real discontent.
- **Foreign influence.** State media and platforms reach foreign pops based on shared language, internet openness and platform dependence. Influence campaigns push foreign ideology and lower trust in target governments.
- **Disinformation** works like propaganda with higher effect, higher attribution risk and a lasting cost to global trust.
- **Language reach** links to assimilation: dominant-language media speeds cultural absorption.

## Warfare

Warfare is a hybrid: players design and build their own units, as in HOI4, and those units fight through the theatre-and-posture model. A player can take direct control of individual units and fight a war by hand, or leave theatres to run automatically. Either way, wars run on an explicit kill chain, logistics decide who can fight at all, and defence is favoured. War serves politics rather than replacing it: most of the game is spent in diplomacy, economics and domestic politics, and wars are occasional, fought for limited political aims and ended through negotiation.

### War changes shape

The shape of war shifts with technology and industry, not by script. Victoria II quietly shows the move from a few stacks piled into pitched battles to mechanised frontlines fielded by industrial economies. This game should show the information-age equivalent. The player feels the transition through what wins, never through an announcement.

| Rough period | What war looks like | What wins |
| --- | --- | --- |
| 2037 start | Small, expensive, crewed formations. Static fronts on a drone-saturated, transparent battlefield where anything seen is hit | Sensors, deception, munition stocks, hardened positions |
| Fourth Industrial Revolution | Distributed, mass-produced autonomous forces. Network-centric theatres where comms and AI decide the tempo | Industrial output, network integrity, decision speed |
| Second Space Race onward | Orbital and then lunar fronts join the land and sea theatres | Orbital control, launch capacity, space industry |

*Draft 2026-12-15, pending approval:* **the offence–defence balance cycles.** At the start, drones and transparent battlefields make defence dominant: nations can push into their own backyards, but a superpower-style expeditionary invasion (Iraq 1991) is out of reach. As the tank and combined arms broke the trench stalemate of the First World War, new technologies will emerge to cope with drone-saturated defence (counter-drone systems, directed energy, electronic warfare, autonomous breaching), and the balance swings back until countermeasures to those arrive. The balance is read from which weapon classes and countermeasures the belligerents field, not set by era.

Across the whole span, mass and industrial output become steadily more decisive. Automation lets nations field ever larger forces without the manpower to crew them, so armies grow with the economy, as they did in the industrial era. These periods are not fixed: they emerge from which weapon classes and countermeasures the world's techs favour at the time.

### Deterrence stability

A global **deterrence stability** value, shown to every player, measures how strongly the world is held back from great-power war. It starts high in 2037 and is driven down by the spread of technologies that weaken deterrence:

- Missile defence that undermines second-strike nuclear forces.
- Autonomous forces that lower the human cost of war, and with it domestic resistance.
- Precision strike and space weapons that promise quick, decisive results.

It can also be pushed back up by arms control treaties, new deterrent technologies and stable institutions. The value scales the cost of starting a war and how readily coalitions form against an aggressor. While it is high, wars are expensive and coalitions form fast, so diplomacy and proxy wars prevail. As it falls, great-power and total war become feasible. Players can see the world drifting toward war and act to slow or exploit it.

### Theatres and postures

Each war is split into theatres: land fronts (by region border), sea zones, orbital zones and a cyber theatre. In each theatre a side commits forces and picks a posture.

| Posture | What it does |
| --- | --- |
| Hold | Defend with maximum entrenchment, lowest losses |
| Attrit | Trade fire to wear down enemy forces and stockpiles |
| Strike infrastructure | Hit grids, ports, factories and logistics behind the front |
| Breakthrough | Concentrate to take ground; high losses, only works with a clear advantage |
| Interdict | Cut enemy supply lines, shipping or orbital traffic |
| Screen | Minimal presence, early warning only |

Territory changes only on a successful breakthrough. Because modern sensors and precision weapons favour defence, breakthroughs need large advantages in sensors, firepower and supply.

### The kill chain

Every daily combat tick resolves through three explicit steps per theatre:

1. **Detect.** Sensor coverage from satellites, drones, radar, signals intelligence and recon. Coverage is a percentage of enemy forces seen.
2. **Decide.** Targeting quality from command systems, automation and compute. Automated targeting shortens the cycle and raises the share of detected targets actually engaged.
3. **Strike.** Effective firepower from missiles, drones, artillery and aircraft, reduced by enemy hardening and air defence.

ECM, decoys and cyber attacks degrade each step. ASAT strikes remove satellite coverage, so a side that loses its satellites fights partly blind. Damage done = coverage x targeting quality x firepower x (1 - enemy hardening).

**The offence and countermeasure cycle.** Weapon classes rise and fall over time. Each class (drones, armour, aircraft, missiles, satellites) has an effectiveness that rises with its own techs and falls as countermeasure techs spread worldwide. Drones dominate the early game because cheap counters do not exist yet. As directed energy, jamming, interceptor drones and hardened formations diffuse, drones narrow into a specialist role, the way the tank's role narrowed under anti-tank weapons. Some new class then takes the lead. Doctrine has to keep up: a military built around the last war's winner falls behind.

**Sensor coverage.** Each theatre has a coverage value for each side, built from satellites, drones, radar and intelligence, and shown as a map mode. Strikes need coverage; ASAT and ECM tear it down. A blind army cannot hit anything it cannot see.

**Decision speed.** Automated targeting shortens the decide step. The faster side gets several strike cycles for each enemy cycle, which is the core information-age advantage.

**Communications: the network under the kill chain.** Detect, decide and strike are only as good as the links between them. Each theatre has a **network integrity** value built from satellite links, mesh radio, fibre and relay drones, and it multiplies every step of the kill chain. Networks can be jammed (ECM), cut (strikes on relays, ground stations and satellites) or hacked (cyber). A unit with severed comms loses automated targeting and coordination: it falls back to its own sensors and slow, manual decisions. Hardened and redundant networks cost more but degrade gracefully, which makes comms one of the most valuable and most targeted parts of a modern military. Automated targeting, already in service with systems like [Project Maven](https://en.wikipedia.org/wiki/Project_Maven), depends entirely on this layer.

**Attacks on military AI.** AI systems can be attacked directly, not just their networks. Following the categories in RAND Europe's report *Adversarial Artificial Intelligence* (2026), there are three kinds of attack:

- **Availability attacks** block access to the AI. Units lose automated targeting.
- **Integrity attacks** make the AI give wrong outputs: misidentified targets, wasted strikes, friendly fire, or strikes on civilians that cost legitimacy.
- **Privacy attacks** leak the model or its data, giving the attacker intelligence and a tech-theft bonus.

The damage grows with the unit's autonomy setting and shrinks with **reversionary modes** (a trained manual fallback), fast detection and fast repair. Attribution is hard, because a deliberate attack can look like a normal AI malfunction, which raises the risk of miscalculation. Attacks that spill onto nuclear command and control are a direct escalation risk.

**Deception and passive defence.** Decoys, spoofing, camouflage, dispersal, civilian-looking vehicles and underground facilities waste enemy strikes and protect forces from detection. They are cheap, so they are the poorer nation's counter to a rich nation's sensors. Hardened and deeply buried sites are nearly impossible to destroy by conventional means, which is one reason air campaigns alone rarely end wars.

### Logistics

Logistics is the core constraint. Soldiers who cannot be equipped cannot fight.

- Each unit consumes equipment, munitions, drones, fuel and spare parts every day, drawn from national stockpiles and production.
- Supplies must physically reach the theatre over the logistics network (rail, roads, ports, sea lanes), which can be interdicted. Rail, ports, fuel and depots are targets for long-range strikes and sabotage, and just-in-time networks are the most fragile under attack.
- **Just-in-time trade-off.** Lean, just-in-time logistics is efficient in peace but runs dry fast in a long war. Stockpiling costs money in peace but sustains war. Nations choose a doctrine.
- **Automation** multiplies equipment demand (drones and munitions are consumed fast) but also makes logistics more efficient through automated depots and transport.

**Defence industrial base and mobilisation.** Surge capacity comes from civilian industry, and it changes over time. A nation that has offshored manufacturing and is not geared for war production runs short of munitions quickly; one with massive industrial capacity (as China's shipbuilding shows) can out-produce it. Mobilisation policy converts civilian factories to war output, and automated factories convert fastest, so a robot economy is also a war economy. Reshoring industry is therefore a security policy as well as an economic one.

**Adaptation shocks.** A war, a lost campaign or a stockpile shortfall gives the affected nation an adaptation shock that fades over years. While it lasts, defence-industrial investment is cheaper and more popular, power blocs accept mobilisation, and new military and industrial policies unlock. This is how nations rearm after a failure, and it is the main way out of the Empty Arsenal situation.

**Magazines set the length of a war.** Stockpile depth is a visible strategic number. Recent wars burned years of interceptor and cruise missile production in weeks, with refills taking until the end of the decade (CSIS, *Rebuilding U.S. Missile Inventory*). AI targeting makes this sharper: when targeting gets about 10 times faster, munitions become the limit, and magazines empty faster (CSIS on Maven).

**Window of vulnerability.** Munition stocks and refill time are visible to rival intelligence. AI rivals get an opportunity bonus to act while your magazines are low.

**Cost-exchange readout.** Each strike campaign shows what the attacker spent, what the defender spent and what was destroyed, so players can see who is winning the war of attrition.

**Point-defence upkeep.** Defending a site against drones and missiles costs a flat yearly amount per province (the CBO estimates about $74M per base for counter-drone defence). Nobody can afford to defend everything, so each player draws their own coverage map.

**Sortie generation.** Airbases generate sorties, and missile salvos suppress them. Players choose between hardened shelters, dispersal and active defence. China starts with a large lead in hardened shelters (RAND, Hudson Institute).

### Forces and manpower

- Land, naval, air, drone and space forces are built from unit templates (see Units and manual control, and Platforms and modules).
- Manpower comes from the military pop and conscription. As automation grows, manpower needs shrink and capital needs grow, so robot armies favour rich nations.
- Nuclear weapons are a usable option. Each use raises global fallout and stability penalties; excessive use triggers a collapse age.

**Nuclear deterrence.** In the near term, a nuclear power is nearly immune to invasion of its homeland: attackers face an escalation risk no war goal justifies. Later, missile defence techs (a continental shield in the style of the planned Golden Dome) can erode the credibility of ICBM and SLBM deterrence, reopening the possibility of major war between nuclear powers. This is one of the most destabilising techs in the game.

**Occupation and insurgency.** Holding hostile territory is costly by default, because defence is favoured. The cost depends on the occupier: government type, willingness to use repression, surveillance capacity and domestic tolerance all change how well an occupier can suppress resistance. A surveillance state with few internal limits (China in Xinjiang) can break resistance that a democracy facing domestic pressure (the US in Afghanistan) cannot.

**Stabilisation capacity.** A national stat that grows with occupation and counter-insurgency experience and decays in peacetime, so nations forget what they learned (SIGAR's Afghanistan lessons). High capacity lowers occupation costs.

### Limited and total war

- **Limited war** has a declared goal (a province, a sphere change, a concession), is confined to the relevant theatres, and has an escalation cap. Both sides know what is at stake.
- **Total war** opens every theatre and allows any demand, at a huge cost to stability, economy and world standing.
- **Proxy war.** Players can fight inside another sphere without open war through arms supply, volunteers, PMCs and funding rebels.

**Escalation is not a ladder.** Intensity levels exist (gray zone, limited strikes, conventional war, strikes on the homeland, orbital war, nuclear use), but a war can start at any level, climb, drop back, or pause for talks. A conflict can run in phases: an exchange of strikes, a ceasefire and negotiations, then a new round, as in the pattern of recent US, Israeli and Iranian clashes. Each step up needs a justification and adds war exhaustion and diplomatic cost; each step down is an offer the other side can accept or exploit.

### Peace

Wars end through negotiated settlement, not a fixed war-score menu. Either side can propose a settlement built from the same clauses as treaties (territory, reparations, sphere changes, demilitarisation, tech transfer). Pressure to settle comes from war exhaustion, economic damage and internal power blocs. War score exists only as a guide to what the other side should accept, and AI uses it to decide.

**War exhaustion.** Exhaustion builds with casualties, economic damage and war length, at a rate set by government type and national ethos. Democracies tire faster but recover quickly once peace comes; autocracies hold out longer but break all at once when they do. Ethos and culture modify both: a people that sees a war as existential can fight with no holds barred (the US in Korea), while one that sees it as a foreign adventure can force a withdrawal despite military success (the US in Vietnam). The justification behind a war, and how it is sold through media, matter as much as its results.

**Peace tables.** Both sides, AI or human, put demands and concessions on a shared table. Leverage comes from occupied ground, blockades, war exhaustion and the backing of sphere allies. Tactical wins do not guarantee strategic ones: a weaker side that keeps a chokepoint closed or keeps launching strikes can win at the table despite losing battles.

### Units and manual control

- **Unit design.** Players build unit templates from equipment: infantry, armour, artillery, air defence, drone wings, electronic warfare, missile batteries, naval and space squadrons. Each template has a cost, an equipment bill and stats that feed the kill chain (sensor range, targeting, firepower, hardening, ECM).
- **Production.** Equipment comes from factories in the economy. A template only fields if its equipment can be produced and delivered.
- **Units on the map.** Units are visible on the province map and belong to a theatre.
- **Automated mode.** The player assigns units to a theatre and picks a posture; the theatre system moves and fights them.
- **Manual mode.** The player selects individual units and orders moves, attacks and strikes directly. Combat still resolves through the same kill chain, so manual play is about placement, timing and concentration, not a different rule set.
- Players can mix both: automate quiet theatres and take manual control of the one that matters.

For performance and for the AI, automated theatres are the default, and the AI always plays through them.

### Platforms and modules

A unit is a **platform** (infantry, armour, drone carrier, ship, aircraft, satellite) fitted with levelled **modules**, each representing one part of how it fights. Modules come from your tech and your supply chain, so a nation under chip bans fields worse sensors and autonomy. Module names are grounded in real programmes and trends: the shift from heavy mine-resistant vehicles to light wheeled vehicles, and new squad weapons meant to defeat near-peer body armour. An infantry template might look like this:

| Module | Example at start |
| --- | --- |
| Weaponry | Next-generation squad weapons (Lvl 1) |
| Vehicles | Light wheeled tactical vehicles (Lvl 1) |
| Sensors | Squad recon drones (Lvl 1) |
| ECM | Man-portable jammers (Lvl 1) |
| Autonomy | Crewed, drone-supported |

**Crewed or autonomous.** Each unit has an autonomy setting. More autonomy means less manpower and faster targeting, but more vulnerability to ECM and cyber attack, and a political cost in some national ethos types.

**Cost tiers.** Units range from cheap, attritable mass (drone swarms, loitering munitions, fast attack craft, mines) to exquisite assets (stealth aircraft, carriers, high-end interceptors). Which tier is worth buying changes by era through the countermeasure cycle. At the start, exquisite assets are losing value: expensive interceptors are spent against cheap drones and missiles at a ruinous cost-exchange ratio, and a weak force with standoff weapons and swarms can close a chokepoint and resist suppression. Nations then research ways to restore the balance (cheap interceptors, directed energy, new hardening), and the arms race continues.

**Contested domains.** In peer wars no side should expect lasting air or sea supremacy. Superiority fluctuates by theatre and over time, driven by the kill chain.

## Space

Space starts with Earth orbit and the Moon; Mars opens late. Orbit is contested territory, and the Moon is a separate map that grows from outposts into colonies that can break away. Interstellar travel is a very late possibility, reaching Alpha Centauri at most.

### Orbital zones

Orbital zones (LEO, MEO, GEO, cislunar space, lunar orbit, Lagrange points) hold satellites, stations and fleets.

- **Satellites** provide sensor coverage, communications, navigation and compute links. They feed the kill chain, trade efficiency and intelligence.
- **Launch capacity** is the bottleneck: launch sites and reusable vehicles set how much mass a nation can lift per month.
- **Space navies** are abstracted as fleet strength per orbital zone for now. Ship designs may come later.
- **Interdiction.** A dominant space navy can deny orbital access and police traffic, as the US Navy polices sea lanes today. Denied nations lose satellite coverage and lunar trade.
- **ASAT** weapons (ground-launched, co-orbital, lasers, cyber) destroy or blind satellites. Debris is not simulated, so orbit never becomes unusable.

**Orbital chokepoints.** GEO slots and Lagrange points are limited, valuable positions. Whoever controls them can tax other nations' satellites placed there or deny them outright, which cuts rivals' communications and sensor coverage and so weakens their kill chain.

**Orbital campaign.** Space war runs as its own theatre and is often the first move of a major war. Winning it blinds the enemy's kill chain and cuts their satellite communications and logistics.

### Lunar map and colonies

The Moon is a separate map of about 60 to 120 sites with resources (water ice, regolith metals, helium-3, rare earths, solar exposure).

1. **Outpost:** crew rotations, no pops. Needs Earth supply.
2. **Settlement:** permanent pops appear, mining and basic industry.
3. **Colony:** local production, its own market node, local politics.
4. **Developed colony:** forms a local identity (a frontier culture) and frontierist ideology.

Colonies are linked to Earth markets as trade nodes through launch and orbital lanes. As their local identity grows and grievances build (taxes, neglect, supply cut-offs), they can demand autonomy or declare independence. Colony war happens on the lunar map and in lunar orbit, and whoever controls the orbital zone controls supply.

**The Moon race.** At start nobody lives on the Moon; at most there is a small US or Chinese outpost. The first nation to build a self-sustaining outpost (one that no longer needs Earth supply for basics) gets first pick of lunar sites and a bonus toward triggering the Second Space Race era. This gives the early game a clear space objective.

**Space labour.** Early lunar outposts run on robots plus a small number of specialist pops. Bringing in settlers is expensive, but settlers are what turn an outpost into a colony. They are also the pops who develop a local identity and later push for independence, so every settler is both an investment and a future risk.

**Lunar resources.** Water ice becomes fuel and life support, helium-3 feeds fusion in the Early Fusion Age, and regolith is building material. Polar craters with ice are scarce prime sites, so the early Moon is a land grab.

**Orbital industry.** Zero-gravity factories make high-end goods (advanced semiconductors, fibre optics, pharmaceuticals) that sell at a premium on Earth markets.

**Space treaties.** Rival legal regimes decide who recognises whose claims: a US-led accords bloc against a China and Russia bloc. Joining one is a sphere lever in space, and claims outside your regime's recognition are open to challenge.

**Colonial charter types.**

| Charter | Grows by | Breakaway risk |
| --- | --- | --- |
| State outpost | Government funding | Low while funded |
| Corporate concession | Multinational profit | Medium: loyal to the company, not the state |
| Settler colony | Population growth | High: builds the strongest local identity |

**Mars.** Mars becomes viable only in the Second Space Race or later. It is a separate map like the Moon, a prestige marker, and an era trigger.

## Multinational corporations

Multinationals are a separate actor category: they own assets in many nations, chase profit and lobby governments. Players can charter one and play as it.

### How a multinational works

- **Assets:** buildings, mines, data centres, satellites and launch services across many nations.
- **Home nation:** the state that chartered it. It pays taxes there and is subject to its laws and sanctions, but can relocate headquarters.
- **Goals:** profit, market share and favourable regulation.
- **Tools:** invest, divest, lobby (adds approval to the tech oligarch and finance power blocs), license technology, hire PMCs to protect assets, and in charter states govern territory directly.
- **Risks:** nationalisation, sanctions, boycotts, capital controls, and sabotage by states.

### Playing as a multinational

A corporate player has no territory or army by default. It wins score through wealth, market share, technologies held and influence over governments. It can be a partner or a threat to nation players: it brings investment, but can move jobs out, lobby against policy and flee a country in crisis. This gives an extra seat in multiplayer that plays very differently from a nation.

**Corporate statelets.** In failed or collapsed regions, a multinational can charter a zone and govern it directly: its own security (PMCs), laws and taxes. Charter zones are playable mini-tags with a small territory, run by the multinational's player. Host nations and neighbours can recognise, tolerate or try to retake them.

**Contractor kill switch.** A multinational's satellite constellation or cloud can be throttled by its owner or its home government, switching off part of a nation's war or economy, as with the 2026 speed cap on Starshield in Ukraine (CSIS). Sovereign networks cost more but cannot be switched off by anyone else.

**Resource-for-security contracts.** PMCs can protect a regime in exchange for a mine concession or a monthly fee. This builds sway and income that sanctions cannot easily reach (CRS on Russia's Africa Corps).

Whether players can found a multinational mid-game, or only take an existing one, is still open (see Open questions).

## Multiplayer, AI and scoring

The game is built for about 8 players in a shared sandbox, with save and rejoin and hotjoin. Each player controls one nation or one multinational; there is no shared control and no anti-griefing rules. The AI must be good enough that solo play works.

### Multiplayer

- **Lobby:** host picks the playable majors and multinationals; empty slots are AI.
- **Hotjoin:** a player can take over an AI nation mid-game. The host sends the current save, then the joiner catches up on commands.
- **Save and rejoin:** any session can be saved and resumed with the same or different players.
- **Speed:** host-controlled, with a vote to pause. Typical play is 2 to 3 days per second.
- **Negotiation:** a diplomacy screen where players draft treaties clause by clause and send them for signature, alongside free chat. Informal deals happen in chat; binding deals go through treaties.

### AI

AI runs nations and multinationals with a utility-based design. Each AI nation has weighted goals (economy, sphere, security, ideology) set by its government type and current leader, and each month it scores the options available to it and picks those that best serve its goals. The target is a credible solo opponent, not a perfect one.

- **Personalities.** Each major has a default personality players can learn (Russia, China and India behave differently), and the host can randomise personalities per game so no two games play the same.
- **Leaders change goals.** A new leader from the succession system shifts the weights, so a coup or an election visibly changes how a nation behaves.
- **Difficulty.** On higher difficulties the AI may cheat slightly (cheaper costs, better information); on normal it plays by the same rules as players.
- **Cost.** AI decisions run monthly, staggered across nations, to stay inside the tick budget.

### Scoring

The game is a sandbox with scoring across all metrics. Score is recorded monthly and shown as a leaderboard and history graph.

| Category | Measured by |
| --- | --- |
| Economy | GDP, GDP per capita, growth, living standards |
| Influence | Sphere size and tier, treaty network, reserve currency share |
| Military | Military power, wars won, deterrence |
| Technology | Techs held, first-to-discover bonuses, era triggers |
| Stability | Legitimacy, low unrest, avoided revolutions |
| Space | Orbital control, colonies, launch capacity |
| Culture | Cultural reach, supernation formation |

All categories combine into one aggregate score, which is what the leaderboard ranks. Each category is also shown on its own so players can see where their score comes from. Players can still agree goals among themselves; the scoreboard is for reference.

## UI and UX

The map is the main screen, and every system opens into a full data screen from it. Readability is the overriding goal: Victoria II and EU5 both hide good systems behind screens that are hard to read. Every number has a breakdown tooltip that explains why it is what it is.

### Visual and information style

The look is information age: clean, modern dashboards in the style of an analyst's terminal or an intelligence briefing.

- **Headline first.** Each screen leads with 3 to 5 headline numbers and any warnings. Full detail is one click deeper.
- **Numbers with trends.** Key numbers carry sparklines, trend arrows and small charts, so the player sees direction as well as level.
- **The map is home.** Data overlays are map modes, and the news-site feed sits alongside.
- **Your own data is always accurate.** The player always sees true figures for their own nation. There is no unreliable or "cooked" domestic data, because not knowing what is happening at home is frustrating rather than interesting. Forecasts, estimated foreign data and belief gaps are covered under Information about the world.

**Shell and themed screens.** The base shell is glassmorphism with a light Frutiger Aero touch: glassy, translucent panes floating over the map. Each screen gets a themed skin that suits its domain without being garish:

| Screen | Skin |
| --- | --- |
| Markets and finance | Bloomberg-terminal style: dense, dark, tabular, live tickers |
| Military | Situation room: theatre maps, status boards, threat indicators |
| News feed | Editorial: a news-site layout with headlines and images |
| Economy | Dashboard: headline numbers, sparklines and charts |

All skins share one design language (typefaces, colour tokens and components), so the game feels coherent rather than like four separate apps.

**Implementation risk.** Real-time blur is expensive on the GPU, and translucent panes can be hard to read over a busy map. Mitigations: a setting that swaps glass for solid panes, minimum contrast rules for text on glass, and a darkened, simplified map behind open screens.

**Map style.** Satellite imagery for the terrain mode and clean vector styling for data modes. A static night-lights map mode shows city lights that go dark in sabotaged, blacked-out or collapsed regions. There is no moving day and night cycle on the main map, because it is disorienting.

**Era accents (mild).** The UI shifts slightly by era through colour accents and small effects, and takes on a slightly degraded, worn look during collapse ages. This stays deliberately small: anything larger risks becoming a separate skin per era, which is out of scope.

**Monthly briefing.** Once a month, an optional briefing screen collects the key forecasts, warnings and news in one place, so the player can catch up without hunting through screens.

**Watchlist.** Any number in the game can be pinned to a personal dashboard panel that stays on screen.

**Audio identity.** Interface chimes, newsroom stings for major headlines, a situation-room ambience on military screens, and music that shifts with the era and with world tension.

### Events and news

- **Events** are handled as in HOI4: important ones pop up and pause the game, minor ones go to an alert feed. Which happens depends on the event.
- **International news.** A small in-game news site, styled like real news websites, reports world events: wars, elections, crashes, treaties, breakthroughs. It is how players learn what other players and the AI are doing, and it adds to verisimilitude.
  - **Diegetic event framing.** Each event carries a source-type tag that picks one of about six presentation templates. The mechanics are identical; only the frame changes, so the cost is low.
    - Breaking-news alert: public world events.
    - Intercepted cable or intelligence report: redacted lines and a confidence rating.
    - Cabinet memo: from a named minister, with options that reflect their power bloc's interests.
    - Diplomatic cable: messages from other governments.
    - Market flash: crashes, rate moves and commodity shocks.
    - Situation-room alert: military and security events.

### Screens

Lessons from Victoria II, screen by screen:

| Screen | Victoria II verdict | Design here |
| --- | --- | --- |
| Production | Terrible but fast to scan; building is just shift-clicking | Keep it fast to scan and fast to build in (bulk build with one click), but readable: firms grouped by sector with profit, staffing and automation at a glance |
| Budget | Well designed | Emulate it, adding the winners-and-losers readout for each tax and spending line |
| Economy (new) | Data scattered across tabs | Trade and macroeconomic levers bundled together, plus pop wages and need fulfilment (life and everyday needs) |
| Demographics (new) | Population tab readable only to experts | A census report: population, age structure, culture, language, religion, migration, education |
| Politics | Too rigid because of decisions | Power blocs, ideologies and dominant issues (moved here from population), legitimacy and succession; fewer fixed decisions, more open policy choices |
| Research | Mediocre | Investment by sector, diffusion and licensing status, and what rivals hold, on one screen |
| Diplomacy | The top-bar tab is never used | No top-bar tab. Diplomacy happens by right-clicking a country, with sway, treaties and relations in that panel |
| Military | Mediocre | Theatres, unit templates, stockpiles and the cost-exchange readout, with clear supply and coverage status |

### Onboarding

- No tutorial scenario and no advisor. Players learn from good tooltips and an in-game encyclopedia that explains every system and links from any tooltip.
- **China is the recommended learning nation**, matching its baseline difficulty.
- Complex systems (espionage, multinationals, space) start hidden or locked and appear when they become relevant, so a new player is not shown everything at once.

## Technical architecture

The game is built in Unity with C#. The simulation core is a plain, engine-independent C# library: deterministic, headless-capable and data-oriented. Unity handles only rendering, UI, input and audio. Multiplayer uses lockstep, the model Paradox games use: every machine runs the full simulation and only player commands cross the network.

&#91;embedded content: architecture · deterministic lockstep\]

The simulation core never references Unity types (no `MonoBehaviour`, `Vector3` or `Mathf`), so it can run in tests, on a dedicated server or in a benchmark exactly as it runs in the game.

### Determinism rules

Lockstep only works if every machine computes exactly the same result. These rules apply to all code in the simulation core.

- **No floating point in the sim.** Use fixed-point numbers stored in `long` (for example 4 decimal places), through a fixed-point maths library or a small one of our own. `float` and `double` are allowed only in rendering.
- **One seeded random generator** owned by the sim, advanced in a fixed order. Never use `UnityEngine.Random`, `System.Random` shared across systems, or system time.
- **Fixed iteration order.** Iterate arrays by index. Never iterate a `Dictionary` or `HashSet` in the sim.
- **Deterministic parallelism only.** Split work into fixed partitions (for example by state id) and combine results in a fixed order.
- **State hash every tick.** Each client hashes key state and sends it to the host. A mismatch flags a desync and triggers a resync from the host's save.
- **Determinism test in CI:** run the same scenario twice with the same commands and compare hashes after 10 years.

### Data layout

State is stored as **structure of arrays**: one array per field, indexed by entity id, instead of one C# object per pop. For example, pops are `int[] size`, `short[] culture`, `byte[] type`, `long[] wealth`, and so on. This keeps memory compact, avoids garbage collection pauses, makes loops cache-friendly, and makes saving a near-direct dump of the arrays. Entities refer to each other by integer index, never by object reference. Hot loops can later move to Unity's Burst compiler and job system if profiling shows the need, as long as they keep the determinism rules.

### Performance budget

At top speed of about 10 days per second, each tick has 100 ms. Rough budget, to be checked with benchmarks early:

| Job | Scale | Target per tick |
| --- | --- | --- |
| Markets and trade flows | 25 markets x 50 goods, about 300 routes | under 5 ms |
| Combat and logistics | active theatres only | under 10 ms |
| Weekly pop jobs, staggered over 7 days | about 13,000 pops a day | under 20 ms |
| Monthly jobs, staggered over 30 days | about 3,000 pops a day | under 20 ms |
| AI, staggered | 1 to 3 nations a day | under 20 ms |

Use BenchmarkDotNet for hot loops, a headless benchmark that runs 10 game years, and avoid allocations inside the tick.

### Networking and saves

- Clients send commands to the host, stamped for a future tick (input delay of a few ticks).
- The host orders all commands and broadcasts them. A tick runs only when every client has that tick's commands.
- Library: LiteNetLib for direct connections, or Steamworks.NET for Steam lobbies and relay. Traffic is tiny because only commands travel.
- **Hotjoin and rejoin:** the host sends a save plus the commands since it; the joiner fast-forwards, then joins lockstep.
- **Saves:** MessagePack serialisation of the state arrays, compressed and versioned.

### Rendering and UI

- **Map:** a province-ID texture where each pixel's colour encodes its province. A shader looks up a colour per province from a small lookup texture, so switching map modes is just swapping one texture. This makes dozens of map modes cheap.
- Terrain, borders, rivers and labels are layered on top for the eye-candy modes.
- The renderer reads a snapshot of the state the sim publishes after each tick, so rendering never blocks the sim thread.
- UI in Unity's UI Toolkit; developer tools in a debug overlay.

### Project structure

- `Sim.Core`: a plain C# class library with no Unity references. All rules, state and the tick.
- `Sim.Scenario`: data files (map, pops, nations, goods, techs) and a compiler that turns them into the binary start state.
- `Sim.Net`: lockstep protocol, lobby, hotjoin.
- `Game.Unity`: the Unity project: rendering, UI, input, audio. It references `Sim.Core` as a compiled library.
- `Tools`: map tools, benchmarks, determinism tests (run under plain .NET, outside Unity).

Since moddability is not a goal, data files can be simple (JSON or CSV) and compiled at build time, with no scripting layer.

## Roadmap and MVP

Build the game in phases, each ending in something playable, and prove the hardest technical risk (deterministic lockstep at scale) first. No dates are set; this is a long hobby project and each phase ends when its exit test passes.

1. **Phase 0, technical spike.** Headless C# sim core (a plain library outside Unity) with structure-of-arrays pops, fixed-point maths, a daily tick and staggered jobs on a generated map with 3,000 provinces and 90,000 pops.
   - Exit test: 10 game years run at under 100 ms per tick, and two runs produce identical hashes.
2. **Phase 1, the economic toy.** Unity province map rendering with 3 map modes, 4 playable majors (US, China, Russia, EU states as a group), regional markets with trade routes, 20 goods, pop types, basic automation and unemployment.
   - Exit test: a 20-year solo run where prices, unemployment and growth respond sensibly to tariffs and automation.
3. **Phase 2, multiplayer MVP.** Lockstep networking, lobby, save and rejoin, treaties with trade and finance clauses, sway and spheres.
   - Exit test: 4 players finish a 3-hour session without a desync.
4. **Phase 3, politics and identity.** Ideologies, power blocs, elections, unrest and revolutions, assimilation, hybrid cultures, migration, money and central banks, the US hard times situation.
   - Exit test: the US can reverse or deepen its decline depending on player choices.
5. **Phase 4, war.** Unit design and production, theatres with automated and manual control, kill chain, logistics, cyber and covert operations, limited versus total war, negotiated peace.
6. **Phase 5, AI and full Earth.** Utility AI good enough for solo play, all possible majors, India and the Gulf, multinationals as actors, eras and collapse ages, hotjoin.
7. **Phase 6, space.** Orbital zones, ASAT, launch capacity, the lunar map, colonies and independence.
8. **Phase 7 onward, depth and polish.** Playable multinationals, supernation pipeline, more situations, climate, eye-candy map modes, later eras and fusion.

**Locked MVP: phases 0 to 2.** Confirmed scope for the first build:

- **Phase 0:** the deterministic headless simulation foundation.
- **Phase 1:** the Earth economy.
- **Phase 2:** the multiplayer sphere and treaty sandbox.
- **Four majors:** the United States, China, Russia and Europe (the European states played as one group for the MVP; separate tags come later).
- **Earth only:** no space, and no warfare beyond a placeholder. War arrives in Phase 4.

If the MVP is fun to negotiate over, the rest of the game is built on solid ground. If it is not, it is far cheaper to find out then.

## Open questions

- [ ] **Founding multinationals.** Can players found a new multinational mid-game, or only take over an existing one?
- [ ] **Further majors.** Which other nations, if any, could become a dominating national community and deserve full content?
- [ ] **More situations** to pitch and add.
- [ ] **Russia's power balance.** The starting clout of the FSB, the Army and the Oligarchs.
- [ ] **Taiwan's absorption.** How it happened in the early 2030s (blockade, negotiation or war), and what it left behind (sanctions, refugees, the chip industry).
- [ ] **Score aggregation.** How each track is weighted inside the single score.

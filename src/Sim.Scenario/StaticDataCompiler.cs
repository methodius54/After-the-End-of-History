using System;
using System.Collections.Generic;
using Sim.Core;
using Sim.Core.Data;

namespace Sim.Scenario
{
    /// <summary>
    /// Builds <see cref="StaticData"/> from the CSV files in a data directory (the repo's
    /// <c>data/</c>): products, buildings, lines, line inputs, generations, learning groups and
    /// the needs basket. Checks every cross-reference and range on the way, and reports the
    /// first problem with its file and line.
    /// </summary>
    /// <remarks>
    /// Runs once at load time, not in a tick, so it can use lists, dictionaries and strings.
    /// Dictionaries are only looked up, never iterated, so the result doesn't depend on hash
    /// order: tables come out in file order (lines grouped by building, in building order).
    /// </remarks>
    public static class StaticDataCompiler
    {
        public static StaticData Load(string directory)
        {
            var products = ReadProducts(CsvTable.Read(directory, "products.csv"), out var productIds);
            var buildingTable = CsvTable.Read(directory, "buildings.csv");
            var lineTable = CsvTable.Read(directory, "lines.csv");
            var inputTable = CsvTable.Read(directory, "line_inputs.csv");
            var generationTable = CsvTable.Read(directory, "generations.csv");
            var learning = ReadLearningGroups(CsvTable.Read(directory, "learning_groups.csv"));
            var capitalClasses = ReadCapitalClasses(CsvTable.Read(directory, "capital_classes.csv"), out var capitalClassIds);

            var buildings = ReadBuildings(buildingTable, out var buildingIds);
            var lineRows = GroupLinesByBuilding(lineTable, buildings, buildingIds);
            var lines = ReadLines(lineRows, inputTable, products, productIds, buildings, learning, capitalClassIds, out var lineIds, out var lineLearning);
            var generations = ReadGenerations(generationTable, lines, lineIds, lineLearning, buildings, buildingIds, productIds, learning);
            var needs = ReadNeeds(CsvTable.Read(directory, "needs.csv"), productIds);

            var budget = ReadBudget(CsvTable.Read(directory, "budget_categories.csv"), CsvTable.Read(directory, "budget_products.csv"), productIds, products, needs);
            var occupations = ReadOccupations(CsvTable.Read(directory, "occupations.csv"));

            var statuses = ReadStatuses(CsvTable.Read(directory, "employment_statuses.csv"));
            var substitutions = ReadSubstitutions(CsvTable.Read(directory, "substitutions.csv"), productIds, products);
            return new StaticData(products, buildings, lines, generations, needs, capitalClasses, budget, occupations, statuses, substitutions);
        }

        // ---- Products ----

        private static ProductTable ReadProducts(CsvTable csv, out Dictionary<string, int> ids)
        {
            var table = new ProductTable(csv.Rows.Count);
            ids = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < csv.Rows.Count; i++)
            {
                var row = csv.Rows[i];
                string id = row.RequiredText("id");
                if (ids.ContainsKey(id))
                    throw row.Error($"product '{id}' is listed twice");
                ids.Add(id, i);

                table.Id[i] = id;
                table.Name[i] = row.RequiredText("name");
                table.Unit[i] = row.RequiredText("unit");
                table.Kind[i] = ParseKind(row);
                table.Tier[i] = ParseTier(row);
                table.Pricing[i] = ParsePricing(row);
                table.ReferencePrice[i] = Positive(row, "reference_price");
                table.Batch[i] = Positive(row, "batch");
                table.DailyRate[i] = Positive(row, "daily_rate");
                table.IsStrategic[i] = row.YesNo("strategic");
                table.IsMadeToOrder[i] = row.YesNo("made_to_order");
                table.LeadTimeMonths[i] = row.Int("lead_time_months");
                if (table.IsMadeToOrder[i] != table.LeadTimeMonths[i] > 0)
                    throw row.Error("made-to-order goods need a lead time, and only they have one");
                table.Markup[i] = row.Fixed("markup");
                if (table.Markup[i] < Sim.Core.Fixed.Zero || (table.Pricing[i] != PricingRegime.Markup && table.Markup[i] != Sim.Core.Fixed.Zero))
                    throw row.Error("markup must be 0 or more, and only markup-priced goods have one");
                table.IsDigital[i] = row.YesNo("digital");
                if (table.IsDigital[i] && table.Kind[i] != ProductKind.Service)
                    throw row.Error("only service categories can be digital");
                table.QualityRefUse[i] = row.Fixed("quality_ref_use");
                if ((table.Kind[i] == ProductKind.Service) != (table.QualityRefUse[i] > Sim.Core.Fixed.Zero) || table.QualityRefUse[i] < Sim.Core.Fixed.Zero)
                    throw row.Error("service categories need a positive quality_ref_use, and only they have one");
            }
            return table;
        }

        private static ProductKind ParseKind(CsvRow row) => row.Text("kind") switch
        {
            "good" => ProductKind.Good,
            "network" => ProductKind.Network,
            "service" => ProductKind.Service,
            var other => throw row.Error($"kind '{other}' is not good, network or service"),
        };

        private static GoodTier ParseTier(CsvRow row) => row.Text("tier") switch
        {
            "raw" => GoodTier.Raw,
            "intermediate" => GoodTier.Intermediate,
            "advanced" => GoodTier.Advanced,
            "consumer" => GoodTier.Consumer,
            "military" => GoodTier.Military,
            "housing" => GoodTier.Housing,
            "none" => GoodTier.None,
            var other => throw row.Error($"tier '{other}' is unknown"),
        };

        private static PricingRegime ParsePricing(CsvRow row) => row.Text("pricing") switch
        {
            "benchmark" => PricingRegime.Benchmark,
            "network" => PricingRegime.Network,
            "markup" => PricingRegime.Markup,
            "rent" => PricingRegime.Rent,
            "service" => PricingRegime.Service,
            var other => throw row.Error($"pricing '{other}' is unknown"),
        };

        // ---- Buildings ----

        private static BuildingTable ReadBuildings(CsvTable csv, out Dictionary<string, int> ids)
        {
            var table = new BuildingTable(csv.Rows.Count);
            ids = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < csv.Rows.Count; i++)
            {
                var row = csv.Rows[i];
                string id = row.RequiredText("id");
                if (ids.ContainsKey(id))
                    throw row.Error($"building '{id}' is listed twice");
                ids.Add(id, i);
                table.Id[i] = id;
                table.Name[i] = row.RequiredText("name");
                table.Category[i] = row.RequiredText("category");
                table.StateOwnedOnly[i] = row.YesNo("state_owned_only");
                table.DefaultPriority[i] = row.YesNo("priority");
                table.EquivalentFirms[i] = row.Int("equivalent_firms");
                if (table.EquivalentFirms[i] < 1)
                    throw row.Error("equivalent_firms must be at least 1");
            }
            return table;
        }

        /// <summary>Line rows in building order (file order within a building), with each building's range filled in.</summary>
        private static List<CsvRow> GroupLinesByBuilding(CsvTable csv, BuildingTable buildings, Dictionary<string, int> buildingIds)
        {
            var perBuilding = new List<CsvRow>[buildings.Count];
            for (int b = 0; b < buildings.Count; b++)
                perBuilding[b] = new List<CsvRow>();

            foreach (var row in csv.Rows) // a List: ordered
            {
                string building = row.RequiredText("building");
                if (!buildingIds.TryGetValue(building, out int b))
                    throw row.Error($"unknown building '{building}'");
                perBuilding[b].Add(row);
            }

            var ordered = new List<CsvRow>();
            for (int b = 0; b < buildings.Count; b++)
            {
                if (perBuilding[b].Count == 0)
                    throw new ScenarioDataException(csv.FileName, $"building '{buildings.Id[b]}' has no lines");
                buildings.LineStart[b] = ordered.Count;
                buildings.LineCount[b] = perBuilding[b].Count;
                ordered.AddRange(perBuilding[b]);
            }
            return ordered;
        }

        // ---- Lines and inputs ----

        private static LineTable ReadLines(List<CsvRow> rows, CsvTable inputCsv, ProductTable products,
            Dictionary<string, int> productIds, BuildingTable buildings, Dictionary<string, (Fixed Rate, Fixed Floor)> learning,
            Dictionary<string, int> capitalClassIds, out Dictionary<string, int> lineIds, out string[] lineLearning)
        {
            // Inputs grouped by line id, keeping file order.
            var inputsByLine = new Dictionary<string, List<CsvRow>>(StringComparer.Ordinal);
            foreach (var row in inputCsv.Rows)
            {
                string key = row.RequiredText("building") + "/" + row.RequiredText("line");
                if (!inputsByLine.TryGetValue(key, out var list))
                    inputsByLine.Add(key, list = new List<CsvRow>());
                list.Add(row);
            }

            var table = new LineTable(rows.Count, inputCsv.Rows.Count);
            lineIds = new Dictionary<string, int>(StringComparer.Ordinal);
            lineLearning = new string[rows.Count];
            int nextInput = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                string building = row.RequiredText("building");
                string id = building + "/" + row.RequiredText("line");
                if (lineIds.ContainsKey(id))
                    throw row.Error($"line '{id}' is listed twice");
                lineIds.Add(id, i);

                table.Id[i] = id;
                table.Building[i] = BuildingIndex(buildings, building);
                table.Output[i] = Product(row, "output", productIds);
                table.OutputQty[i] = Positive(row, "output_qty");
                table.ElectricityAt0[i] = NonNegative(row, "electricity_at0");
                table.Path[i] = row.Text("path") switch
                {
                    "physical" => AutomationPath.Physical,
                    "cognitive" => AutomationPath.Cognitive,
                    var other => throw row.Error($"path '{other}' is not physical or cognitive"),
                };
                table.StaffAt0[i] = Positive(row, "staff_at0");
                table.StaffAt100[i] = Positive(row, "staff_at100");
                ParseMix(row, "mix_at0", table.MixAt0, i * DataCounts.Occupations);
                ParseMix(row, "mix_at100", table.MixAt100, i * DataCounts.Occupations);
                table.UpkeepProduct[i] = Product(row, "upkeep_product", productIds);
                table.UpkeepAt0[i] = NonNegative(row, "upkeep_at0");
                table.UpkeepAt100[i] = NonNegative(row, "upkeep_at100");
                table.RobotsAt100[i] = NonNegative(row, "robots_at100");
                table.BaseAutomation2037[i * DataCounts.Majors + (int)Major.UnitedStates] = Share(row, "base_auto_us");
                table.BaseAutomation2037[i * DataCounts.Majors + (int)Major.Europe] = Share(row, "base_auto_eu");
                table.BaseAutomation2037[i * DataCounts.Majors + (int)Major.China] = Share(row, "base_auto_cn");
                table.BaseAutomation2037[i * DataCounts.Majors + (int)Major.Russia] = Share(row, "base_auto_ru");
                string capitalClass = row.RequiredText("capital_class");
                if (!capitalClassIds.TryGetValue(capitalClass, out table.CapitalClass[i]))
                    throw row.Error($"unknown capital class '{capitalClass}'");
                LearningGroup(row, "learning", learning); // checked here; used by the implicit generation
                lineLearning[i] = row.Text("learning");

                table.InputStart[i] = nextInput;
                if (inputsByLine.TryGetValue(id, out var inputRows))
                {
                    var seen = new HashSet<int>();
                    foreach (var inputRow in inputRows) // a List: ordered
                    {
                        int product = Product(inputRow, "product", productIds);
                        if (!seen.Add(product))
                            throw inputRow.Error($"'{products.Id[product]}' is listed twice for line '{id}'");
                        if (product == table.Output[i])
                            throw inputRow.Error($"line '{id}' consumes its own output");
                        table.InputProduct[nextInput] = product;
                        table.InputQty[nextInput] = Positive(inputRow, "qty");
                        nextInput++;
                    }
                    inputsByLine.Remove(id);
                }
                table.InputCount[i] = nextInput - table.InputStart[i];
            }

            foreach (var leftover in inputCsv.Rows) // report inputs for lines that don't exist
            {
                string key = leftover.Text("building") + "/" + leftover.Text("line");
                if (inputsByLine.ContainsKey(key))
                    throw leftover.Error($"input for unknown line '{key}'");
            }
            return table;
        }

        private static void ParseMix(CsvRow row, string column, Fixed[] mix, int offset)
        {
            string text = row.RequiredText(column);
            int total = 0;
            foreach (string token in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int occupation = token[0] switch
                {
                    'F' => (int)Occupation.Farmers,
                    'L' => (int)Occupation.Labourers,
                    'V' => (int)Occupation.ServiceWorkers,
                    'S' => (int)Occupation.Skilled,
                    'M' => (int)Occupation.Military,
                    'O' => (int)Occupation.Officials,
                    'P' => (int)Occupation.Professionals,
                    'T' => (int)Occupation.Technologists,
                    _ => throw row.Error($"'{column}': unknown occupation letter in '{token}'"),
                };
                if (!int.TryParse(token.Substring(1), System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out int percent))
                    throw row.Error($"'{column}': '{token}' is not a letter and a whole percentage");
                if (mix[offset + occupation] != Fixed.Zero)
                    throw row.Error($"'{column}': '{token[0]}' appears twice");
                mix[offset + occupation] = Fixed.FromRatio(percent, 100);
                total += percent;
            }
            if (total != 100)
                throw row.Error($"'{column}' adds up to {total}%, not 100%");
        }

        // ---- Generations ----

        private static GenerationTable ReadGenerations(CsvTable csv, LineTable lines, Dictionary<string, int> lineIds, string[] lineLearning,
            BuildingTable buildings, Dictionary<string, int> buildingIds, Dictionary<string, int> productIds,
            Dictionary<string, (Fixed Rate, Fixed Floor)> learning)
        {
            // Expand "*" to every line of the building, then collect rows per line.
            var perLine = new List<CsvRow>[lines.Count];
            for (int l = 0; l < lines.Count; l++)
                perLine[l] = new List<CsvRow>();
            int modifierCount = 0;
            foreach (var row in csv.Rows)
            {
                string building = row.RequiredText("building");
                if (!buildingIds.TryGetValue(building, out int b))
                    throw row.Error($"unknown building '{building}'");
                string line = row.RequiredText("line");
                int expanded;
                if (line == "*")
                {
                    for (int l = buildings.LineStart[b]; l < buildings.LineStart[b] + buildings.LineCount[b]; l++)
                        perLine[l].Add(row);
                    expanded = buildings.LineCount[b];
                }
                else
                {
                    if (!lineIds.TryGetValue(building + "/" + line, out int l))
                        throw row.Error($"unknown line '{building}/{line}'");
                    perLine[l].Add(row);
                    expanded = 1;
                }
                modifierCount += expanded * SplitModifiers(row).Length;
            }

            int generationCount = 0;
            for (int l = 0; l < lines.Count; l++)
                generationCount += Math.Max(1, perLine[l].Count);

            var table = new GenerationTable(generationCount, modifierCount);
            int next = 0, nextModifier = 0;
            for (int l = 0; l < lines.Count; l++)
            {
                lines.GenerationStart[l] = next;
                if (perLine[l].Count == 0)
                {
                    // Implicit single base generation.
                    var group = learning[lineLearning[l]];
                    table.Line[next] = l;
                    table.Number[next] = 1;
                    table.Name[next] = "Standard";
                    table.Unlock[next] = TechUnlock.Known;
                    table.IsBase[next] = true;
                    table.AutomationCeiling[next] = Fixed.One;
                    table.LearningRate[next] = group.Rate;
                    table.LearningFloor[next] = group.Floor;
                    table.ModifierStart[next] = nextModifier;
                    next++;
                }
                else
                {
                    perLine[l].Sort((a, b) => a.Int("gen").CompareTo(b.Int("gen"))); // gen numbers are unique per line, so the sort is deterministic
                    int bases = 0;
                    for (int k = 0; k < perLine[l].Count; k++)
                    {
                        var row = perLine[l][k];
                        int number = row.Int("gen");
                        if (number != k + 1)
                            throw row.Error($"line '{lines.Id[l]}' generations must be numbered 1, 2, 3 without gaps");
                        var group = LearningGroup(row, "learning", learning);
                        table.Line[next] = l;
                        table.Number[next] = (byte)number;
                        table.Name[next] = row.RequiredText("name");
                        table.Unlock[next] = row.Text("unlock") switch
                        {
                            "known" => TechUnlock.Known,
                            "tech" => TechUnlock.Tech,
                            var other => throw row.Error($"unlock '{other}' is not known or tech"),
                        };
                        table.IsBase[next] = row.YesNo("base");
                        if (table.IsBase[next]) bases++;
                        table.AutomationCeiling[next] = Share(row, "ceiling");
                        table.LearningRate[next] = group.Rate;
                        table.LearningFloor[next] = group.Floor;
                        table.ModifierStart[next] = nextModifier;
                        foreach (string modifier in SplitModifiers(row))
                        {
                            ParseModifier(row, modifier, productIds, table, nextModifier);
                            nextModifier++;
                        }
                        table.ModifierCount[next] = nextModifier - table.ModifierStart[next];
                        next++;
                    }
                    if (bases != 1)
                        throw new ScenarioDataException(csv.FileName, $"line '{lines.Id[l]}' has {bases} base generations, not 1");
                }
                lines.GenerationCount[l] = next - lines.GenerationStart[l];
                if (lines.GenerationCount[l] > DataCounts.GenerationsPerLine)
                    throw new ScenarioDataException(csv.FileName,
                        $"line '{lines.Id[l]}' has {lines.GenerationCount[l]} generations; establishments hold at most {DataCounts.GenerationsPerLine}");
            }
            return table;
        }

        private static string[] SplitModifiers(CsvRow row) =>
            row.Text("modifiers").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);

        private static void ParseModifier(CsvRow row, string text, Dictionary<string, int> productIds,
            GenerationTable table, int index)
        {
            int opAt = text.IndexOfAny(new[] { '*', '+', '=' });
            if (opAt <= 0 || opAt == text.Length - 1)
                throw row.Error($"modifier '{text}' needs a target, an operator (* + =) and a value");

            string target = text.Substring(0, opAt);
            table.ModifierProduct[index] = -1;
            if (target.StartsWith("input:", StringComparison.Ordinal))
            {
                string product = target.Substring("input:".Length);
                if (!productIds.TryGetValue(product, out int p))
                    throw row.Error($"modifier '{text}': unknown product '{product}'");
                table.ModifierTargetKind[index] = ModifierTarget.Input;
                table.ModifierProduct[index] = p;
            }
            else
            {
                table.ModifierTargetKind[index] = target switch
                {
                    "output" => ModifierTarget.Output,
                    "staff" => ModifierTarget.Staff,
                    "electricity" => ModifierTarget.Electricity,
                    "upkeep" => ModifierTarget.Upkeep,
                    "compute" => ModifierTarget.Compute,
                    "wind_potential" => ModifierTarget.WindPotential,
                    "inputs" => ModifierTarget.AllInputs,
                    _ => throw row.Error($"modifier '{text}': unknown target '{target}'"),
                };
            }

            table.ModifierOperation[index] = text[opAt] switch
            {
                '*' => ModifierOp.Multiply,
                '+' => ModifierOp.Add,
                _ => ModifierOp.Set,
            };
            string valueText = text.Substring(opAt + 1);
            if (!FixedParser.TryParse(valueText, out var value, out string? problem) || value < Fixed.Zero)
                throw row.Error($"modifier '{text}': value '{valueText}' is {problem ?? "negative"}");
            table.ModifierValue[index] = value;
        }

        // ---- Learning groups and needs ----

        private static Dictionary<string, (Fixed Rate, Fixed Floor)> ReadLearningGroups(CsvTable csv)
        {
            var groups = new Dictionary<string, (Fixed, Fixed)>(StringComparer.Ordinal);
            foreach (var row in csv.Rows)
            {
                string id = row.RequiredText("id");
                if (groups.ContainsKey(id))
                    throw row.Error($"learning group '{id}' is listed twice");
                groups.Add(id, (Share(row, "rate"), Share(row, "floor")));
            }
            return groups;
        }

        private static (Fixed Rate, Fixed Floor) LearningGroup(CsvRow row, string column,
            Dictionary<string, (Fixed Rate, Fixed Floor)> learning)
        {
            string id = row.RequiredText(column);
            if (!learning.TryGetValue(id, out var group))
                throw row.Error($"unknown learning group '{id}'");
            return group;
        }

        private static CapitalClassTable ReadCapitalClasses(CsvTable csv, out Dictionary<string, int> ids)
        {
            var table = new CapitalClassTable(csv.Rows.Count);
            ids = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < csv.Rows.Count; i++)
            {
                var row = csv.Rows[i];
                string id = row.RequiredText("id");
                if (ids.ContainsKey(id))
                    throw row.Error($"capital class '{id}' is listed twice");
                ids.Add(id, i);
                table.Id[i] = id;
                table.Kappa[i] = Positive(row, "kappa");
                table.BuildMonths[i] = row.Int("build_months");
                if (table.BuildMonths[i] <= 0)
                    throw row.Error("'build_months' must be positive");
                table.Wear[i] = Share(row, "wear");
            }
            return table;
        }

        private static NeedsTable ReadNeeds(CsvTable csv, Dictionary<string, int> productIds)
        {
            var table = new NeedsTable(csv.Rows.Count);
            var seen = new HashSet<int>();
            for (int i = 0; i < csv.Rows.Count; i++)
            {
                var row = csv.Rows[i];
                table.Product[i] = Product(row, "product", productIds);
                if (!seen.Add(table.Product[i]))
                    throw row.Error("product is listed twice");
                table.QtyPerPersonYear[i] = Positive(row, "qty_per_person_year");
            }
            return table;
        }

        private static SubstitutionTable ReadSubstitutions(CsvTable csv, Dictionary<string, int> productIds, ProductTable products)
        {
            var table = new SubstitutionTable(csv.Rows.Count);
            var seen = new HashSet<int>();
            for (int i = 0; i < csv.Rows.Count; i++)
            {
                var row = csv.Rows[i];
                int from = Product(row, "from", productIds);
                if (!seen.Add(from))
                    throw row.Error("'from' is listed twice");
                if (products.Tier[from] == GoodTier.Housing)
                    throw row.Error("housing has no substitute (spec 7.6)");
                table.From[i] = from;
                table.To[i] = row.Text("to").Length == 0 ? -1 : Product(row, "to", productIds);
                if (table.To[i] == from)
                    throw row.Error("a product can't substitute for itself");
                string units = row.RequiredText("units_per_unit");
                table.ByValue[i] = units == "value";
                if (table.ByValue[i] && table.To[i] < 0)
                    throw row.Error("'value' needs a substitute in 'to'");
                table.UnitsPerUnit[i] = table.ByValue[i] ? Fixed.Zero : table.To[i] < 0 ? NonNegative(row, "units_per_unit") : Positive(row, "units_per_unit");
                table.MaxShare[i] = Share(row, "max_share");
            }
            return table;
        }

        // ---- Household budgets and occupations ----

        private static readonly string[] BandColumns = { "under_10k", "from_10k_to_30k", "from_30k_to_80k", "over_80k" };

        private static BudgetTable ReadBudget(CsvTable categories, CsvTable products, Dictionary<string, int> productIds,
            ProductTable productTable, NeedsTable needs)
        {
            var ids = new Dictionary<string, int>();
            var byCategory = new List<CsvRow>[categories.Rows.Count];
            for (int i = 0; i < categories.Rows.Count; i++)
            {
                string id = categories.Rows[i].RequiredText("id");
                if (ids.ContainsKey(id))
                    throw categories.Rows[i].Error($"budget category '{id}' is listed twice");
                ids[id] = i;
                byCategory[i] = new List<CsvRow>();
            }
            foreach (var row in products.Rows)
            {
                string category = row.RequiredText("category");
                if (!ids.TryGetValue(category, out int c))
                    throw row.Error($"unknown budget category '{category}'");
                byCategory[c].Add(row);
            }

            var table = new BudgetTable(categories.Rows.Count, products.Rows.Count);
            var columnTotals = new Fixed[BudgetTable.Bands];
            int next = 0, durables = 0;
            for (int c = 0; c < table.Count; c++)
            {
                var row = categories.Rows[c];
                table.Id[c] = row.RequiredText("id");
                table.PriceElasticity[c] = NonNegative(row, "price_elasticity");
                table.Substitution[c] = NonNegative(row, "substitution_elasticity");
                for (int b = 0; b < BudgetTable.Bands; b++)
                {
                    table.Share[c * BudgetTable.Bands + b] = Share(row, BandColumns[b]);
                    columnTotals[b] += table.Share[c * BudgetTable.Bands + b];
                }
                if (byCategory[c].Count == 0)
                    throw row.Error($"budget category '{table.Id[c]}' buys no product (budget_products.csv)");
                table.ProductStart[c] = next;
                table.ProductCount[c] = byCategory[c].Count;
                var total = Fixed.Zero;
                var seen = new HashSet<int>();
                foreach (var productRow in byCategory[c])
                {
                    table.Product[next] = Product(productRow, "product", productIds);
                    if (!seen.Add(table.Product[next]))
                        throw productRow.Error("product is listed twice in its category");
                    table.Split[next] = Positive(productRow, "split");
                    total += table.Split[next];
                    Fixed life = NonNegative(productRow, "life_years");
                    if (life > Fixed.Zero)
                    {
                        int p = table.Product[next];
                        if (durables == DataCounts.Durables)
                            throw productRow.Error($"more than {DataCounts.Durables} durables (life_years above 0)");
                        if (productTable.Kind[p] != ProductKind.Good || productTable.Tier[p] == GoodTier.Housing)
                            throw productRow.Error("a durable must be a good other than housing");
                        for (int k = 0; k < needs.Count; k++)
                            if (needs.Product[k] == p)
                                throw productRow.Error("a durable can't be in the needs basket (needs.csv)");
                        for (int k = 0; k < durables; k++)
                            if (table.DurableProduct[k] == p)
                                throw productRow.Error("durable listed twice");
                        table.DurableProduct[durables] = p;
                        table.DurableLife[durables] = life;
                        durables++;
                    }
                    next++;
                }
                if (total != Fixed.One)
                    throw row.Error($"budget category '{table.Id[c]}': product splits sum to {total}, not 1");
            }
            if (durables != DataCounts.Durables)
                throw new ScenarioDataException("budget_products.csv", $"{durables} durables (life_years above 0), expected {DataCounts.Durables}");
            for (int b = 0; b < BudgetTable.Bands; b++)
                if (columnTotals[b] != Fixed.One)
                    throw new ScenarioDataException("budget_categories.csv", $"column '{BandColumns[b]}' sums to {columnTotals[b]}, not 1");
            return table;
        }

        private static OccupationTable ReadOccupations(CsvTable csv)
        {
            if (csv.Rows.Count != DataCounts.Occupations)
                throw new ScenarioDataException("occupations.csv", $"{csv.Rows.Count} rows, expected {DataCounts.Occupations}, one per occupation in enum order");
            var table = new OccupationTable();
            for (int o = 0; o < DataCounts.Occupations; o++)
            {
                var row = csv.Rows[o];
                string expected = OccupationId((Occupation)o);
                if (row.RequiredText("id") != expected)
                    throw row.Error($"expected occupation '{expected}' (rows follow the Occupation enum)");
                table.SavingRate[o] = Share(row, "saving_rate");
                table.NeedsMultiplier[o] = Positive(row, "needs_multiplier");
                table.MinEducation[o] = (byte)EducationLevelId(row, "min_education");
                table.AdvancedJobShare[o] = Share(row, "advanced_job_share");
                table.Fallback[o] = -1;
            }
            // Fallbacks once every row is read: another occupation needing no more education.
            for (int o = 0; o < DataCounts.Occupations; o++)
            {
                var row = csv.Rows[o];
                string fallback = row.Text("fallback");
                if (fallback.Length == 0)
                    continue;
                int f = -1;
                for (int k = 0; k < DataCounts.Occupations; k++)
                    if (OccupationId((Occupation)k) == fallback)
                        f = k;
                if (f < 0 || f == o)
                    throw row.Error($"fallback '{fallback}' is not another occupation");
                if (table.MinEducation[f] > table.MinEducation[o])
                    throw row.Error($"fallback '{fallback}' needs more education than '{row.RequiredText("id")}'");
                table.Fallback[o] = f;
            }
            return table;
        }

        private static EmploymentStatusTable ReadStatuses(CsvTable csv)
        {
            if (csv.Rows.Count != DataCounts.EmploymentStatuses)
                throw new ScenarioDataException("employment_statuses.csv", $"{csv.Rows.Count} rows, expected {DataCounts.EmploymentStatuses}, one per status in enum order");
            var table = new EmploymentStatusTable();
            string[] ids = { "formal", "self_employed", "gig", "informal", "not_seeking" };
            for (int k = 0; k < DataCounts.EmploymentStatuses; k++)
            {
                var row = csv.Rows[k];
                if (row.RequiredText("id") != ids[k])
                    throw row.Error($"expected status '{ids[k]}' (rows follow the EmploymentStatus enum)");
                table.IncomeTaxCompliance[k] = Share(row, "income_tax_compliance");
                table.PayrollTaxed[k] = row.YesNo("payroll_taxed") ? (byte)1 : (byte)0;
            }
            return table;
        }

        private static int EducationLevelId(CsvRow row, string column)
        {
            string text = row.RequiredText(column);
            for (int level = 0; level < DataCounts.EducationLevels; level++)
                if (((EducationLevel)level).ToString().ToLowerInvariant() == text)
                    return level;
            throw row.Error($"'{column}' is '{text}', not an education level (basic, secondary, tertiary, advanced)");
        }

        private static string OccupationId(Occupation o)
        {
            switch (o)
            {
                case Occupation.ServiceWorkers: return "service_workers";
                default: return o.ToString().ToLowerInvariant();
            }
        }

        // ---- Field helpers ----

        private static int Product(CsvRow row, string column, Dictionary<string, int> productIds)
        {
            string id = row.RequiredText(column);
            if (!productIds.TryGetValue(id, out int index))
                throw row.Error($"'{column}': unknown product '{id}'");
            return index;
        }

        private static int BuildingIndex(BuildingTable buildings, string id)
        {
            for (int b = 0; b < buildings.Count; b++)
                if (buildings.Id[b] == id)
                    return b;
            throw new InvalidOperationException("building checked earlier");
        }

        private static Fixed Positive(CsvRow row, string column)
        {
            var value = row.Fixed(column);
            if (value <= Fixed.Zero)
                throw row.Error($"'{column}' must be above zero");
            return value;
        }

        private static Fixed NonNegative(CsvRow row, string column)
        {
            var value = row.Fixed(column);
            if (value < Fixed.Zero)
                throw row.Error($"'{column}' can't be negative");
            return value;
        }

        /// <summary>A share from 0 to 1.</summary>
        private static Fixed Share(CsvRow row, string column)
        {
            var value = row.Fixed(column);
            if (value < Fixed.Zero || value > Fixed.One)
                throw row.Error($"'{column}' must be between 0 and 1");
            return value;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;

namespace Sim.Scenario
{
    /// <summary>
    /// A comma-separated data file: blank lines and lines starting with <c>#</c> are skipped,
    /// the first other line names the columns. Fields can't contain commas (lists inside a
    /// field use <c>;</c>), so no quoting is needed. Every row must have every column.
    /// </summary>
    internal sealed class CsvTable
    {
        public readonly string FileName;
        public readonly List<CsvRow> Rows = new List<CsvRow>();
        private readonly Dictionary<string, int> _columns = new Dictionary<string, int>(StringComparer.Ordinal);

        private CsvTable(string fileName)
        {
            FileName = fileName;
        }

        public static CsvTable Read(string directory, string fileName)
        {
            string path = Path.Combine(directory, fileName);
            if (!File.Exists(path))
                throw new ScenarioDataException(fileName, "file not found in " + directory);
            return Parse(fileName, File.ReadAllLines(path));
        }

        public static CsvTable Parse(string fileName, string[] lines)
        {
            var table = new CsvTable(fileName);
            string[]? header = null;
            for (int i = 0; i < lines.Length; i++)
            {
                string text = lines[i].Trim();
                if (text.Length == 0 || text[0] == '#')
                    continue;

                string[] fields = text.Split(',');
                for (int f = 0; f < fields.Length; f++)
                    fields[f] = fields[f].Trim();

                if (header == null)
                {
                    header = fields;
                    for (int c = 0; c < header.Length; c++)
                    {
                        if (table._columns.ContainsKey(header[c]))
                            throw new ScenarioDataException(fileName, i + 1, $"column '{header[c]}' appears twice");
                        table._columns.Add(header[c], c);
                    }
                    continue;
                }

                if (fields.Length != header.Length)
                    throw new ScenarioDataException(fileName, i + 1, $"{fields.Length} fields, but the header has {header.Length}");
                table.Rows.Add(new CsvRow(table, i + 1, fields));
            }

            if (header == null)
                throw new ScenarioDataException(fileName, "no header line");
            return table;
        }

        internal int Column(string name, int line)
        {
            if (!_columns.TryGetValue(name, out int column))
                throw new ScenarioDataException(FileName, line, $"no column '{name}'");
            return column;
        }
    }

    /// <summary>One data row, with typed accessors that report the file and line on bad input.</summary>
    internal sealed class CsvRow
    {
        private readonly CsvTable _table;
        private readonly string[] _fields;
        public readonly int Line;

        public CsvRow(CsvTable table, int line, string[] fields)
        {
            _table = table;
            Line = line;
            _fields = fields;
        }

        public string Text(string column) => _fields[_table.Column(column, Line)];

        public string RequiredText(string column)
        {
            string value = Text(column);
            if (value.Length == 0)
                throw Error($"'{column}' is empty");
            return value;
        }

        public Sim.Core.Fixed Fixed(string column)
        {
            string value = Text(column);
            if (!FixedParser.TryParse(value, out var result, out string? problem))
                throw Error($"'{column}' is '{value}': {problem}");
            return result;
        }

        public int Int(string column)
        {
            string value = Text(column);
            if (!int.TryParse(value, System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture, out int result))
                throw Error($"'{column}' is '{value}', not a whole number");
            return result;
        }

        public bool YesNo(string column)
        {
            string value = Text(column);
            if (value == "yes") return true;
            if (value == "no") return false;
            throw Error($"'{column}' is '{value}', not yes or no");
        }

        public ScenarioDataException Error(string message) => new ScenarioDataException(_table.FileName, Line, message);
    }
}

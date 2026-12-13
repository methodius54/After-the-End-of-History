using System;

namespace Sim.Scenario
{
    /// <summary>A problem in a data file, with the file and line it came from.</summary>
    public sealed class ScenarioDataException : Exception
    {
        public ScenarioDataException(string file, int line, string message)
            : base($"{file}:{line}: {message}")
        {
        }

        public ScenarioDataException(string file, string message)
            : base($"{file}: {message}")
        {
        }
    }
}

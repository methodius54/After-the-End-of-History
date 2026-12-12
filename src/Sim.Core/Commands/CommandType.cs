namespace Sim.Core.Commands
{
    /// <summary>
    /// Every kind of command. The numeric values are part of the command log and save formats:
    /// append new kinds at the end with the next number, and never renumber or reuse one.
    /// </summary>
    public enum CommandType : ushort
    {
        None = 0,

        /// <summary>
        /// Debug only: sets one pop's wealth. Target0 = pop index, Value0 = wealth (raw Fixed, 0 to 10).
        /// </summary>
        // STOPGAP(SG-006): debug command used to exercise the command path. See docs/stopgaps.md.
        DebugSetPopWealth = 1,
    }
}

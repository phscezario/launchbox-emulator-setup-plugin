using System;
using System.Collections.Generic;
using System.Linq;

namespace EmulatorSetup.Core.Tools
{
    public enum ToolActionStatus
    {
        Done,
        Unchanged,
        Planned,
        Missing,
        Skipped,
        Failed
    }

    /// <summary>Result of one support-tool operation, shown directly in the UI.</summary>
    public sealed class ToolOutcome
    {
        public string Item { get; set; } = string.Empty;
        public ToolActionStatus Status { get; set; }
        public string Message { get; set; } = string.Empty;
        public string TargetPath { get; set; } = string.Empty;
        public string BackupPath { get; set; } = string.Empty;
        public int? ExitCode { get; set; }

        public bool IsProblem => Status == ToolActionStatus.Failed || Status == ToolActionStatus.Missing;

        public string StatusKey => "tools.status." + Status.ToString().ToLowerInvariant();

        public override string ToString()
        {
            var suffix = string.IsNullOrWhiteSpace(Message) ? string.Empty : " - " + Message;
            return Item + ": " + Status + suffix;
        }
    }

    public sealed class ToolSummary
    {
        public IReadOnlyList<ToolOutcome> Outcomes { get; set; } = Array.Empty<ToolOutcome>();

        public bool HasProblems => Outcomes.Any(o => o.IsProblem);
        public int ProblemCount => Outcomes.Count(o => o.IsProblem);
        public int ChangedCount => Outcomes.Count(o => o.Status == ToolActionStatus.Done);
    }

    public static class ToolOutcomeExtensions
    {
        public static ToolSummary AsSummary(this IEnumerable<ToolOutcome> outcomes)
        {
            return new ToolSummary
            {
                Outcomes = (outcomes ?? Enumerable.Empty<ToolOutcome>()).ToList()
            };
        }
    }
}

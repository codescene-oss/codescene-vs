// Copyright (c) CodeScene. All rights reserved.

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public sealed class FixGoalTarget
    {
        public int GoalId { get; set; }

        public string RepoRoot { get; set; }

        public string Path { get; set; }

        public string MetricId { get; set; }

        public string Operator { get; set; }

        public double Target { get; set; }

        public double Baseline { get; set; }

        public GoalFinding Finding { get; set; }

        public bool IsFinding => Finding != null;

        public string FullPath => System.IO.Path.GetFullPath(System.IO.Path.Combine(RepoRoot, Path.Replace('/', System.IO.Path.DirectorySeparatorChar)));

        public FixGoalTarget WithBaseline(double baseline)
        {
            var copy = (FixGoalTarget)MemberwiseClone();
            copy.Baseline = baseline;
            return copy;
        }
    }
}

// Copyright (c) CodeScene. All rights reserved.

namespace Codescene.VSExtension.Core.Application.AiPrompt
{
    public sealed class PromptGoal
    {
        public bool IsFinding { get; private set; }

        public string Why { get; private set; }

        public string MetricId { get; private set; }

        public string Operator { get; private set; }

        public double Target { get; private set; }

        public double Baseline { get; private set; }

        public static PromptGoal Finding(string why)
        {
            return new PromptGoal { IsFinding = true, Why = why };
        }

        public static PromptGoal Score(string metricId, string op, double target, double baseline)
        {
            return new PromptGoal { MetricId = metricId, Operator = op, Target = target, Baseline = baseline };
        }
    }
}

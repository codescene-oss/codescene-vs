// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public sealed class GoalFinding
    {
        public string Function { get; set; }

        public IReadOnlyList<string> Issues { get; set; }

        public int Line { get; set; }
    }
}

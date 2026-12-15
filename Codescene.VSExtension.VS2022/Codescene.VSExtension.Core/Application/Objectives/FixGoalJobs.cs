// Copyright (c) CodeScene. All rights reserved.

using System;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Models;
using Codescene.VSExtension.Core.Models.WebComponent.Data;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    [Export(typeof(FixGoalJobs))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public sealed class FixGoalJobs
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, Job> _jobs = new Dictionary<string, Job>();

        public event EventHandler Changed;

        public IReadOnlyList<Job> Jobs
        {
            get
            {
                lock (_gate)
                {
                    return _jobs.Values.ToList();
                }
            }
        }

        public bool Has(int goalId, string fileName)
        {
            lock (_gate)
            {
                return _jobs.ContainsKey(Key(goalId, fileName));
            }
        }

        public bool Add(int goalId, string fileName)
        {
            lock (_gate)
            {
                var key = Key(goalId, fileName);
                if (_jobs.ContainsKey(key))
                {
                    return false;
                }

                _jobs[key] = new Job
                {
                    Type = WebComponentConstants.JobTypes.FIXGOAL,
                    GoalId = goalId,
                    State = WebComponentConstants.StateTypes.RUNNING,
                    File = new File { FileName = fileName },
                };
            }

            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public void Remove(int goalId, string fileName)
        {
            bool removed;
            lock (_gate)
            {
                removed = _jobs.Remove(Key(goalId, fileName));
            }

            if (removed)
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                if (_jobs.Count == 0)
                {
                    return;
                }

                _jobs.Clear();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private static string Key(int goalId, string fileName)
        {
            return goalId + ":" + ObjectivesPaths.Key(fileName);
        }
    }
}

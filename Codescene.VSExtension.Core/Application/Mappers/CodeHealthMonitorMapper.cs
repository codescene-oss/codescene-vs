// Copyright (c) CodeScene. All rights reserved.

using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Linq;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Models;
using Codescene.VSExtension.Core.Models.Cli.Delta;
using Codescene.VSExtension.Core.Models.WebComponent.Data;
using Codescene.VSExtension.Core.Util;

namespace Codescene.VSExtension.Core.Application.Mappers
{
    [Export(typeof(CodeHealthMonitorMapper))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class CodeHealthMonitorMapper
    {
        private readonly ICodeHealthMonitorNotifier _notifier;

        [ImportingConstructor]
        public CodeHealthMonitorMapper([Import(AllowDefault = true)] ICodeHealthMonitorNotifier notifier = null)
        {
            _notifier = notifier;
        }

        public CodeHealthMonitorComponentData Map(Dictionary<string, DeltaResponseModel> fileDeltas)
        {
            var files = fileDeltas.Select(pair => new FileDeltaData
            {
                File = new File
                {
                    FileName = pair.Key,
                },
                Delta = new Delta
                {
                    ScoreChange = pair.Value.ScoreChange,
                    OldScore = pair.Value.OldScore,
                    NewScore = pair.Value.NewScore,
                    FileLevelFindings = ToChangeDetails(pair.Value.FileLevelFindings),
                    FunctionLevelFindings = ToFunctionFinding(pair.Value.FunctionLevelFindings),
                },
            }).ToList();

            return new CodeHealthMonitorComponentData
            {
                FileDeltaData = files,
                Jobs = DeltaJobTracker.RunningJobs.ToList(),
                AnalysisState = _notifier?.AnalysisState,
                TotalCount = _notifier?.TotalCount,
                RemainingCount = _notifier?.RemainingCount ?? 0,
            };
        }

        private List<FunctionFinding> ToFunctionFinding(FunctionFindingModel[] model)
        {
            var result = new List<FunctionFinding>();

            if (model == null)
            {
                return result;
            }

            foreach (var item in model)
            {
                var function = new Function
                {
                    Name = item.Function?.Name,
                    Range = item.Function?.Range != null
                        ? new CodeRangeModel(
                            item.Function.Range.StartLine,
                            item.Function.Range.EndLine,
                            item.Function.Range.StartColumn,
                            item.Function.Range.EndColumn)
                        : null,
                };

                result.Add(new FunctionFinding
                {
                    Function = function,
                    ChangeDetails = ToChangeDetails(item.ChangeDetails),
                });
            }

            return result;
        }

        private List<ChangeDetail> ToChangeDetails(ChangeDetailModel[] model)
        {
            if (model == null)
            {
                return new List<ChangeDetail>();
            }

            return model.Select(item => new ChangeDetail
            {
                Line = item.Line,
                Description = item.Description,
                ChangeType = item.ChangeType,
                Category = item.Category,
            }).ToList();
        }
    }
}

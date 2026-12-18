// Copyright (c) CodeScene. All rights reserved.

using System.ComponentModel.Composition;
using Codescene.VSExtension.Core.Models.WebComponent.Data;
using Codescene.VSExtension.Core.Models.WebComponent.Model;
using Codescene.VSExtension.Core.Util;

namespace Codescene.VSExtension.Core.Application.Mappers
{
    [Export(typeof(CodeSmellDocumentationMapper))]
    [PartCreationPolicy(CreationPolicy.Shared)]
    public class CodeSmellDocumentationMapper
    {
        public CodeSmellDocumentationComponentData Map(ShowDocumentationModel model)
        {
            var function = new FunctionModel
            {
                Name = model.FunctionName ?? string.Empty,
                Range = model.Range,
            };

            return new CodeSmellDocumentationComponentData
            {
                DocType = AddDocsPrefix(model.Category),
                FileData = new FileDataModel
                {
                    FileName = model.Path,
                    Fn = function,
                },
            };
        }

        private string AddDocsPrefix(string category)
        {
            // When opening docs from the monitor, the category is already formatted.
            if (category.Contains("docs_issues"))
            {
                return category;
            }
            else
            {
                return $"docs_issues_{TextUtils.ToSnakeCase(category)}";
            }
        }
    }
}

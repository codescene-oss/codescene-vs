// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Models;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class SimpleModelTests
    {
        [TestMethod]
        public void CodeSmellTooltipModel_PropertyAssignment_SetsAllProperties()
        {
            var range = new CodeRangeModel(1, 10, 0, 50);
            var functionRange = new CodeRangeModel(1, 20, 0, 0);

            var model = new CodeSmellTooltipModel
            {
                Category = "Complex Method",
                Details = "High cyclomatic complexity",
                Path = "src/test.cs",
                FunctionName = "ProcessData",
                Range = range,
                FunctionRange = functionRange,
            };

            Assert.AreEqual("Complex Method", model.Category);
            Assert.AreEqual("High cyclomatic complexity", model.Details);
            Assert.AreEqual("src/test.cs", model.Path);
            Assert.AreEqual("ProcessData", model.FunctionName);
            Assert.AreEqual(range, model.Range);
            Assert.AreEqual(functionRange, model.FunctionRange);
        }

        [TestMethod]
        public void CodeSmellTooltipModel_FunctionRange_DefaultsToNull()
        {
            var model = new CodeSmellTooltipModel();
            Assert.IsNull(model.FunctionRange);
        }
    }
}

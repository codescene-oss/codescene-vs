// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Mappers;
using Codescene.VSExtension.Core.Models;
using Codescene.VSExtension.Core.Models.WebComponent.Data;
using Codescene.VSExtension.Core.Models.WebComponent.Model;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class CodeSmellDocumentationMapperTests
    {
        private CodeSmellDocumentationMapper _mapper;

        [TestInitialize]
        public void Setup()
        {
            _mapper = new CodeSmellDocumentationMapper();
        }

        [TestMethod]
        public void Map_WithValidModel_ReturnsComponentData()
        {
            var result = _mapper.Map(CreateModel());
            Assert.IsNotNull(result);
        }

        [TestMethod]
        public void Map_SetsDocTypeWithDocsPrefix()
        {
            var model = CreateModel(category: "Complex Method");

            var result = _mapper.Map(model);

            Assert.AreEqual("docs_issues_complex_method", result.DocType);
        }

        [TestMethod]
        public void Map_CategoryAlreadyHasDocsPrefix_DoesNotAddPrefixAgain()
        {
            var model = CreateModel(category: "docs_issues_complex_method");

            var result = _mapper.Map(model);

            Assert.AreEqual("docs_issues_complex_method", result.DocType);
        }

        [TestMethod]
        public void Map_CategoryWithHyphens_ConvertedToSnakeCase()
        {
            var model = CreateModel(category: "Bumpy-Road-Ahead");

            var result = _mapper.Map(model);

            Assert.AreEqual("docs_issues_bumpy_road_ahead", result.DocType);
        }

        [TestMethod]
        public void Map_NullFunctionName_DefaultsToEmptyString()
        {
            var model = CreateModel(functionName: null);

            var result = _mapper.Map(model);

            Assert.AreEqual(string.Empty, result.FileData.Fn.Name);
        }

        [TestMethod]
        public void Map_ValidRange_MappedCorrectly()
        {
            var range = new CodeRangeModel(10, 25, 5, 80);
            var result = _mapper.Map(CreateModel(range: range));

            Assert.AreEqual(10, result.FileData.Fn.Range.StartLine);
            Assert.AreEqual(25, result.FileData.Fn.Range.EndLine);
            Assert.AreEqual(5, result.FileData.Fn.Range.StartColumn);
            Assert.AreEqual(80, result.FileData.Fn.Range.EndColumn);
        }

        [TestMethod]
        public void Map_SetsFileNameFromPath()
        {
            var model = CreateModel(path: "src/components/MyComponent.cs");

            var result = _mapper.Map(model);

            Assert.AreEqual("src/components/MyComponent.cs", result.FileData.FileName);
        }

        private static ShowDocumentationModel CreateModel(
         string path = "test.cs",
         string category = "Complex Method",
         string functionName = "TestFunction",
         CodeRangeModel? range = null)
        {
            return new ShowDocumentationModel(
                path,
                category,
                functionName,
                range ?? new CodeRangeModel(10, 20, 1, 50));
        }
    }
}

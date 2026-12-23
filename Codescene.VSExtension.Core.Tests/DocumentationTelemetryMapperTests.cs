// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Util;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class DocumentationTelemetryMapperTests
    {
        [TestMethod]
        public void MapCategoryToDisplayName_WithDocsKey_ReturnsDisplayName()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName("docs_issues_deep_nested_complexity");

            Assert.AreEqual(Constants.Titles.DEEPNESTEDCOMPLEXITY, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithBrainClass_ReturnsDisplayName()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName("docs_issues_brain_class");

            Assert.AreEqual(Constants.Titles.BRAINCLASS, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithComplexMethod_ReturnsDisplayName()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName("docs_issues_complex_method");

            Assert.AreEqual(Constants.Titles.COMPLEXMETHOD, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithGeneralCodeHealth_ReturnsDisplayName()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName("docs_general_code_health");

            Assert.AreEqual(Constants.Titles.GENERALCODEHEALTH, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithCodeHealthMonitor_ReturnsDisplayName()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName("docs_code_health_monitor");

            Assert.AreEqual(Constants.Titles.CODEHEALTHMONITOR, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithUnknownKey_ReturnsOriginalKey()
        {
            var unknownKey = "docs_issues_unknown_smell";
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName(unknownKey);

            Assert.AreEqual(unknownKey, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithDisplayName_ReturnsAsIs()
        {
            var displayName = Constants.Titles.DEEPNESTEDCOMPLEXITY;
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName(displayName);

            Assert.AreEqual(displayName, result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithNull_ReturnsNull()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName(null);

            Assert.IsNull(result);
        }

        [TestMethod]
        public void MapCategoryToDisplayName_WithEmptyString_ReturnsEmptyString()
        {
            var result = DocumentationTelemetryMapper.MapCategoryToDisplayName(string.Empty);

            Assert.AreEqual(string.Empty, result);
        }
    }
}

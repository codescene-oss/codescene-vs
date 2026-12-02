// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Consts;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class DocsEntryPointTests
    {
        [TestMethod]
        public void MonitorWebviewSource_IsCodeHealthDetails()
        {
            Assert.AreEqual("code-health-details", DocsEntryPoint.CodeHealthDetails);
        }

        [TestMethod]
        public void DiagnosticItemSource_IsUnchanged()
        {
            Assert.AreEqual("diagnostic-item", DocsEntryPoint.DiagnosticItem);
        }

        [TestMethod]
        public void AceCodeVisionSource_KeepsTheCodeHealthMonitorWording()
        {
            Assert.AreEqual("codelens (code-health-monitor)", AceConstants.AceEntryPoint.CODEVISION);
        }
    }
}

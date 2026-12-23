// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Application.Objectives;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class ObjectivesContextTests
    {
        [TestMethod]
        [DataRow("signed-in", false, true, true)]
        [DataRow("signed-in", true, false, true)]
        [DataRow("signed-out", false, false, false)]
        public void From_SeparatesSignedInFromSettled(string state, bool syncing, bool settled, bool signedIn)
        {
            var snapshot = AuthSnapshot.Inactive.WithActive(true).WithStatus(new JObject { ["state"] = state }).WithSyncing(syncing);

            var context = ObjectivesContext.From(snapshot);

            Assert.AreEqual((true, settled, signedIn), (context.Active, context.Settled, context.SignedIn));
        }

        [TestMethod]
        public void From_WithoutASnapshot_IsNone()
        {
            Assert.AreSame(ObjectivesContext.None, ObjectivesContext.From(null!));
        }
    }
}

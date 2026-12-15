// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Auth;
using Codescene.VSExtension.Core.Application.Mappers;
using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Application.Services;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Models.Cli.Delta;
using Codescene.VSExtension.Core.Models.WebComponent.Data;
using Codescene.VSExtension.Core.Models.WebComponent.Message;
using Codescene.VSExtension.Core.Models.WebComponent.Payload;
using Codescene.VSExtension.Core.Util;
using Moq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class ContractWebviewObjectivesTests
    {
        private static ContractBundle _bundle = null!;
        private static CwfSchemas _cwf = null!;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _bundle = ContractBundle.Locate();
            _cwf = CwfSchemas.Locate();
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        [DataRow("work-sessions")]
        public void HomePayload_WithASnapshot_ValidatesAndIsClosed(string variant)
        {
            var snapshot = (JObject)_bundle.Fixture("objectives-snapshot", variant, FixtureForm.Wire);

            var payload = HomePayload(new ObjectivesWebviewState(snapshot, true, false), new FixGoalJobs());

            CollectionAssert.IsSubsetOf(
                new[] { ObjectivesConstants.FeatureFlags.OBJECTIVES, ObjectivesConstants.FeatureFlags.GOALFIX, ObjectivesConstants.FeatureFlags.GOALWORKSESSIONS },
                payload["featureFlags"].Values<string>().ToArray());
            Assert.IsTrue(JToken.DeepEquals(Parse(snapshot.ToString()), payload["objectives"]));
            AssertValidAndClosed(payload, copy => (JObject)At(copy, "objectives"));
            AssertValidAndClosed(payload, copy => (JObject)At(copy, "objectives.objectives[0]"));
        }

        [TestMethod]
        public void HomePayload_WithoutWorkSessions_LeavesTheirFlagOut()
        {
            var snapshot = (JObject)_bundle.Fixture("objectives-snapshot", "full", FixtureForm.Wire);

            var payload = HomePayload(new ObjectivesWebviewState(snapshot, false, false), new FixGoalJobs());

            CollectionAssert.DoesNotContain(payload["featureFlags"].Values<string>().ToArray(), ObjectivesConstants.FeatureFlags.GOALWORKSESSIONS);
            _cwf.ValidatePayload(CwfSchemas.AsTheWebviewReadsIt(payload));
        }

        [TestMethod]
        public void HomePayload_WhileLoading_CarriesTheLoadingFlagAndValidates()
        {
            var payload = HomePayload(new ObjectivesWebviewState(null, false, true), new FixGoalJobs());

            Assert.AreEqual(true, payload["objectivesLoading"].Value<bool>());
            Assert.IsNull(payload["objectives"]);
            _cwf.ValidatePayload(CwfSchemas.AsTheWebviewReadsIt(payload));
        }

        [TestMethod]
        public void HomePayload_WithoutObjectives_HasNoObjectivesFields()
        {
            var payload = HomePayload(ObjectivesWebviewState.Empty, new FixGoalJobs());

            Assert.IsNull(payload["objectives"]);
            Assert.IsNull(payload["objectivesLoading"]);
            CollectionAssert.DoesNotContain((payload["featureFlags"] as JArray)?.Values<string>().ToArray() ?? new string[0], ObjectivesConstants.FeatureFlags.OBJECTIVES);
        }

        [TestMethod]
        public void HomePayload_WithAFixGoalJob_ValidatesAndIsClosed()
        {
            var jobs = new FixGoalJobs();
            jobs.Add(3, "C:\\repo\\src\\orders.js");

            var payload = HomePayload(ObjectivesWebviewState.Empty, jobs);

            var job = (JObject)payload["data"]["jobs"].Single();
            Assert.AreEqual("fixGoal", (string)job["type"]);
            Assert.AreEqual(3, (int)job["goalId"]);
            AssertValidAndClosed(payload, copy => (JObject)At(copy, "data.jobs[0]"));
        }

        [TestMethod]
        public void UpdateRendererMessage_WithASnapshot_CarriesAValidPayload()
        {
            var snapshot = (JObject)_bundle.Fixture("objectives-snapshot", "full", FixtureForm.Wire);
            var message = new WebComponentMessage<CodeHealthMonitorComponentData>
            {
                MessageType = WebComponentConstants.MessageTypes.UPDATERENDERER,
                Payload = HomePayloadObject(new FixGoalJobs()),
            };

            var sent = Parse(WebComponentJson.Serialize(message, AuthSnapshot.Inactive, new ObjectivesWebviewState(snapshot, false, false)));

            var payload = (JObject)sent["payload"];
            Assert.IsTrue(JToken.DeepEquals(Parse(snapshot.ToString()), payload["objectives"]));
            _cwf.ValidatePayload(CwfSchemas.AsTheWebviewReadsIt(payload));
        }

        [TestMethod]
        public void DocsPayload_WithASnapshot_GetsNoObjectives()
        {
            var snapshot = (JObject)_bundle.Fixture("objectives-snapshot", "full", FixtureForm.Wire);
            var payload = WebComponentPayload<object>.Create(WebComponentConstants.ViewTypes.DOCS, new object());

            var sent = JObject.Parse(WebComponentJson.Serialize(payload, AuthSnapshot.Inactive, new ObjectivesWebviewState(snapshot, true, true)));

            Assert.IsNull(sent["objectives"]);
            Assert.IsNull(sent["objectivesLoading"]);
        }

        [TestMethod]
        [DataRow(@"{""messageType"":""goal-work-session-start"",""payload"":{""goalId"":2}}")]
        [DataRow(@"{""messageType"":""fix-goal"",""payload"":{""goalId"":2,""path"":""src/orders.js""}}")]
        public void ObjectivesMessage_ValidatesAndIsClosed(string sample)
        {
            var message = JObject.Parse(sample);

            _cwf.ValidateMessage(message);

            var topLevel = (JObject)message.DeepClone();
            topLevel["undeclared"] = true;
            AssertFails(() => _cwf.ValidateMessage(topLevel), "undeclared");

            var nested = (JObject)message.DeepClone();
            ((JObject)nested["payload"])["undeclared"] = true;
            AssertFails(() => _cwf.ValidateMessage(nested), "undeclared");
        }

        private static WebComponentPayload<CodeHealthMonitorComponentData> HomePayloadObject(FixGoalJobs jobs)
        {
            var availability = new Mock<IAgentAvailability>();
            availability.Setup(x => x.AutoRefactor()).Returns(new AutoRefactorConfig { Activated = true, Visible = true, Disabled = false });
            var mapper = new CodeHealthMonitorMapper(availability.Object, new CodeHealthMonitorNotifier(), jobs);
            return CodeHealthMonitorView.Payload(WebComponentConstants.ViewTypes.HOME, mapper.Map(new Dictionary<string, DeltaResponseModel>()));
        }

        private static JObject HomePayload(ObjectivesWebviewState objectives, FixGoalJobs jobs)
        {
            return Parse(WebComponentJson.Serialize(HomePayloadObject(jobs), AuthSnapshot.Inactive, objectives));
        }

        private static JObject Parse(string json)
        {
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
            return JObject.Load(reader);
        }

        private static JToken At(JToken root, string path)
        {
            return root.SelectToken(path) ?? throw new InvalidOperationException($"{path} is missing");
        }

        private static void AssertFails(Action validate, string expectedInMessage)
        {
            var failure = Assert.Throws<AssertFailedException>(validate);
            StringAssert.Contains(failure.Message, expectedInMessage);
        }

        private static void AssertValidAndClosed(JObject sent, Func<JObject, JObject> locate)
        {
            _cwf.ValidatePayload(CwfSchemas.AsTheWebviewReadsIt(sent));

            var nested = (JObject)sent.DeepClone();
            locate(nested)["undeclared"] = true;
            AssertFails(() => _cwf.ValidatePayload(CwfSchemas.AsTheWebviewReadsIt(nested)), "undeclared");
        }
    }
}

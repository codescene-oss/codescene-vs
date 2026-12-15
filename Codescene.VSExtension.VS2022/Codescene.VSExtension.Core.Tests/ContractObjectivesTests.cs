// Copyright (c) CodeScene. All rights reserved.

using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class ContractObjectivesTests
    {
        private static ContractBundle _bundle = null!;

        private readonly List<ContractClientHarness> _harnesses = new List<ContractClientHarness>();

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            _bundle = ContractBundle.Locate();
        }

        [TestCleanup]
        public void Cleanup()
        {
            foreach (var harness in _harnesses)
            {
                harness.Dispose();
            }
        }

        [TestMethod]
        [DataRow("objectives-snapshot", "full,minimal,work-sessions")]
        [DataRow("objectives-params", "full,minimal")]
        [DataRow("goal-work-session-start-params", "full,minimal")]
        [DataRow("goal-work-session-start-result", "full,minimal")]
        [DataRow("review-params", "full,minimal")]
        public void Variants_AreTheVariantsTheBundleShips(string root, string variants)
        {
            CollectionAssert.AreEquivalent(variants.Split(','), _bundle.FixtureVariants(root).ToArray());
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        [DataRow("work-sessions")]
        public async Task ObjectivesResult_OverTheClient_KeepsTheFixture(string variant)
        {
            var wire = (JObject)_bundle.Fixture("objectives-snapshot", variant, FixtureForm.Wire);
            var (server, harness) = await StartHarnessAsync();
            server.ObjectivesResponse = wire;

            var result = await harness.Client.ObjectivesAsync("/work/fake-repo");

            Assert.IsTrue(JToken.DeepEquals(wire, result), $"Returned snapshot does not deep-equal the wire fixture for variant {variant}");
            _bundle.Validate("objectives.json", "ObjectivesSnapshot", result);
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        [DataRow("work-sessions")]
        public async Task ObjectivesChanged_OverTheClient_RaisesTheFixture(string variant)
        {
            var wire = (JObject)_bundle.Fixture("objectives-snapshot", variant, FixtureForm.Wire);
            var (_, harness) = await StartHarnessAsync();
            var received = new TaskCompletionSource<JObject>();
            harness.Client.ObjectivesChanged += (_, snapshot) => received.TrySetResult(snapshot);

            await harness.ServerRpc.NotifyWithParameterObjectAsync("cs-ide/objectivesChanged", wire);
            var snapshot = await WaitForAsync(received.Task);

            Assert.IsTrue(JToken.DeepEquals(wire, snapshot), $"Raised snapshot does not deep-equal the wire fixture for variant {variant}");
            _bundle.Validate("objectives.json", "ObjectivesSnapshot", snapshot);
        }

        [TestMethod]
        public async Task ObjectivesChanged_WithoutParams_RaisesNothing()
        {
            var (_, harness) = await StartHarnessAsync();
            var raised = false;
            harness.Client.ObjectivesChanged += (_, __) => raised = true;

            await harness.ServerRpc.NotifyWithParameterObjectAsync("cs-ide/objectivesChanged", null);

            await Task.Delay(TimeSpan.FromMilliseconds(100));
            Assert.IsFalse(raised);
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        public async Task GoalWorkSessionStartResult_OverTheClient_KeepsTheFixture(string variant)
        {
            var wire = (JObject)_bundle.Fixture("goal-work-session-start-result", variant, FixtureForm.Wire);
            var (server, harness) = await StartHarnessAsync();
            server.GoalWorkSessionStartResponse = wire;

            var result = await harness.Client.GoalWorkSessionStartAsync("/work/fake-repo", 2);

            Assert.IsTrue(JToken.DeepEquals(wire, result));
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        public async Task ReviewResult_OverTheClient_KeepsTheScoreAndSmells(string variant)
        {
            var wire = (JObject)_bundle.Fixture("review", variant, FixtureForm.Wire);
            var (server, harness) = await StartHarnessAsync();
            server.ReviewResponse = wire;

            var result = await harness.Client.ReviewContentAsync("/fake/repo", "src/fake.js", "function fake() {}\n");

            var entity = (JObject)_bundle.Fixture("review", variant, FixtureForm.Entity);
            Assert.AreEqual((float?)entity["score"], result.Score);
            Assert.AreEqual((entity["function-level-code-smells"] as JArray)?.Count, result.FunctionLevelCodeSmells?.Count);
            Assert.AreEqual((entity["file-level-code-smells"] as JArray)?.Count, result.FileLevelCodeSmells?.Count);
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        public async Task ObjectivesParams_SentByTheClient_ValidateWithKebabKeys(string variant)
        {
            var fixture = (JObject)_bundle.Fixture("objectives-params", variant, FixtureForm.Wire);
            var (server, harness) = await StartHarnessAsync();

            await harness.Client.ObjectivesAsync((string)fixture["repo-path"], (bool?)fixture["refresh"]);
            var sent = await WaitForAsync(server.Objectives.Task);

            AssertSent("objectives-params", fixture, sent);
        }

        [TestMethod]
        [DataRow("full")]
        [DataRow("minimal")]
        public async Task GoalWorkSessionStartParams_SentByTheClient_ValidateWithKebabKeys(string variant)
        {
            var fixture = (JObject)_bundle.Fixture("goal-work-session-start-params", variant, FixtureForm.Wire);
            var (server, harness) = await StartHarnessAsync();

            await harness.Client.GoalWorkSessionStartAsync((string)fixture["repo-path"], (int)fixture["goal-id"]);
            var sent = await WaitForAsync(server.GoalWorkSessionStart.Task);

            AssertSent("goal-work-session-start-params", fixture, sent);
        }

        [TestMethod]
        public async Task ReviewParams_SentByTheClient_CarryTheContentAndRepo()
        {
            var fixture = (JObject)_bundle.Fixture("review-params", "full", FixtureForm.Wire);
            var (server, harness) = await StartHarnessAsync();

            await harness.Client.ReviewContentAsync((string)fixture["repo-path"], (string)fixture["path"], (string)fixture["file-content"]);
            var sent = await WaitForAsync(server.Review.Task);

            var expected = (JObject)fixture.DeepClone();
            expected.Remove("cache-path");
            AssertSent("review-params", expected, sent);
        }

        private static void AssertSent(string root, JObject expected, JToken sent)
        {
            var (schemaFile, definition) = _bundle.FixtureSchema(root);
            ContractBundle.AssertCasing(sent, Casing.Kebab);
            ContractBundle.AssertDeclaredFieldsMatch(expected, sent, ContractEntityForm.FieldPaths(expected, sent));
            _bundle.Validate(schemaFile, definition, sent);
        }

        private static async Task<T> WaitForAsync<T>(Task<T> task)
        {
            var completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(5)));
            if (completed != task)
            {
                throw new TimeoutException("Timed out waiting for the message.");
            }

            return await task;
        }

        private async Task<(ObjectivesServer Server, ContractClientHarness Harness)> StartHarnessAsync()
        {
            var startWire = (JObject)_bundle.Fixture("start-notification", "minimal", FixtureForm.Wire);
            var server = new ObjectivesServer();
            var harness = ContractClientHarness.Create(startWire, server);
            _harnesses.Add(harness);
            await harness.Client.StartAsync();
            return (server, harness);
        }

        private sealed class ObjectivesServer
        {
            public TaskCompletionSource<JObject> Objectives { get; } = new TaskCompletionSource<JObject>();

            public TaskCompletionSource<JObject> GoalWorkSessionStart { get; } = new TaskCompletionSource<JObject>();

            public TaskCompletionSource<JObject> Review { get; } = new TaskCompletionSource<JObject>();

            public JObject ObjectivesResponse { get; set; } = new JObject { ["repo-root"] = "/work/fake-repo", ["state"] = "ok", ["objectives"] = new JArray() };

            public JObject GoalWorkSessionStartResponse { get; set; } = new JObject { ["result"] = "started" };

            public JObject ReviewResponse { get; set; } = new JObject { ["score"] = 10.0 };

            [StreamJsonRpc.JsonRpcMethod("cs-ide/objectives", UseSingleObjectParameterDeserialization = true)]
            public object OnObjectives(JObject parameters)
            {
                Objectives.TrySetResult(parameters);
                return ObjectivesResponse;
            }

            [StreamJsonRpc.JsonRpcMethod("cs-ide/goalWorkSessionStart", UseSingleObjectParameterDeserialization = true)]
            public object OnGoalWorkSessionStart(JObject parameters)
            {
                GoalWorkSessionStart.TrySetResult(parameters);
                return GoalWorkSessionStartResponse;
            }

            [StreamJsonRpc.JsonRpcMethod("cs-ide/review", UseSingleObjectParameterDeserialization = true)]
            public object OnReview(JObject parameters)
            {
                Review.TrySetResult(parameters);
                return ReviewResponse;
            }
        }
    }
}

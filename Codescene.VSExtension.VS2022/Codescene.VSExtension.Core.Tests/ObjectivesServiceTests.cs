// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;
using Codescene.VSExtension.Core.Consts;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Models.Cli.Review;
using Codescene.VSExtension.Core.Models.Cli.Rpc;
using Moq;
using Newtonsoft.Json.Linq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class ObjectivesServiceTests
    {
        private const string Repo = "C:\\work\\repo";

        private FakeObjectivesClient _client = null!;
        private ObjectivesService _service = null!;
        private int _changes;

        [TestInitialize]
        public void Setup()
        {
            _client = new FakeObjectivesClient();
            _service = new ObjectivesService(_client, new Mock<ILogger>().Object);
            _service.Changed += (_, __) => _changes++;
        }

        [TestMethod]
        public async Task Snapshot_WhenCapableAndSettled_IsRequestedAndServed()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);

            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            Assert.AreEqual(Repo, _client.Requests.Single());
            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 2));
            Assert.IsTrue(_changes > 0);
        }

        [TestMethod]
        public async Task Snapshot_WithoutTheCapability_IsNeverRequested()
        {
            await StartAsync();

            _service.SetContext(new ObjectivesContext(true, true, Repo));

            Assert.AreEqual(0, _client.Requests.Count);
            Assert.IsNull(_service.Current);
        }

        [TestMethod]
        public async Task Snapshot_BeforeTheAuthSettles_IsNotRequested()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);

            _service.SetContext(new ObjectivesContext(true, false, Repo));

            Assert.AreEqual(0, _client.Requests.Count);
        }

        [TestMethod]
        public async Task Snapshot_WhenInactive_IsNotServed()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            _service.SetContext(new ObjectivesContext(false, true, Repo));

            Assert.IsNull(_service.Current);
        }

        [TestMethod]
        public async Task Loading_IsReportedWhileTheRequestIsPending()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);

            _service.SetContext(new ObjectivesContext(true, true, Repo));
            Assert.IsTrue(_service.Loading);
            Assert.IsTrue(_service.WebviewState.HasContent);

            _client.Answer(Snapshot(Repo, 2));
            Assert.IsFalse(_service.Loading);
        }

        [TestMethod]
        public async Task Loading_StopsWhenTheRequestFails()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));

            _client.Fail(new InvalidOperationException("boom"));

            Assert.IsFalse(_service.Loading);
            Assert.IsNull(_service.Current);
        }

        [TestMethod]
        public async Task ObjectivesChanged_ForTheCurrentRepo_ReplacesTheSnapshot()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));
            var before = _changes;

            _client.RaiseObjectivesChanged(Snapshot(Repo, 5));

            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 5));
            Assert.IsTrue(_changes > before);
        }

        [TestMethod]
        public async Task ObjectivesChanged_WithTheSameSnapshot_DoesNotNotify()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));
            var before = _changes;

            _client.RaiseObjectivesChanged(Snapshot(Repo, 2));

            Assert.AreEqual(before, _changes);
        }

        [TestMethod]
        public async Task RepoChange_RequestsTheNewRepo()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            _service.SetContext(new ObjectivesContext(true, true, "C:\\work\\other"));

            CollectionAssert.AreEqual(new[] { Repo, "C:\\work\\other" }, _client.Requests);
            Assert.IsNull(_service.Current);
        }

        [TestMethod]
        public async Task ServerRestart_DropsTheSnapshotsAndIgnoresTheOldResponse()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            var stale = _client.Pending!;

            _client.RaiseServerStarted(Capabilities(ObjectivesConstants.Capabilities.OBJECTIVES));
            stale.TrySetResult(Snapshot(Repo, 9));
            _client.Answer(Snapshot(Repo, 2));

            Assert.AreEqual(2, _client.Requests.Count);
            Assert.IsFalse(ObjectivesSnapshot.ContainsGoal(_service.Current, 9));
            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 2));
        }

        [TestMethod]
        public async Task WorkSessions_FollowTheCapability()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES, ObjectivesConstants.Capabilities.GOALWORKSESSIONS);

            Assert.IsTrue(_service.WorkSessionsCapable);
            Assert.IsTrue(_service.WebviewState.WorkSessions);
        }

        [TestMethod]
        public async Task FindSnapshotWithGoal_FallsBackToOtherRepos()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));
            _client.RaiseObjectivesChanged(Snapshot("C:\\work\\other", 7));

            Assert.AreEqual(Repo, ObjectivesSnapshot.RepoRoot(_service.FindSnapshotWithGoal(2)));
            Assert.AreEqual("C:\\work\\other", ObjectivesSnapshot.RepoRoot(_service.FindSnapshotWithGoal(7)));
            Assert.IsNull(_service.FindSnapshotWithGoal(99));
        }

        [TestMethod]
        public async Task Start_Twice_StartsTheClientOnce()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            await _service.StartAsync();

            Assert.AreEqual(1, _client.Requests.Count);
        }

        [TestMethod]
        public async Task ServerStart_WithTheSameOrNoMetadata_KeepsTheSnapshot()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            _client.RaiseServerStarted(_client.Metadata);
            _client.RaiseServerStarted(null!);

            Assert.AreEqual(1, _client.Requests.Count);
            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 2));
        }

        [TestMethod]
        public async Task ObjectivesChanged_WithoutARepoRoot_IsIgnored()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));
            var before = _changes;

            _client.RaiseObjectivesChanged(new JObject { ["state"] = "ok" });

            Assert.AreEqual(before, _changes);
            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 2));
        }

        [TestMethod]
        public async Task Dispose_StopsListeningToTheClient()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            _service.Dispose();
            _client.RaiseObjectivesChanged(Snapshot(Repo, 5));

            Assert.IsFalse(ObjectivesSnapshot.ContainsGoal(_service.Current, 5));
        }

        [TestMethod]
        public async Task SignOut_DropsTheSnapshots()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));
            var before = _changes;

            _service.SetContext(SignedOut());

            Assert.IsNull(_service.Current);
            Assert.IsNull(_service.FindSnapshotWithGoal(2));
            Assert.IsTrue(_changes > before);
        }

        [TestMethod]
        public async Task SignOut_IgnoresTheResponsesOfThePreviousSession()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            var stale = _client.Pending!;

            _service.SetContext(SignedOut());
            stale.TrySetResult(Snapshot(Repo, 9));
            _client.RaiseObjectivesChanged(Snapshot(Repo, 8));

            Assert.IsNull(_service.FindSnapshotWithGoal(9));
            Assert.IsNull(_service.FindSnapshotWithGoal(8));
        }

        [TestMethod]
        public async Task SignInAgain_RequestsAFreshSnapshot()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));
            _service.SetContext(SignedOut());

            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 3));

            Assert.AreEqual(2, _client.Requests.Count);
            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 3));
        }

        [TestMethod]
        public async Task Loading_OfThePreviousSession_DoesNotEndTheCurrentOne()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            var stale = _client.Pending!;
            _service.SetContext(SignedOut());
            _service.SetContext(new ObjectivesContext(true, true, Repo));

            stale.TrySetResult(Snapshot(Repo, 9));
            var stillLoading = _service.Loading;
            _client.Answer(Snapshot(Repo, 3));

            Assert.IsTrue(stillLoading);
            Assert.IsFalse(_service.Loading);
        }

        [TestMethod]
        public async Task SyncingWhileSignedIn_KeepsTheSnapshot()
        {
            await StartAsync(ObjectivesConstants.Capabilities.OBJECTIVES);
            _service.SetContext(new ObjectivesContext(true, true, Repo));
            _client.Answer(Snapshot(Repo, 2));

            _service.SetContext(new ObjectivesContext(true, false, Repo, true));

            Assert.IsTrue(ObjectivesSnapshot.ContainsGoal(_service.Current, 2));
        }

        internal static JObject Snapshot(string repo, int goalId)
        {
            return new JObject
            {
                ["repo-root"] = repo,
                ["state"] = "ok",
                ["objectives"] = new JArray { new JObject { ["kind"] = "goal", ["id"] = goalId } },
            };
        }

        private static ObjectivesContext SignedOut()
        {
            return new ObjectivesContext(true, false, Repo, false);
        }

        private static ServerMetadata Capabilities(params string[] capabilities)
        {
            return new ServerMetadata { Sha = "sha", Capabilities = capabilities.ToList() };
        }

        private async Task StartAsync(params string[] capabilities)
        {
            _client.Metadata = Capabilities(capabilities);
            await _service.StartAsync();
        }

        private sealed class FakeObjectivesClient : IIdeServerObjectivesClient
        {
            public event EventHandler<ServerStartEvent>? ServerStarted;

            public event EventHandler<JObject>? ObjectivesChanged;

            public ServerMetadata Metadata { get; set; } = new ServerMetadata();

            public List<string> Requests { get; } = new List<string>();

            public TaskCompletionSource<JObject>? Pending { get; private set; }

            public Task<ServerMetadata> StartAsync(CancellationToken cancellationToken = default) => Task.FromResult(Metadata);

            public Task<JObject> ObjectivesAsync(string repoPath, bool? refresh = null, CancellationToken cancellationToken = default)
            {
                Requests.Add(repoPath);
                Pending = new TaskCompletionSource<JObject>();
                return Pending.Task;
            }

            public Task<JObject> GoalWorkSessionStartAsync(string repoPath, int goalId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task<CliReviewModel> ReviewContentAsync(string repoPath, string relativePath, string content, CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public void Answer(JObject snapshot) => Pending!.TrySetResult(snapshot);

            public void Fail(Exception error) => Pending!.TrySetException(error);

            public void RaiseObjectivesChanged(JObject snapshot) => ObjectivesChanged?.Invoke(this, snapshot);

            public void RaiseServerStarted(ServerMetadata metadata) => ServerStarted?.Invoke(this, new ServerStartEvent { Metadata = metadata, Restart = true });
        }
    }
}

// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.AiPrompt;
using Codescene.VSExtension.Core.Application.Cache.Review;
using Codescene.VSExtension.Core.Interfaces;
using Codescene.VSExtension.Core.Interfaces.Cli;
using Codescene.VSExtension.Core.Interfaces.Git;
using Codescene.VSExtension.Core.Models;
using Codescene.VSExtension.Core.Models.Cache.Review;
using Codescene.VSExtension.Core.Models.Cli.Delta;
using Codescene.VSExtension.Core.Util;
using Moq;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class AiPromptSourcesTests
    {
        private string _tempDir = null!;
        private string _file = null!;
        private Mock<IOpenDocumentContentProvider> _documents = null!;
        private Mock<ICodeReviewer> _reviewer = null!;
        private Mock<ILogger> _logger = null!;
        private AiPromptSources _sources = null!;

        [TestInitialize]
        public void Setup()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "AiPromptSourcesTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _file = Path.Combine(_tempDir, "orders.js");
            File.WriteAllText(_file, "on disk");
            _documents = new Mock<IOpenDocumentContentProvider>();
            _reviewer = new Mock<ICodeReviewer>();
            _logger = new Mock<ILogger>();
            _sources = new AiPromptSources(_documents.Object, _reviewer.Object, _logger.Object);
        }

        [TestCleanup]
        public void Cleanup()
        {
            Directory.Delete(_tempDir, true);
        }

        [TestMethod]
        public async Task ReviewAsync_ReviewsTheOpenDocument()
        {
            var review = new FileReviewModel();
            _documents.Setup(x => x.GetContentForReviewAsync(_file, It.IsAny<CancellationToken>())).ReturnsAsync("in editor");
            _reviewer.Setup(x => x.ReviewWithDeltaAsync(_file, "in editor", It.IsAny<CancellationToken>()))
                .ReturnsAsync((review, (DeltaResponseModel)null!));

            Assert.AreSame(review, await _sources.ReviewAsync(_file));
        }

        [TestMethod]
        public async Task ReviewAsync_ReadsTheFileWhenItIsNotOpen()
        {
            var review = new FileReviewModel();
            _reviewer.Setup(x => x.ReviewWithDeltaAsync(_file, "on disk", It.IsAny<CancellationToken>()))
                .ReturnsAsync((review, (DeltaResponseModel)null!));

            Assert.AreSame(review, await _sources.ReviewAsync(_file));
        }

        [TestMethod]
        public async Task ReviewAsync_UsesTheCachedReview()
        {
            var cached = new FileReviewModel();
            new ReviewCacheService().Put(new ReviewCacheEntry("on disk", _file, cached));

            Assert.AreSame(cached, await _sources.ReviewAsync(_file));
            _reviewer.Verify(x => x.ReviewWithDeltaAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task ReviewAsync_ReturnsNullAndWarnsWhenTheReviewFails()
        {
            _reviewer.Setup(x => x.ReviewWithDeltaAsync(_file, "on disk", It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("cs-ide is down"));

            Assert.IsNull(await _sources.ReviewAsync(_file));
            _logger.Verify(x => x.Warn(It.Is<string>(m => m.Contains("orders.js") && m.Contains("cs-ide is down")), It.IsAny<bool>()), Times.Once);
        }

        [TestMethod]
        public void RepositoryRoot_IsTheWorkingDirectoryOfTheFilesRepository()
        {
            LibGit2Sharp.Repository.Init(_tempDir);

            Assert.IsTrue(RpcPath.PathsEqual(_tempDir, _sources.RepositoryRoot(_file)));
        }

        [TestMethod]
        public void RepositoryRoot_IsNullForAPathWithoutADirectory()
        {
            Assert.IsNull(_sources.RepositoryRoot("orders.js"));
        }

        [TestMethod]
        public void ReadRepoInstructions_ReadsTheRepositorysPromptFile()
        {
            Directory.CreateDirectory(Path.Combine(_tempDir, ".codescene"));
            File.WriteAllText(Path.Combine(_tempDir, ".codescene", "ai-prompt.md"), "Follow CONTRIBUTING.md.");

            Assert.AreEqual("Follow CONTRIBUTING.md.", _sources.ReadRepoInstructions(_tempDir));
        }

        [TestMethod]
        public void ReadRepoInstructions_IsNullWithoutAPromptFile()
        {
            Assert.IsNull(_sources.ReadRepoInstructions(_tempDir));
        }

        [TestMethod]
        public void ReadRepoInstructions_IsNullAndWarnsWhenTheFileCannotBeRead()
        {
            Directory.CreateDirectory(Path.Combine(_tempDir, ".codescene"));
            var file = Path.Combine(_tempDir, ".codescene", "ai-prompt.md");
            File.WriteAllText(file, "locked");

            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.IsNull(_sources.ReadRepoInstructions(_tempDir));
            }

            _logger.Verify(x => x.Warn(It.Is<string>(m => m.Contains("ai-prompt.md")), It.IsAny<bool>()), Times.Once);
        }
    }
}

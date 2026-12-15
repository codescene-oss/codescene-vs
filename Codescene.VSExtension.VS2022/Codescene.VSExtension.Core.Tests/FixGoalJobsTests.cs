// Copyright (c) CodeScene. All rights reserved.

using Codescene.VSExtension.Core.Application.Objectives;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class FixGoalJobsTests
    {
        [TestMethod]
        public void Add_ListsARunningFixGoalJob()
        {
            var jobs = new FixGoalJobs();

            Assert.IsTrue(jobs.Add(2, "C:\\repo\\src\\orders.js"));

            var job = jobs.Jobs.Single();
            Assert.AreEqual("fixGoal", job.Type);
            Assert.AreEqual("running", job.State);
            Assert.AreEqual(2, job.GoalId);
            Assert.AreEqual("C:\\repo\\src\\orders.js", job.File.FileName);
        }

        [TestMethod]
        public void Add_TheSameGoalAndFileTwice_IsRefusedRegardlessOfCase()
        {
            var jobs = new FixGoalJobs();
            jobs.Add(2, "C:\\repo\\src\\orders.js");

            Assert.IsFalse(jobs.Add(2, "c:/repo/src/ORDERS.js"));
            Assert.IsTrue(jobs.Add(3, "C:\\repo\\src\\orders.js"));
        }

        [TestMethod]
        public void Remove_AndClear_NotifyOnlyWhenSomethingChanged()
        {
            var jobs = new FixGoalJobs();
            var changes = 0;
            jobs.Changed += (_, __) => changes++;

            jobs.Remove(2, "C:\\repo\\a.js");
            jobs.Clear();
            jobs.Add(2, "C:\\repo\\a.js");
            jobs.Remove(2, "C:\\repo\\a.js");

            Assert.AreEqual(2, changes);
            Assert.AreEqual(0, jobs.Jobs.Count);
        }

        [TestMethod]
        public void Add_WithAnEmptyOrInvalidPath_StillKeysTheJob()
        {
            var jobs = new FixGoalJobs();

            Assert.IsTrue(jobs.Add(2, string.Empty));
            Assert.IsFalse(jobs.Add(2, null!));
            Assert.IsTrue(jobs.Add(2, @"C:\repo\a|b.js"));
            Assert.IsTrue(jobs.Has(2, "c:/repo/A|B.js"));
        }
    }
}

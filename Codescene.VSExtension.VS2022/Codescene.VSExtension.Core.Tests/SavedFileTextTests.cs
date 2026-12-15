// Copyright (c) CodeScene. All rights reserved.

using System.Text;
using Codescene.VSExtension.Core.Application.Objectives;

namespace Codescene.VSExtension.Core.Tests
{
    [TestClass]
    public class SavedFileTextTests
    {
        private string _path = null!;

        [TestInitialize]
        public void Setup()
        {
            _path = Path.Combine(Path.GetTempPath(), "cs-saved-file-" + Guid.NewGuid().ToString("N") + ".js");
        }

        [TestCleanup]
        public void Cleanup()
        {
            File.Delete(_path);
        }

        [TestMethod]
        public void Replace_WhenTheFileMatches_WritesTheText()
        {
            File.WriteAllBytes(_path, Encoding.UTF8.GetBytes("a = 1;\r\nb = 'å';\n"));

            Assert.IsTrue(SavedFileText.Replace(_path, "a = 1;\r\nb = 'å';\n", "a = 2;\n"));

            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes("a = 2;\n"), File.ReadAllBytes(_path));
        }

        [TestMethod]
        [DataRow("utf-8")]
        [DataRow("utf-16")]
        [DataRow("utf-16BE")]
        [DataRow("utf-32")]
        public void Replace_KeepsTheByteOrderMark(string name)
        {
            var encoding = Encoding.GetEncoding(name);
            File.WriteAllBytes(_path, encoding.GetPreamble().Concat(encoding.GetBytes("old")).ToArray());

            Assert.IsTrue(SavedFileText.Replace(_path, "old", "nëw"));

            CollectionAssert.AreEqual(encoding.GetPreamble().Concat(encoding.GetBytes("nëw")).ToArray(), File.ReadAllBytes(_path));
            Assert.AreEqual("nëw", SavedFileText.Read(_path));
        }

        [TestMethod]
        [DataRow("a much longer original body that gets shorter", "short")]
        [DataRow("short", "a much longer replacement body than the original")]
        public void Replace_ToAShorterOrLongerText_LeavesNoTrailingBytes(string before, string after)
        {
            File.WriteAllText(_path, before);

            Assert.IsTrue(SavedFileText.Replace(_path, before, after));

            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(after), File.ReadAllBytes(_path));
        }

        [TestMethod]
        public void Replace_WhenTheFileChanged_LeavesIt()
        {
            File.WriteAllText(_path, "edited elsewhere");

            Assert.IsFalse(SavedFileText.Replace(_path, "old", "new"));

            Assert.AreEqual("edited elsewhere", File.ReadAllText(_path));
        }

        [TestMethod]
        public void NonUnicodeFile_IsRefusedAndLeftAlone()
        {
            var latin1 = new byte[] { 0x62, 0x3D, 0xE5, 0x3B };
            File.WriteAllBytes(_path, latin1);

            Assert.Throws<InvalidDataException>(() => SavedFileText.Read(_path));
            Assert.Throws<InvalidDataException>(() => SavedFileText.Replace(_path, "b=?;", "b=1;"));

            CollectionAssert.AreEqual(latin1, File.ReadAllBytes(_path));
        }

        [TestMethod]
        public void Replace_WhileAnotherWriterHoldsTheFile_Fails()
        {
            File.WriteAllText(_path, "old");

            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
            {
                Assert.Throws<IOException>(() => SavedFileText.Replace(_path, "old", "new"));
            }

            Assert.AreEqual("old", File.ReadAllText(_path));
        }
    }
}

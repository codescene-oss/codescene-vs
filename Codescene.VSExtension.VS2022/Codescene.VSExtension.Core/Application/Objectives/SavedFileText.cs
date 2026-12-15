// Copyright (c) CodeScene. All rights reserved.

using System.IO;
using System.Linq;
using System.Text;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    public static class SavedFileText
    {
        private static readonly Encoding[] BomEncodings =
        {
            new UTF32Encoding(false, true, true),
            new UTF8Encoding(true, true),
            new UnicodeEncoding(false, true, true),
            new UnicodeEncoding(true, true, true),
        };

        private static readonly Encoding PlainUtf8 = new UTF8Encoding(false, true);

        public static string Read(string path)
        {
            return Decode(File.ReadAllBytes(path), out _);
        }

        public static bool Replace(string path, string expected, string text)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var original = ReadAll(stream);
                if (Decode(original, out var encoding) != expected)
                {
                    return false;
                }

                var preamble = encoding.GetPreamble();
                var replacement = preamble.Concat(encoding.GetBytes(text)).ToArray();
                try
                {
                    Overwrite(stream, replacement);
                }
                catch
                {
                    Overwrite(stream, original);
                    throw;
                }

                return true;
            }
        }

        private static string Decode(byte[] bytes, out Encoding encoding)
        {
            encoding = BomEncodings.FirstOrDefault(candidate => StartsWith(bytes, candidate.GetPreamble())) ?? PlainUtf8;
            var start = encoding.GetPreamble().Length;
            try
            {
                return encoding.GetString(bytes, start, bytes.Length - start);
            }
            catch (DecoderFallbackException ex)
            {
                throw new InvalidDataException("The file is not in a Unicode encoding, so it was not changed", ex);
            }
        }

        private static bool StartsWith(byte[] bytes, byte[] prefix)
        {
            return bytes.Length >= prefix.Length && prefix.Select((value, index) => bytes[index] == value).All(match => match);
        }

        private static byte[] ReadAll(FileStream stream)
        {
            using (var buffer = new MemoryStream())
            {
                stream.CopyTo(buffer);
                return buffer.ToArray();
            }
        }

        private static void Overwrite(FileStream stream, byte[] bytes)
        {
            if (bytes.Length > stream.Length)
            {
                stream.SetLength(bytes.Length);
                stream.Flush(true);
            }

            stream.Position = 0;
            stream.Write(bytes, 0, bytes.Length);
            stream.SetLength(bytes.Length);
            stream.Flush(true);
        }
    }
}

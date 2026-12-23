// Copyright (c) CodeScene. All rights reserved.

using System;
using System.IO;

namespace Codescene.VSExtension.Core.Application.Objectives
{
    internal static class ObjectivesPaths
    {
        public static string Key(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }

            string full;
            try
            {
                full = Path.GetFullPath(path);
            }
            catch (Exception)
            {
                full = path;
            }

            return full.Replace('/', '\\').TrimEnd('\\').ToLowerInvariant();
        }
    }
}

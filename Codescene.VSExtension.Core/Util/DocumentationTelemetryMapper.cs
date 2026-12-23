// Copyright (c) CodeScene. All rights reserved.

namespace Codescene.VSExtension.Core.Util;

public static class DocumentationTelemetryMapper
{
    /// <summary>
    /// Maps a documentation key (e.g., "docs_issues_deep_nested_complexity") to its display name
    /// (e.g., "Deep, Nested Complexity"). If the key is not found in the mapping, returns the
    /// original value unchanged.
    /// </summary>
    /// <param name="category">The documentation category key or display name.</param>
    /// <returns>The display name if a mapping exists, otherwise the original value.</returns>
    public static string MapCategoryToDisplayName(string category)
    {
        if (string.IsNullOrEmpty(category))
        {
            return category;
        }

        return DocumentationMappings.DocNameMap.TryGetValue(category, out var displayName)
            ? displayName
            : category;
    }
}

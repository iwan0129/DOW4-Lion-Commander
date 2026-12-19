using System;

internal static class LionChapterKeepResolver
{
    private const string ChapterKeepDisplayName = "Chapter Keep";

    internal static bool IsChapterKeep(string displayName, bool isSpaceMarine)
    {
        return isSpaceMarine
            && string.Equals(
                displayName?.Trim(),
                ChapterKeepDisplayName,
                StringComparison.OrdinalIgnoreCase);
    }
}

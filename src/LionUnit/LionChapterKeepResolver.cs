using System;

internal static class LionChapterKeepResolver
{
    private const string ChapterKeepDisplayName = "Chapter Keep";
    private const string SpaceMarineHeadquartersDataName = "Headquarter";

    internal static bool IsChapterKeep(string displayName, bool isSpaceMarine)
    {
        if (!isSpaceMarine)
        {
            return false;
        }

        var normalizedName = displayName?.Trim();
        return string.Equals(
                normalizedName,
                ChapterKeepDisplayName,
                StringComparison.OrdinalIgnoreCase)
            || string.Equals(
                normalizedName,
                SpaceMarineHeadquartersDataName,
                StringComparison.OrdinalIgnoreCase);
    }
}

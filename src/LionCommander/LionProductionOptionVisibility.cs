internal static class LionProductionOptionVisibility
{
    internal static bool ShouldUnhide(
        bool lionSelected,
        bool productionModelExists,
        bool isLimitedUnit,
        bool isHidden)
    {
        return lionSelected && productionModelExists && isLimitedUnit && isHidden;
    }
}

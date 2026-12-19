internal static class LionProductionOptionVisibility
{
    internal static bool ShouldUnhide(
        bool productionModelExists,
        bool isLimitedUnit,
        bool isHidden)
    {
        return productionModelExists && isLimitedUnit && isHidden;
    }
}

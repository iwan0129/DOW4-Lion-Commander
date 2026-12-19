internal sealed class LionProductionSelectionContext
{
    internal LionProductionSelectionContext(int entityId, string providerId)
    {
        EntityId = entityId;
        ProviderId = providerId ?? string.Empty;
    }

    internal int EntityId { get; }
    internal string ProviderId { get; }
}

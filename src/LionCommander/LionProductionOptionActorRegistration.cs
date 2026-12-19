internal static class LionProductionOptionActorRegistration
{
    internal static bool ShouldCreate(
        int selectedEntityId,
        int registeredEntityId,
        bool lionSelected,
        bool actorAlreadyExists)
    {
        return selectedEntityId == registeredEntityId
            && lionSelected
            && !actorAlreadyExists;
    }
}

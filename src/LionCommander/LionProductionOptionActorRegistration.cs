internal static class LionProductionOptionActorRegistration
{
    internal static bool ShouldCreate(
        int selectedEntityId,
        int registeredEntityId,
        bool actorAlreadyExists)
    {
        return selectedEntityId == registeredEntityId
            && !actorAlreadyExists;
    }
}

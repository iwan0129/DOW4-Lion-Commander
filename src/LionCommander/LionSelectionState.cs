using System.Collections.Concurrent;
using System.Collections.Generic;

internal sealed class LionSelectionState
{
    private readonly ConcurrentDictionary<string, byte> selectedSlots = new();

    internal IEnumerable<string> SelectedSlots => selectedSlots.Keys;

    internal void SelectLion(string battleSlotId)
    {
        selectedSlots[battleSlotId] = 0;
    }

    internal void Clear(string battleSlotId)
    {
        selectedSlots.TryRemove(battleSlotId, out _);
    }

    internal bool IsLionSelected(string battleSlotId)
    {
        return selectedSlots.ContainsKey(battleSlotId);
    }

    internal bool ShouldRegisterHero(string battleSlotId, bool chosenIdentifierIsLion)
    {
        return chosenIdentifierIsLion && IsLionSelected(battleSlotId);
    }
}

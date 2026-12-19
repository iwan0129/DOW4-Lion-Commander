using System.Collections.Concurrent;
using System.Collections.Generic;

internal sealed class LionSelectionState<TSlot> where TSlot : struct
{
    private readonly ConcurrentDictionary<TSlot, byte> selectedSlots = new();

    internal IEnumerable<TSlot> SelectedSlots => selectedSlots.Keys;

    internal void SelectLion(TSlot battleSlotId)
    {
        selectedSlots[battleSlotId] = 0;
    }

    internal void Clear(TSlot battleSlotId)
    {
        selectedSlots.TryRemove(battleSlotId, out _);
    }

    internal bool IsLionSelected(TSlot battleSlotId)
    {
        return selectedSlots.ContainsKey(battleSlotId);
    }

    internal bool ShouldRegisterHero(TSlot battleSlotId, bool chosenIdentifierIsLion)
    {
        return chosenIdentifierIsLion && IsLionSelected(battleSlotId);
    }
}

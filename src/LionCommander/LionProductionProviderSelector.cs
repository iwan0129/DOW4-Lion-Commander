using System;
using System.Collections.Generic;

internal sealed class LionProductionProviderCandidate
{
    internal LionProductionProviderCandidate(string providerId)
    {
        ProviderId = providerId;
    }

    internal string ProviderId { get; }
}

internal static class LionProductionProviderSelector
{
    internal static bool TrySelectProvider(
        IEnumerable<LionProductionProviderCandidate> providers,
        string selectedProviderId,
        string requestedProviderId,
        out string redirectedProviderId)
    {
        redirectedProviderId = string.Empty;
        if (providers == null
            || string.IsNullOrWhiteSpace(selectedProviderId)
            || string.IsNullOrWhiteSpace(requestedProviderId))
        {
            return false;
        }

        if (string.Equals(selectedProviderId, requestedProviderId, StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var provider in providers)
        {
            if (provider == null
                || string.IsNullOrWhiteSpace(provider.ProviderId)
                || !string.Equals(provider.ProviderId, selectedProviderId, StringComparison.Ordinal))
            {
                continue;
            }

            redirectedProviderId = provider.ProviderId;
            return true;
        }

        return false;
    }
}

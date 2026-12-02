using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Infrastructure.Tests.Persistence;

internal sealed class FixedPreferencePath(string preferencePath) : IDatabaseSelectionPreferenceStorePath
{
    public string PreferencePath { get; } = preferencePath;
}

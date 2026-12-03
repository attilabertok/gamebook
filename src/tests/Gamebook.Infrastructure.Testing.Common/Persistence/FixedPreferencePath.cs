using Gamebook.Infrastructure.BookPreferences;

namespace Gamebook.Infrastructure.Testing.Common.Persistence;

internal sealed class FixedPreferencePath(string preferencePath) : IDatabaseSelectionPreferenceStorePath
{
    public string PreferencePath { get; } = preferencePath;
}

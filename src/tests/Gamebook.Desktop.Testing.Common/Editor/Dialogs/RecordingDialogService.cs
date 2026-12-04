using Gamebook.Domain.Characters;
using Gamebook.Editor.Dialogs;

namespace Gamebook.Desktop.Testing.Common.Editor.Dialogs;

internal sealed class RecordingDialogService : IDialogService
{
    public bool Answer { get; set; }

    public TaskCompletionSource<bool>? Gate { get; set; }

    public List<int> RenameConfirmations { get; } = [];

    public List<int> DeleteConfirmations { get; } = [];

    public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<bool> ConfirmRenameCharacterAsync(CharacterName from, CharacterName to, int lineCount, CancellationToken cancellationToken = default)
    {
        RenameConfirmations.Add(lineCount);
        return Gate?.Task ?? Task.FromResult(Answer);
    }

    public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken cancellationToken = default)
    {
        DeleteConfirmations.Add(lineCount);
        return Gate?.Task ?? Task.FromResult(Answer);
    }
}

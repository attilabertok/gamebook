using System.Collections.Immutable;
using System.ComponentModel;
using Gamebook.Application.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Reading.Messages;
using Gamebook.Editor.Preview;
using Gamebook.UI.Story;

namespace Gamebook.Editor.Playtesting;

public sealed class PlaytestViewModel : INotifyPropertyChanged
{
    private readonly SavedStoryEntrySource source;
    private readonly ReaderController controller;
    private readonly CharacterPalette palette;

    public PlaytestViewModel(
        IEnumerable<Entry> entries,
        CharacterPalette? palette = null,
        MentionSyntax syntax = MentionSyntax.Legacy)
    {
        source = new SavedStoryEntrySource(entries);
        controller = new ReaderController(source);
        this.palette = palette ?? CharacterPalette.Empty;
        Syntax = syntax;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public CharacterPalette Palette => palette;

    public MentionSyntax Syntax { get; }

    public EntryId? CurrentEntryId => controller.State.Current.Trail.IsEmpty ? null : controller.State.Current.Trail[^1].Id;

    public string CurrentLocation => CurrentEntryId?.FormatForDisplay() ?? "No entry loaded";

    public bool CanGoBack => !controller.State.Back.IsEmpty;

    public bool CanGoForward => !controller.State.Forward.IsEmpty;

    public string ErrorMessage { get; private set; } = string.Empty;

    public ImmutableArray<PreviewChoice> Choices => [.. controller.State.Current.CurrentChoices.Select(choice => new PreviewChoice(choice.Text, choice.Target))];

    public ImmutableArray<ImmutableArray<PreviewLine>> Story =>
        [.. controller.State.Current.Story.Select(item => item.Lines.Select(line => new PreviewLine(line.Speaker, line.Text, palette.Resolve(line.Speaker))).ToImmutableArray())];

    public ImmutableArray<string> StorySourceTexts => [.. controller.State.Current.Story.Select(item => item.Text)];

    public Task<bool> StartAsync(EntryId id, CancellationToken cancellationToken = default) => LoadAsync(id, new StartReading(id), cancellationToken);

    public Task<bool> FollowAsync(EntryId id, CancellationToken cancellationToken = default) => LoadAsync(id, new FollowEntry(id), cancellationToken);

    public Task<bool> GoBackAsync(CancellationToken cancellationToken = default) => DispatchAsync(new GoBack(), cancellationToken);

    public Task<bool> GoForwardAsync(CancellationToken cancellationToken = default) => DispatchAsync(new GoForward(), cancellationToken);

    public Task<bool> RestartAsync(CancellationToken cancellationToken = default) => DispatchAsync(new Restart(), cancellationToken);

    private Task<bool> LoadAsync(EntryId id, ReaderMessageBase message, CancellationToken cancellationToken = default)
    {
        if (!source.Contains(id))
        {
            ErrorMessage = $"Entry {id.FormatForDisplay()} is missing from this saved snapshot.";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ErrorMessage)));
            return Task.FromResult(false);
        }

        return DispatchAsync(message, cancellationToken);
    }

    private async Task<bool> DispatchAsync(ReaderMessageBase message, CancellationToken cancellationToken = default)
    {
        await controller.DispatchAsync(message, cancellationToken);
        ErrorMessage = string.Empty;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
        return true;
    }
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Services;

namespace Gamebook.Editor.ViewModels;

public sealed class CharactersViewModel : INotifyPropertyChanged
{
    private readonly EditorAuthoringService authoringService;
    private readonly IDialogService dialogService;
    private readonly ObservableCollection<CharacterItemViewModel> items = [];
    private string errorMessage = string.Empty;
    private string newName = string.Empty;
    private bool isBusy;
    private CharacterItemViewModel? selected;

    public CharactersViewModel(EditorAuthoringService authoringService, IDialogService dialogService)
    {
        this.authoringService = authoringService ?? throw new ArgumentNullException(nameof(authoringService));
        this.dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        Items = new ReadOnlyObservableCollection<CharacterItemViewModel>(items);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ReadOnlyObservableCollection<CharacterItemViewModel> Items { get; }

    public Task PendingColorSave { get; private set; } = Task.CompletedTask;

    public CharacterItemViewModel? Selected
    {
        get => selected;
        set => SetProperty(ref selected, value);
    }

    public string ErrorMessage
    {
        get => errorMessage;
        private set => SetProperty(ref errorMessage, value);
    }

    public string NewName
    {
        get => newName;
        set => SetProperty(ref newName, value ?? string.Empty);
    }

    public bool IsBusy
    {
        get => isBusy;
        private set => SetProperty(ref isBusy, value);
    }

    public Task<bool> RefreshAsync(CancellationToken ct) =>
        RunExclusiveAsync(async () =>
        {
            await ReloadAsync(selected?.Name, ct);
            return true;
        });

    public Task<bool> AddAsync(string? name, CancellationToken ct) =>
        RunExclusiveAsync(async () =>
        {
            var result = await authoringService.AddCharacterAsync(name, NameColor.Default, ct);
            if (!Succeeded(result))
            {
                return false;
            }

            NewName = string.Empty;
            await ReloadAsync(CharacterName.Create(name).Match(static value => value, static _ => null!), ct);
            return true;
        });

    public Task<bool> RenameAsync(CharacterItemViewModel item, string? newName, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(item);

        return RunExclusiveAsync(async () =>
        {
            var parsed = CharacterName.Create(newName);
            var target = parsed.Match(static value => value, static _ => null!);
            if (target is null)
            {
                ErrorMessage = parsed.Match(static _ => string.Empty, static error => error.Message);
                return false;
            }

            if (string.Equals(target.Value, item.Name.Value, StringComparison.Ordinal))
            {
                return false;
            }

            var count = await CountLinesAsync(item.Name, ct);
            if (count is not { } lineCount
                || !await dialogService.ConfirmRenameCharacterAsync(item.Name, target, lineCount, ct))
            {
                return false;
            }

            var result = await authoringService.RenameCharacterAsync(item.Name, newName, ct);
            if (!Succeeded(result))
            {
                return false;
            }

            await ReloadAsync(target, ct);
            return true;
        });
    }

    public Task<bool> DeleteAsync(CharacterItemViewModel item, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(item);

        return RunExclusiveAsync(async () =>
        {
            var count = await CountLinesAsync(item.Name, ct);
            if (count is not { } lineCount
                || !await dialogService.ConfirmDeleteCharacterAsync(item.Name, lineCount, ct))
            {
                return false;
            }

            var result = await authoringService.DeleteCharacterAsync(item.Name, ct);
            if (!Succeeded(result))
            {
                return false;
            }

            await ReloadAsync(null, ct);
            return true;
        });
    }

    private static string FormatError(EditorError error) =>
        error switch
        {
            EditorDatabaseFailure failure => failure.Message,
            InvalidCharacter invalid => invalid.Message,
            CharacterAlreadyExists existing => $"Character '{existing.Name.Value}' already exists.",
            CharacterDoesNotExist missing => $"Character '{missing.Name.Value}' does not exist.",
            _ => error.ToString() ?? "Unknown editor error.",
        };

    private async Task<bool> RunExclusiveAsync(Func<Task<bool>> operation)
    {
        if (IsBusy)
        {
            return false;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            return await operation();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<int?> CountLinesAsync(CharacterName name, CancellationToken ct)
    {
        var result = await authoringService.CountCharacterLinesAsync(name, ct);
        return result.Match(
            onSuccess: static count => (int?)count,
            onFailure: error =>
            {
                ErrorMessage = FormatError(error);
                return null;
            });
    }

    private async Task ReloadAsync(CharacterName? select, CancellationToken ct)
    {
        var result = await authoringService.LoadCharactersAsync(ct);
        var characters = result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException(FormatError(error)));

        foreach (var item in items)
        {
            item.ColorChanged -= OnItemColorChanged;
        }

        items.Clear();
        foreach (var character in characters)
        {
            var item = new CharacterItemViewModel(character);
            item.ColorChanged += OnItemColorChanged;
            items.Add(item);
        }

        Selected = select is null ? null : items.FirstOrDefault(item => item.Name.Equals(select));
    }

    private void OnItemColorChanged(CharacterItemViewModel item, NameColor color) =>
        PendingColorSave = SaveColorAsync(PendingColorSave, item.Name, color);

    private async Task SaveColorAsync(Task previous, CharacterName name, NameColor color)
    {
        await previous;
        try
        {
            var result = await authoringService.SetCharacterColorAsync(name, color, CancellationToken.None);
            _ = Succeeded(result);
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.GetBaseException().Message;
        }
    }

    private bool Succeeded<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: static _ => true,
            onFailure: error =>
            {
                ErrorMessage = FormatError(error);
                return false;
            });

    private bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

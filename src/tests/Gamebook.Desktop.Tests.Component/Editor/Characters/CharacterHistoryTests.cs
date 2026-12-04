using AutoFixture;
using Avalonia.Controls;
using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;

namespace Gamebook.Desktop.Tests.Component.Editor.Characters;

public sealed class CharacterHistoryTests
{
    private readonly EditorFixture fixture = new(dialogs: new HistoryDialogs());
    private readonly CancellationToken ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Browsing_back_and_forward_preserves_selection_and_a_new_visit_replaces_forward_history()
    {
        var model = await LoadCharactersAsync();
        var items = model.Items.ToArray();
        await model.TrySelectAsync(items[0], null, ct);
        await model.TrySelectByNameAsync(items[1].Name.Value, null, ct);
        await model.TrySelectAsync(items[2], null, ct);

        await model.GoBackAsync(null, ct);
        model.Selected.Should().Be(items[1]);
        await model.GoForwardAsync(null, ct);
        model.Selected.Should().Be(items[2]);
        await model.GoBackAsync(null, ct);
        await model.TrySelectAsync(items[0], null, ct);

        model.CanGoForward.Should().BeFalse();
        model.CanGoBack.Should().BeTrue();
        await model.GoBackAsync(null, ct);
        model.Selected.Should().Be(items[1]);
    }

    [Fact]
    public async Task Cancelled_colour_prompt_keeps_the_same_history_position_and_pending_edit()
    {
        var model = await LoadCharactersAsync();
        await model.TrySelectAsync(model.Items.First(), null, ct);
        var current = model.Items.Last();
        await model.TrySelectAsync(current, null, ct);
        current.ColorEditor.Hex = fixture.Create<NameColor>().Hex;

        await model.GoBackAsync(null, ct);

        model.Selected.Should().Be(current);
        model.HasPendingColour.Should().BeTrue();
        model.CanGoBack.Should().BeTrue();
        model.CanGoForward.Should().BeFalse();
    }

    [Fact]
    public async Task Reloads_and_renames_preserve_history_and_deletions_remove_unreachable_characters()
    {
        var model = await LoadCharactersAsync();
        var starting = model.Items.First().Name;
        var renamed = fixture.Create<CharacterName>();
        foreach (var item in model.Items)
        {
            await model.TrySelectAsync(item, null, ct);
        }

        await model.RenameAsync(model.Selected!, renamed.Value, ct);
        await model.RefreshAsync(ct);
        await model.GoBackAsync(null, ct);
        var middle = model.Selected!.Name;
        await model.GoForwardAsync(null, ct);
        model.Selected!.Name.Should().Be(renamed);
        await model.GoBackAsync(null, ct);
        model.Selected!.Name.Should().Be(middle);
        await model.DeleteAsync(model.Selected, ct);

        model.Selected!.Name.Should().Be(starting);
        await model.GoForwardAsync(null, ct);
        model.Selected!.Name.Should().Be(renamed);
        model.CanGoForward.Should().BeFalse();
    }

    private async Task<CharactersViewModel> LoadCharactersAsync()
    {
        fixture.Store.Characters.AddRange(fixture.CreateMany<Character>(3));
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(ct);
        return model;
    }

    private sealed class HistoryDialogs : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => throw new InvalidOperationException(message);

        public Task<bool> ConfirmRenameCharacterAsync(CharacterReferenceRename rename, CharacterUsageCounts usage, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, CharacterUsageCounts usage, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken cancellationToken = default) => Task.FromResult(UnsavedChangesDecision.Cancel);
    }
}

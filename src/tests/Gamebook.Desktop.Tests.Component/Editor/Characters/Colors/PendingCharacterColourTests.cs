using AutoFixture;
using Avalonia.Controls;
using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;

namespace Gamebook.Desktop.Tests.Component.Editor.Characters.Colors;

public sealed class PendingCharacterColourTests
{
    [Theory]
    [InlineData(UnsavedChangesDecision.Cancel, false, true)]
    [InlineData(UnsavedChangesDecision.Discard, true, false)]
    [InlineData(UnsavedChangesDecision.Save, true, false)]
    public async Task Leaving_a_pending_colour_requires_an_explicit_decision(UnsavedChangesDecision decision, bool expectedExit, bool expectedPending)
    {
        var fixture = new EditorFixture(dialogs: new Decisions(decision));
        fixture.Store.Characters.Add(fixture.Create<Character>());
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        model.Selected = model.Items[0];
        model.Selected.ColorEditor.Hex = fixture.Create<NameColor>().Hex;

        var canExit = await model.EnsurePendingColourAsync(null, TestContext.Current.CancellationToken);

        canExit.Should().Be(expectedExit);
        model.Selected.IsColorPending.Should().Be(expectedPending);
    }

    [Fact]
    public async Task Authorizing_a_book_replacement_keeps_a_discarded_colour_pending_until_the_book_is_replaced()
    {
        var fixture = new EditorFixture(dialogs: new Decisions(UnsavedChangesDecision.Discard));
        fixture.Store.Characters.Add(fixture.Create<Character>());
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        var character = model.Items.Single();
        model.Selected = character;
        var colour = fixture.Create<NameColor>();
        character.ColorEditor.Hex = colour.Hex;

        var canReplace = await model.ConfirmPendingColourForDatabaseReplacementAsync(null, TestContext.Current.CancellationToken);

        canReplace.Should().BeTrue();
        character.HasPendingColour.Should().BeTrue();
        character.Color.Should().Be(colour);
    }

    [Fact]
    public async Task Renaming_keeps_the_requested_name_when_the_edit_changes_during_the_colour_prompt()
    {
        var dialogs = new DelayedColourDecision();
        var fixture = new EditorFixture(dialogs: dialogs);
        var original = fixture.Create<Character>();
        fixture.Store.Characters.Add(original);
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        var item = model.Items.Single();
        model.Selected = item;
        item.ColorEditor.Hex = "invalid colour";
        var requested = fixture.Create<CharacterName>();
        item.EditName = requested.Value;

        var rename = model.RenameWithDraftProtectionAsync(item, null, TestContext.Current.CancellationToken);
        item.EditName = fixture.Create<CharacterName>().Value;
        dialogs.Decision.SetResult(UnsavedChangesDecision.Discard);

        (await rename).Should().BeTrue();
        fixture.Store.Characters.Should().ContainSingle().Which.Name.Should().Be(requested);
    }

    private sealed class DelayedColourDecision : IDialogService
    {
        public TaskCompletionSource<UnsavedChangesDecision> Decision { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken cancellationToken = default) =>
            Decision.Task.WaitAsync(cancellationToken);

        public Task<bool> ConfirmRenameCharacterAsync(CharacterReferenceRename rename, CharacterUsageCounts usage, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => throw new InvalidOperationException(message);
    }

    private sealed class Decisions(UnsavedChangesDecision decision) : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken cancellationToken = default) => Task.FromResult(decision);
    }
}

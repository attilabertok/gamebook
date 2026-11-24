using AutoFixture;
using Avalonia.Controls;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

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

    private sealed class Decisions(UnsavedChangesDecision decision) : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken ct) => Task.CompletedTask;

        public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken ct) => Task.FromResult(decision);
    }
}

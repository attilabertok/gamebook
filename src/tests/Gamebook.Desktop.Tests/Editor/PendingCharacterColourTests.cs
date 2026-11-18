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

    private sealed class Decisions(UnsavedChangesDecision decision) : IDialogService
    {
        public Task ShowErrorAsync(string message, CancellationToken ct) => Task.CompletedTask;

        public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken ct) => Task.FromResult(decision);
    }
}

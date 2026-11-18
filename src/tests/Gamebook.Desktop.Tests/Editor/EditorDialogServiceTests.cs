using AutoFixture;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using GameBook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EditorDialogServiceTests
{
    [AvaloniaFact]
    public async Task Preview_mentions_return_a_character_navigation_intent()
    {
        var fixture = new GamebookFixture();
        var name = fixture.Create<CharacterName>().Value;
        var text = $"@[{name}]";
        var factory = new RecordingFactory();
        fixture.Inject<IEditorDialogFactory>(factory);
        IDialogService dialogs = fixture.Create<DialogService>();
        var owner = new Window();
        owner.Show();
        try
        {
            var preview = new EntryPreview([text], [], [[new PreviewLine(null, text, null)]]);
            var operation = dialogs.ShowPreviewNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            var link = factory.Created!.GetLogicalDescendants().OfType<TextBlock>()
                .SelectMany(block => block.Inlines?.OfType<InlineUIContainer>() ?? [])
                .Select(inline => inline.Child).OfType<Button>().Single(button => Equals(button.Content, name));

            link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var result = await operation;
            result.Match(
                intent => intent.Should().BeOfType<EditorNavigationIntent.OpenCharacter>().Which.Name,
                () => throw new InvalidOperationException()).Should().Be(name);
        }
        finally
        {
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Scope_dialog_is_created_by_the_injected_factory_and_closes_on_cancellation()
    {
        var factory = new RecordingFactory();
        var fixture = new GamebookFixture();
        fixture.Inject<IEditorDialogFactory>(factory);
        var dialogs = fixture.Create<DialogService>();
        var owner = new Window();
        owner.Show();
        using var cancellation = new CancellationTokenSource();
        var operation = dialogs.ConfirmValidationScopeAsync(owner, cancellation.Token);
        factory.Created.Should().BeOfType<ValidationScopeDialog>();
        factory.Created!.IsVisible.Should().BeTrue();

        cancellation.Cancel();
        Dispatcher.UIThread.RunJobs();
        var act = async () => await operation;
        await act.Should().ThrowAsync<OperationCanceledException>();
        factory.Created.IsVisible.Should().BeFalse();
        owner.Close();
    }

    [Fact]
    public async Task Draft_confirmation_adapter_uses_the_central_dialog_service()
    {
        var dialogs = new RecordingService();
        var fixture = new GamebookFixture();
        fixture.Inject<IDialogService>(dialogs);
        var adapter = fixture.Create<EditorDraftConfirmationService>();
        var description = fixture.Create<EntryId>().Format();
        var decision = await adapter.ConfirmUnsavedChangesAsync(null, description, TestContext.Current.CancellationToken);
        decision.Should().Be(UnsavedChangesDecision.Discard);
        dialogs.Description.Should().Be(description);
    }

    private sealed class RecordingFactory : EditorDialogFactory
    {
        public Window? Created { get; private set; }

        public override T Create<T>()
        {
            var dialog = base.Create<T>();
            Created = dialog;
            return dialog;
        }
    }

    private sealed class RecordingService : IDialogService
    {
        public string Description { get; private set; } = string.Empty;

        public Task ShowErrorAsync(string message, CancellationToken ct) => Task.CompletedTask;

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken ct)
        {
            Description = entryDescription;
            return Task.FromResult(UnsavedChangesDecision.Discard);
        }
    }
}

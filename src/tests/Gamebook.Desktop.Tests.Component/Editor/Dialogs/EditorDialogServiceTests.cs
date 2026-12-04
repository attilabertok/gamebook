using AutoFixture;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Preview;
using Gamebook.Editor.Validation;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using ConfirmationDialog = Gamebook.Editor.Dialogs.ConfirmationDialog;

namespace Gamebook.Desktop.Tests.Component.Editor.Dialogs;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EditorDialogServiceTests
{
    [AvaloniaTheory]
    [InlineData(0, "Delete 'Mira'? 0 lines use this character and will no longer be coloured. This cannot be undone.")]
    [InlineData(1, "Delete 'Mira'? 1 line uses this character and will no longer be coloured. This cannot be undone.")]
    [InlineData(2, "Delete 'Mira'? 2 lines use this character and will no longer be coloured. This cannot be undone.")]
    public Task Delete_character_agrees_with_the_line_count(int lineCount, string message) =>
        AssertCharacterConfirmationAsync(
            (dialogs, token) => dialogs.ConfirmDeleteCharacterAsync(Name("Mira"), lineCount, token),
            message,
            "Delete",
            ConfirmationDefaultAction.Cancel);

    [AvaloniaTheory]
    [InlineData(0, "Rename 'Mira' to 'Iris'? 0 lines will be updated.")]
    [InlineData(1, "Rename 'Mira' to 'Iris'? 1 line will be updated.")]
    [InlineData(2, "Rename 'Mira' to 'Iris'? 2 lines will be updated.")]
    public Task Rename_character_agrees_with_the_line_count(int lineCount, string message) =>
        AssertCharacterConfirmationAsync(
            (dialogs, token) => dialogs.ConfirmRenameCharacterAsync(Name("Mira"), Name("Iris"), lineCount, token),
            message,
            "Rename",
            ConfirmationDefaultAction.Confirm);

    [AvaloniaTheory]
    [InlineData(0, 0, "Delete 'Mira'? 0 speaker lines and 0 inline mentions will refer to an undefined character. Story text is retained. This cannot be undone.")]
    [InlineData(1, 2, "Delete 'Mira'? 1 speaker line and 2 inline mentions will refer to an undefined character. Story text is retained. This cannot be undone.")]
    [InlineData(2, 1, "Delete 'Mira'? 2 speaker lines and 1 inline mention will refer to an undefined character. Story text is retained. This cannot be undone.")]
    public Task Delete_character_agrees_with_each_usage_count(int speakerLines, int mentions, string message) =>
        AssertCharacterConfirmationAsync(
            (dialogs, token) => dialogs.ConfirmDeleteCharacterAsync(Name("Mira"), new CharacterUsageCounts(speakerLines, mentions), token),
            message,
            "Delete",
            ConfirmationDefaultAction.Cancel);

    [AvaloniaTheory]
    [InlineData(0, 0, "Rename 'Mira' to 'Iris'? 0 speaker lines and 0 inline mentions will be updated. Ordinary narration is unchanged.")]
    [InlineData(1, 2, "Rename 'Mira' to 'Iris'? 1 speaker line and 2 inline mentions will be updated. Ordinary narration is unchanged.")]
    [InlineData(2, 1, "Rename 'Mira' to 'Iris'? 2 speaker lines and 1 inline mention will be updated. Ordinary narration is unchanged.")]
    public Task Rename_character_agrees_with_each_usage_count(int speakerLines, int mentions, string message) =>
        AssertCharacterConfirmationAsync(
            (dialogs, token) => dialogs.ConfirmRenameCharacterAsync(
                new CharacterReferenceRename(Name("Mira"), Name("Iris")), new CharacterUsageCounts(speakerLines, mentions), token),
            message,
            "Rename",
            ConfirmationDefaultAction.Confirm);

    [AvaloniaFact]
    public Task Character_confirmation_closes_on_token_cancellation() =>
        WithCharacterConfirmationOwnerAsync(async factory =>
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            var dialogs = new DialogService(factory);
            var operation = dialogs.ConfirmDeleteCharacterAsync(Name("Mira"), 1, cancellation.Token);
            var dialog = factory.Created.Should().BeOfType<ConfirmationDialog>().Which;
            dialog.IsVisible.Should().BeTrue();

            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();

            await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
            dialog.IsVisible.Should().BeFalse();
        });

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
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.OpenCharacter>().Which.Name,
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

    [Fact]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "xUnit1051", Justification = "Verifies positional default overload resolution.")]
    public async Task Positional_default_uses_the_current_entry_description_on_both_calling_surfaces()
    {
        var dialogs = new RecordingService();
        var adapter = new EditorDraftConfirmationService(dialogs);
        IEditorDraftConfirmationService service = adapter;

        (await adapter.ConfirmUnsavedChangesAsync(null, default)).Should().Be(UnsavedChangesDecision.Discard);
        dialogs.Description.Should().Be("Current entry");
        (await service.ConfirmUnsavedChangesAsync(null, default)).Should().Be(UnsavedChangesDecision.Discard);
        dialogs.Description.Should().Be("Current entry");
    }

    private static CharacterName Name(string value) =>
        CharacterName.Create(value).Match(name => name, error => throw new InvalidOperationException(error.Message));

    private static Task AssertCharacterConfirmationAsync(
        Func<DialogService, CancellationToken, Task<bool>> confirm,
        string message,
        string confirmText,
        ConfirmationDefaultAction defaultAction) =>
        WithCharacterConfirmationOwnerAsync(async factory =>
        {
            var operation = confirm(new DialogService(factory), TestContext.Current.CancellationToken);
            var dialog = factory.Created.Should().BeOfType<ConfirmationDialog>().Which;
            dialog.IsVisible.Should().BeTrue();
            factory.Request.Should().Be(new ConfirmationRequest(
                $"{confirmText} character", message, confirmText, "Cancel", defaultAction));
            dialog.Title.Should().Be($"{confirmText} character");
            dialog.GetLogicalDescendants().OfType<TextBlock>().Should().ContainSingle(block => block.Text == message).Which.IsVisible.Should().BeTrue();
            var buttons = dialog.GetLogicalDescendants().OfType<Button>().ToArray();
            var defaultButton = buttons.Single(button => button.IsDefault);
            defaultButton.Content.Should().Be(defaultAction == ConfirmationDefaultAction.Confirm ? confirmText : "Cancel");
            buttons.Single(button => button.IsCancel).Content.Should().Be("Cancel");
            defaultButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            (await operation).Should().Be(defaultAction == ConfirmationDefaultAction.Confirm);
            dialog.IsVisible.Should().BeFalse();
        });

    private static async Task WithCharacterConfirmationOwnerAsync(Func<RecordingFactory, Task> action)
    {
        var lifetime = Avalonia.Application.Current!.ApplicationLifetime.Should().BeAssignableTo<IClassicDesktopStyleApplicationLifetime>().Which;
        var previousWindow = lifetime.MainWindow;
        var owner = new Window();
        var factory = new RecordingFactory();
        try
        {
            lifetime.MainWindow = owner;
            owner.Show();
            await action(factory);
        }
        finally
        {
            factory.Created?.Close();
            owner.Close();
            lifetime.MainWindow = previousWindow;
        }
    }

    private sealed class RecordingFactory : EditorDialogFactory
    {
        public Window? Created { get; private set; }

        public ConfirmationRequest? Request { get; private set; }

        public override ConfirmationDialog CreateConfirmation(ConfirmationRequest request)
        {
            Request = request;
            var dialog = base.CreateConfirmation(request);
            Created = dialog;
            return dialog;
        }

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

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken cancellationToken = default)
        {
            Description = entryDescription;
            return Task.FromResult(UnsavedChangesDecision.Discard);
        }
    }
}

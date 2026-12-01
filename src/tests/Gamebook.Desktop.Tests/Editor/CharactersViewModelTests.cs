using System.Collections.Immutable;
using System.Reflection;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Component")]
public sealed class CharactersViewModelTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RefreshAsync_loads_sorted_items()
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("bob"));
        store.Characters.Add(Character("Ann"));
        var viewModel = Create(store, new RecordingDialogService());

        await viewModel.RefreshAsync(Ct);

        viewModel.Items.Select(item => item.Name.Value).Should().Equal("Ann", "bob");
    }

    [Fact]
    public async Task AddAsync_adds_with_default_color_and_selects_it()
    {
        var store = new FakeGamebookStore();
        var viewModel = Create(store, new RecordingDialogService());

        var added = await viewModel.AddAsync("Ann", Ct);

        added.Should().BeTrue();
        store.Characters.Should().ContainSingle().Which.Color.Should().Be(NameColor.Default);
        viewModel.Selected.Should().NotBeNull();
        viewModel.Selected!.Name.Value.Should().Be("Ann");
        viewModel.Selected.ColorEditor.Hex.Should().Be("#FFB300");
        viewModel.ErrorMessage.Should().BeEmpty();
    }

    [Theory]
    [InlineData("ANN")]
    [InlineData("  ")]
    [InlineData("A[B")]
    public async Task AddAsync_reports_duplicate_or_invalid_names(string name)
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("Ann"));
        var viewModel = Create(store, new RecordingDialogService());
        await viewModel.RefreshAsync(Ct);

        var added = await viewModel.AddAsync(name, Ct);

        added.Should().BeFalse();
        viewModel.ErrorMessage.Should().NotBeEmpty();
        viewModel.Items.Should().ContainSingle();
        store.Characters.Should().ContainSingle();
    }

    [Fact]
    public async Task Editing_the_color_does_not_save_until_applied()
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("Ann"));
        var viewModel = Create(store, new RecordingDialogService());
        await viewModel.RefreshAsync(Ct);
        var item = viewModel.Items[0];

        foreach (var hex in new[] { "#", "#1", "#102", "#102030" })
        {
            item.ColorEditor.Hex = hex;
        }

        store.Characters.Single().Color.Should().Be(NameColor.Default);
        item.IsColorPending.Should().BeTrue();
        item.Color.Should().Be(NameColor.FromRgb(0x10, 0x20, 0x30));

        (await viewModel.ApplyColorAsync(item, Ct)).Should().BeTrue();

        store.Characters.Single().Color.Should().Be(NameColor.FromRgb(0x10, 0x20, 0x30));
        item.IsColorPending.Should().BeFalse();
        item.PersistedColor.Should().Be(NameColor.FromRgb(0x10, 0x20, 0x30));
    }

    [Fact]
    public async Task Revert_restores_the_persisted_color()
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("Ann"));
        var viewModel = Create(store, new RecordingDialogService());
        await viewModel.RefreshAsync(Ct);
        var item = viewModel.Items[0];
        item.ColorEditor.Hex = "#102030";

        item.Revert();

        item.Color.Should().Be(NameColor.Default);
        item.ColorEditor.Hex.Should().Be("#FFB300");
        item.IsColorPending.Should().BeFalse();
    }

    [Fact]
    public async Task Apply_failure_preserves_the_pending_colour_and_keeps_the_error_visible()
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("Ann"));
        var viewModel = Create(ThrowingStore.Create(store, nameof(IGamebookStore.SetCharacterColor)), new RecordingDialogService());
        await viewModel.RefreshAsync(Ct);
        var item = viewModel.Items[0];
        item.ColorEditor.Hex = "#102030";

        (await viewModel.ApplyColorAsync(item, Ct)).Should().BeFalse();

        item.Color.Hex.Should().Be("#102030");
        item.ColorEditor.Hex.Should().Be("#102030");
        viewModel.ErrorMessage.Should().Contain("boom");
        viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Reload_failure_after_a_successful_add_sets_the_error_instead_of_throwing()
    {
        var store = new FakeGamebookStore();
        var viewModel = Create(ThrowingStore.Create(store, nameof(IGamebookStore.LoadCharacters)), new RecordingDialogService());

        var added = await viewModel.AddAsync("Ann", Ct);

        added.Should().BeFalse();
        store.Characters.Should().ContainSingle();
        viewModel.ErrorMessage.Should().Contain("boom");
        viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Apply_is_serialised_with_other_exclusive_operations()
    {
        var store = new FakeGamebookStore(Entry("[Ann]: hi"));
        store.Characters.Add(Character("Ann"));
        var dialogs = new RecordingDialogService { Gate = new TaskCompletionSource<bool>() };
        var viewModel = Create(store, dialogs);
        await viewModel.RefreshAsync(Ct);
        var item = viewModel.Items[0];
        item.ColorEditor.Hex = "#102030";

        var delete = viewModel.DeleteAsync(item, Ct);
        (await viewModel.ApplyColorAsync(item, Ct)).Should().BeFalse();
        store.Characters.Single().Color.Should().Be(NameColor.Default);

        dialogs.Gate.SetResult(true);
        await delete;
    }

    [Fact]
    public async Task RenameAsync_confirms_with_the_affected_line_count_then_renames_and_refreshes()
    {
        var store = new FakeGamebookStore(Entry("[Ann]: hi\n[Ann]: again"));
        store.Characters.Add(Character("Ann"));
        var dialogs = new RecordingDialogService { Answer = true };
        var viewModel = Create(store, dialogs);
        await viewModel.RefreshAsync(Ct);

        var renamed = await viewModel.RenameAsync(viewModel.Items[0], "Anna", Ct);

        renamed.Should().BeTrue();
        dialogs.RenameConfirmations.Should().Equal(2);
        store.Characters.Single().Name.Value.Should().Be("Anna");
        viewModel.Items.Single().Name.Value.Should().Be("Anna");
        viewModel.Selected!.Name.Value.Should().Be("Anna");
    }

    [Fact]
    public async Task RenameAsync_to_an_existing_name_reports_an_error()
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("Ann"));
        store.Characters.Add(Character("Bob"));
        var dialogs = new RecordingDialogService { Answer = true };
        var viewModel = Create(store, dialogs);
        await viewModel.RefreshAsync(Ct);

        var renamed = await viewModel.RenameAsync(viewModel.Items[0], "bob", Ct);

        renamed.Should().BeFalse();
        viewModel.ErrorMessage.Should().NotBeEmpty();
        store.Characters.Select(c => c.Name.Value).Should().BeEquivalentTo("Ann", "Bob");
    }

    [Fact]
    public async Task DeleteAsync_confirms_with_the_affected_line_count_then_deletes()
    {
        var store = new FakeGamebookStore(Entry("[Ann]: hi"));
        store.Characters.Add(Character("Ann"));
        var dialogs = new RecordingDialogService { Answer = true };
        var viewModel = Create(store, dialogs);
        await viewModel.RefreshAsync(Ct);

        var deleted = await viewModel.DeleteAsync(viewModel.Items[0], Ct);

        deleted.Should().BeTrue();
        dialogs.DeleteConfirmations.Should().Equal(1);
        store.Characters.Should().BeEmpty();
        viewModel.Items.Should().BeEmpty();
        viewModel.Selected.Should().BeNull();
    }

    [Fact]
    public async Task Declining_the_confirmation_does_nothing()
    {
        var store = new FakeGamebookStore(Entry("[Ann]: hi"));
        store.Characters.Add(Character("Ann"));
        var dialogs = new RecordingDialogService { Answer = false };
        var viewModel = Create(store, dialogs);
        await viewModel.RefreshAsync(Ct);
        var item = viewModel.Items[0];

        (await viewModel.RenameAsync(item, "Anna", Ct)).Should().BeFalse();
        (await viewModel.DeleteAsync(item, Ct)).Should().BeFalse();

        dialogs.RenameConfirmations.Should().ContainSingle();
        dialogs.DeleteConfirmations.Should().ContainSingle();
        store.Characters.Should().ContainSingle().Which.Name.Value.Should().Be("Ann");
        viewModel.ErrorMessage.Should().BeEmpty();
    }

    [Fact]
    public async Task Operations_are_ignored_while_another_is_in_progress()
    {
        var store = new FakeGamebookStore(Entry("[Ann]: hi"));
        store.Characters.Add(Character("Ann"));
        var dialogs = new RecordingDialogService { Gate = new TaskCompletionSource<bool>() };
        var viewModel = Create(store, dialogs);
        await viewModel.RefreshAsync(Ct);

        var first = viewModel.DeleteAsync(viewModel.Items[0], Ct);
        viewModel.IsBusy.Should().BeTrue();
        (await viewModel.AddAsync("Bob", Ct)).Should().BeFalse();

        dialogs.Gate.SetResult(true);
        (await first).Should().BeTrue();
        viewModel.IsBusy.Should().BeFalse();
        store.Characters.Should().BeEmpty();
    }

    private static CharactersViewModel Create(IGamebookStore store, IDialogService dialogs) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), dialogs);

    private static Character Character(string name) =>
        new(CharacterName.Create(name).Match(static value => value, static _ => throw new InvalidOperationException()), NameColor.Default);

    private static Entry Entry(string prose) =>
        new(
            new EntryId(new ActId("Act A"), new ChapterId("Chapter 1"), new SceneId("Scene East"), new EntryCode("1")),
            [new Paragraph(prose)],
            ImmutableArray<Choice>.Empty);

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

    private class ThrowingStore : DispatchProxy
    {
        private IGamebookStore inner = null!;
        private string failing = string.Empty;

        public static IGamebookStore Create(IGamebookStore inner, string failing)
        {
            var proxy = DispatchProxy.Create<IGamebookStore, ThrowingStore>();
            var store = (ThrowingStore)(object)proxy;
            store.inner = inner;
            store.failing = failing;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name == failing)
            {
                throw new InvalidOperationException("boom");
            }

            return targetMethod.Invoke(inner, args);
        }
    }
}

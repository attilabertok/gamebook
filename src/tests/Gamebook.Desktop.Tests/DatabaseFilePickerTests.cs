using System.Reflection;
using Avalonia.Platform.Storage;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests;

public sealed class DatabaseFilePickerTests
{
    public enum FolderLookup
    {
        Missing,
        Inaccessible,
    }

    [Fact]
    public async Task Opening_a_database_returns_the_selected_local_path_and_configures_the_database_file_type()
    {
        var storageProvider = TestStorageProvider.Create(
            canOpen: true,
            openFiles: [TestStorageItem.Create<IStorageFile>(new Uri("file:///C:/stories/open.db"))]);
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);
        IEnumerable<string> expectedPatterns = ["*.db"];

        var result = await picker.PickExistingDatabaseAsync(
            "Open Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeSelectedWithPath(@"C:\stories\open.db");
        storageProvider.OpenOptions!.Should().HavePatternsEquivalentTo(expectedPatterns);
        storageProvider.OpenOptions!.SuggestedStartLocation.Should().BeNull();
    }

    [Fact]
    public async Task Opening_a_database_suggests_the_directory_resolved_by_the_provider()
    {
        var directory = Path.GetFullPath("Stories #1");
        var folder = TestStorageItem.Create<IStorageFolder>(new Uri(directory));
        var storageProvider = TestStorageProvider.Create(canOpen: true);
        storageProvider.ResolveFolder = uri => Task.FromResult<IStorageFolder?>(
            Path.TrimEndingDirectorySeparator(uri.LocalPath) == directory ? folder : null);
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);

        await picker.PickExistingDatabaseAsync("Open", TestContext.Current.CancellationToken, directory);

        storageProvider.OpenOptions!.SuggestedStartLocation.Should().BeSameAs(folder);
    }

    [Theory]
    [InlineData(FolderLookup.Missing)]
    [InlineData(FolderLookup.Inaccessible)]
    public async Task Opening_a_database_uses_the_default_when_the_folder_is_missing_or_inaccessible(FolderLookup lookup)
    {
        var storageProvider = TestStorageProvider.Create(canOpen: true);
        storageProvider.ResolveFolder = _ => lookup == FolderLookup.Inaccessible
            ? Task.FromException<IStorageFolder?>(new UnauthorizedAccessException())
            : Task.FromResult<IStorageFolder?>(null);
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);

        var result = await picker.PickExistingDatabaseAsync(
            "Open",
            TestContext.Current.CancellationToken,
            Path.GetFullPath("Moved Books"));

        result.Should().BeOfType<DatabaseFilePickerResult.Cancelled>();
        storageProvider.OpenOptions!.SuggestedStartLocation.Should().BeNull();
    }

    [Fact]
    public async Task Provider_cancelling_its_folder_lookup_still_opens_the_dialog()
    {
        var data = new GamebookFixture();
        var storageProvider = TestStorageProvider.Create(canOpen: true);
        storageProvider.ResolveFolder = _ => Task.FromCanceled<IStorageFolder?>(new CancellationToken(canceled: true));
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);

        var result = await picker.PickExistingDatabaseAsync(
            data.Data.Lorem.Word(),
            TestContext.Current.CancellationToken,
            Path.Combine(Path.GetTempPath(), data.Data.Random.Guid().ToString()));

        result.Should().BeOfType<DatabaseFilePickerResult.Cancelled>();
        Assert.NotNull(storageProvider.OpenOptions);
        storageProvider.OpenOptions!.SuggestedStartLocation.Should().BeNull();
    }

    [Fact]
    public async Task Cancellation_while_resolving_the_folder_prevents_the_dialog_from_opening()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var storageProvider = TestStorageProvider.Create(canOpen: true);
        storageProvider.ResolveFolder = _ =>
        {
            cancellation.Cancel();
            return Task.FromResult<IStorageFolder?>(null);
        };
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);

        Func<Task> open = () => picker.PickExistingDatabaseAsync("Open", cancellation.Token, Path.GetFullPath("Books"));

        await open.Should().ThrowAsync<OperationCanceledException>();
        Assert.Null(storageProvider.OpenOptions);
    }

    [Fact]
    public async Task Creating_a_database_returns_the_selected_local_path_and_configures_the_database_file_type()
    {
        var storageProvider = TestStorageProvider.Create(
            canSave: true,
            saveFile: TestStorageItem.Create<IStorageFile>(new Uri("file:///C:/stories/new.db")));
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);
        IEnumerable<string> expectedPatterns = ["*.db"];

        var result = await picker.PickNewDatabaseAsync(
            "Create Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeSelectedWithPath(@"C:\stories\new.db");
        storageProvider.SaveOptions!.Should().HaveDefaultExtension("db")
            .And.HavePatternsEquivalentTo(expectedPatterns);
        storageProvider.SaveOptions!.SuggestedStartLocation.Should().BeNull();
    }

    [Fact]
    public async Task Opening_a_database_returns_cancelled_when_the_dialog_has_no_selection()
    {
        var picker = new AvaloniaDatabaseFilePicker(
            TestStorageProvider.Create(canOpen: true).Provider);

        var result = await picker.PickExistingDatabaseAsync(
            "Open Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<DatabaseFilePickerResult.Cancelled>();
    }

    [Fact]
    public async Task Creating_a_database_returns_cancelled_when_the_dialog_has_no_selection()
    {
        var picker = new AvaloniaDatabaseFilePicker(
            TestStorageProvider.Create(canSave: true).Provider);

        var result = await picker.PickNewDatabaseAsync(
            "Create Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<DatabaseFilePickerResult.Cancelled>();
    }

    [Fact]
    public async Task Opening_a_database_returns_unavailable_when_opening_is_not_supported()
    {
        var storageProvider = TestStorageProvider.Create();
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);

        var result = await picker.PickExistingDatabaseAsync(
            "Open Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<DatabaseFilePickerResult.Unavailable>();
        Assert.Null(storageProvider.OpenOptions);
    }

    [Fact]
    public async Task Creating_a_database_returns_unavailable_when_saving_is_not_supported()
    {
        var storageProvider = TestStorageProvider.Create();
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);

        var result = await picker.PickNewDatabaseAsync(
            "Create Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<DatabaseFilePickerResult.Unavailable>();
        Assert.Null(storageProvider.SaveOptions);
    }

    [Fact]
    public async Task Opening_a_database_returns_non_local_when_the_selected_file_has_no_local_path()
    {
        var picker = new AvaloniaDatabaseFilePicker(
            TestStorageProvider.Create(
                canOpen: true,
                openFiles: [TestStorageItem.Create<IStorageFile>(new Uri("https://example.test/open.db"))]).Provider);

        var result = await picker.PickExistingDatabaseAsync(
            "Open Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<DatabaseFilePickerResult.NonLocal>();
    }

    [Fact]
    public async Task Creating_a_database_returns_non_local_when_the_selected_file_has_no_local_path()
    {
        var picker = new AvaloniaDatabaseFilePicker(
            TestStorageProvider.Create(
                canSave: true,
                saveFile: TestStorageItem.Create<IStorageFile>(new Uri("https://example.test/new.db"))).Provider);

        var result = await picker.PickNewDatabaseAsync(
            "Create Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeOfType<DatabaseFilePickerResult.NonLocal>();
    }

    private class TestStorageProvider : DispatchProxy
    {
        public bool CanOpen { get; private set; }

        public bool CanSave { get; private set; }

        public IReadOnlyList<IStorageFile> OpenFiles { get; private set; } = [];

        public IStorageFile? SaveFile { get; private set; }

        public FilePickerOpenOptions? OpenOptions { get; private set; }

        public FilePickerSaveOptions? SaveOptions { get; private set; }

        public IStorageProvider Provider { get; private set; } = null!;

        public Func<Uri, Task<IStorageFolder?>> ResolveFolder { get; set; } =
            _ => throw new Xunit.Sdk.XunitException("The picker requested an unexpected folder.");

        public static TestStorageProvider Create(
            bool canOpen = false,
            bool canSave = false,
            IReadOnlyList<IStorageFile>? openFiles = null,
            IStorageFile? saveFile = null)
        {
            var provider = DispatchProxy.Create<IStorageProvider, TestStorageProvider>();
            var testProvider = (TestStorageProvider)(object)provider;
            testProvider.CanOpen = canOpen;
            testProvider.CanSave = canSave;
            testProvider.OpenFiles = openFiles ?? [];
            testProvider.SaveFile = saveFile;
            testProvider.Provider = provider;
            return testProvider;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            return targetMethod!.Name switch
            {
                "get_CanOpen" => CanOpen,
                "get_CanSave" => CanSave,
                "get_CanPickFolder" => false,
                nameof(IStorageProvider.TryGetFolderFromPathAsync) => ResolveFolder((Uri)args![0]!),
                nameof(IStorageProvider.OpenFilePickerAsync) => OpenDialog(args!),
                nameof(IStorageProvider.SaveFilePickerAsync) => SaveDialog(args!),
                _ => throw new NotSupportedException(targetMethod.Name),
            };
        }

        private Task<IReadOnlyList<IStorageFile>> OpenDialog(object?[] args)
        {
            OpenOptions = (FilePickerOpenOptions)args[0]!;
            return Task.FromResult(OpenFiles);
        }

        private Task<IStorageFile?> SaveDialog(object?[] args)
        {
            SaveOptions = (FilePickerSaveOptions)args[0]!;
            return Task.FromResult(SaveFile);
        }
    }

    private class TestStorageItem : DispatchProxy
    {
        private Uri Path { get; set; } = null!;

        public static T Create<T>(Uri path)
            where T : class, IStorageItem
        {
            var item = DispatchProxy.Create<T, TestStorageItem>();
            ((TestStorageItem)(object)item).Path = path;
            return item;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            targetMethod!.Name switch
            {
                "get_Name" => System.IO.Path.GetFileName(Path.LocalPath),
                "get_Path" => Path,
                "get_CanBookmark" => false,
                nameof(IDisposable.Dispose) => null,
                _ => throw new NotSupportedException(targetMethod.Name),
            };
    }
}

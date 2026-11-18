using System.Reflection;
using Avalonia.Platform.Storage;
using GameBook.Testing.Common;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests;

public sealed class DatabaseFilePickerTests
{
    [Fact]
    public async Task Opening_a_database_returns_the_selected_local_path_and_configures_the_database_file_type()
    {
        var storageProvider = TestStorageProvider.Create(
            canOpen: true,
            openFiles: [TestStorageFile.Create(new Uri("file:///C:/stories/open.db"))]);
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);
        IEnumerable<string> expectedPatterns = ["*.db"];

        var result = await picker.PickExistingDatabaseAsync(
            "Open Gamebook database",
            TestContext.Current.CancellationToken);

        var selected = result.Should().BeSelectedWithPath(@"C:\stories\open.db");
        storageProvider.OpenOptions!.Should().HavePatternsEquivalentTo(expectedPatterns);
    }

    [Fact]
    public async Task Creating_a_database_returns_the_selected_local_path_and_configures_the_database_file_type()
    {
        var storageProvider = TestStorageProvider.Create(
            canSave: true,
            saveFile: TestStorageFile.Create(new Uri("file:///C:/stories/new.db")));
        var picker = new AvaloniaDatabaseFilePicker(storageProvider.Provider);
        IEnumerable<string> expectedPatterns = ["*.db"];

        var result = await picker.PickNewDatabaseAsync(
            "Create Gamebook database",
            TestContext.Current.CancellationToken);

        result.Should().BeSelectedWithPath(@"C:\stories\new.db");
        storageProvider.SaveOptions!.Should().HaveDefaultExtension("db")
            .And.HavePatternsEquivalentTo(expectedPatterns);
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
        storageProvider.OpenOptions.Should().BeNull();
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
        storageProvider.SaveOptions.Should().BeNull();
    }

    [Fact]
    public async Task Opening_a_database_returns_non_local_when_the_selected_file_has_no_local_path()
    {
        var picker = new AvaloniaDatabaseFilePicker(
            TestStorageProvider.Create(
                canOpen: true,
                openFiles: [TestStorageFile.Create(new Uri("https://example.test/open.db"))]).Provider);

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
                saveFile: TestStorageFile.Create(new Uri("https://example.test/new.db"))).Provider);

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

    private class TestStorageFile : DispatchProxy
    {
        private Uri Path { get; set; } = null!;

        public static IStorageFile Create(Uri path)
        {
            var storageFile = DispatchProxy.Create<IStorageFile, TestStorageFile>();
            ((TestStorageFile)(object)storageFile).Path = path;
            return storageFile;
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

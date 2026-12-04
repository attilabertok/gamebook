using FluentAssertions;
using Gamebook.Desktop.Testing.Common.BookSelection;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;

namespace Gamebook.Desktop.Tests.Component.BookSelection;

public sealed partial class DatabaseSelectionWorkflowTests
{
    [Fact]
    public async Task File_identity_matches_a_hard_link_and_distinguishes_a_separate_copy()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBookDatabase();
        await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        File.Copy(book.CandidatePath, book.ActivePath);
        var alias = book.CandidatePath + ".link";
        WindowsFileLinks.CreateHardLink(alias, book.CandidatePath);

        GamebookDatabaseFileIdentity.FindSelectionConflict(alias, book.CandidatePath)
            .Should().BeOfType<GamebookDatabaseValidationResultBase.AlreadyOpen>();
        GamebookDatabaseFileIdentity.FindSelectionConflict(book.ActivePath, book.CandidatePath).Should().BeNull();
    }

    [Fact]
    public async Task File_identity_checks_different_case_spellings_against_the_physical_file()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "This test exercises Windows file identity.");
        using var book = new SelectedBookDatabase();
        await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        var caseAlias = Path.Combine(Path.GetDirectoryName(book.CandidatePath)!, "SELECTED.db");
        Assert.SkipUnless(File.Exists(caseAlias), "This test requires a case-insensitive test directory.");

        GamebookDatabaseFileIdentity.FindSelectionConflict(caseAlias, book.CandidatePath)
            .Should().BeOfType<GamebookDatabaseValidationResultBase.AlreadyOpen>();

        using var lockedBook = File.Open(book.CandidatePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        GamebookDatabaseFileIdentity.FindSelectionConflict(caseAlias, book.CandidatePath)
            .Should().BeOfType<GamebookDatabaseValidationResultBase.Invalid>().Which.Error
            .Should().BeOfType<GamebookDatabaseIdentityUnavailable>();
    }
}

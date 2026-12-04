using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Validation;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Component.Editor.Validation;

public sealed class EditorValidationWorkflowTests
{
    [Theory]
    [InlineData(SavedContentDecision.Cancel, false, false)]
    [InlineData(SavedContentDecision.UseSavedVersion, false, true)]
    [InlineData(SavedContentDecision.SaveAndContinue, true, true)]
    public async Task Scope_controls_whether_save_and_validation_execute(
        SavedContentDecision decision, bool expectedSave, bool expectedValidation)
    {
        var payload = new GamebookFixture().Create<int>();
        var saved = false;
        var validated = false;
        var result = await SavedContentWorkflow.RunAsync(
            DraftState.Unsaved,
            _ => Task.FromResult(decision),
            _ =>
            {
                saved = true;
                return Task.FromResult(true);
            },
            _ =>
            {
                validated = true;
                return Task.FromResult(payload);
            },
            TestContext.Current.CancellationToken);

        saved.Should().Be(expectedSave);
        validated.Should().Be(expectedValidation);
        result.Match(value => value == payload, () => false).Should().Be(expectedValidation);
    }

    [Fact]
    public async Task Failed_save_does_not_validate()
    {
        var payload = new GamebookFixture().Create<int>();
        var validated = false;
        var result = await SavedContentWorkflow.RunAsync(
            DraftState.Unsaved,
            _ => Task.FromResult(SavedContentDecision.SaveAndContinue),
            _ => Task.FromResult(false),
            _ =>
            {
                validated = true;
                return Task.FromResult(payload);
            },
            TestContext.Current.CancellationToken);
        validated.Should().BeFalse();
        result.Match(_ => false, () => true).Should().BeTrue();
    }

    [Fact]
    public void Empty_report_has_explicit_success_and_saved_content_scope()
    {
        var report = new ValidationResultsViewModel([]);
        report.Summary.Should().Be("No issues found");
        report.ScopeDescription.Should().Be("Saved content");
    }

    [Fact]
    public void Severity_filter_preserves_the_report_and_only_limits_visible_rows()
    {
        var report = new ValidationResultsViewModel([
            new ValidationIssue(ValidationSeverity.Error, "broken", "Broken choice"),
            new ValidationIssue(ValidationSeverity.Warning, "unknown", "Unknown character")]);
        report.SelectedSeverity = "Warning";
        report.FilteredResults.Should().ContainSingle().Which.Severity.Should().Be(ValidationSeverity.Warning);
        report.Results.Should().HaveCount(2);
        report.Summary.Should().Contain("1 Error").And.Contain("1 Warning");
    }
}

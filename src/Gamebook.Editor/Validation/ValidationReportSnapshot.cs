using System.Collections.Immutable;
using Gamebook.Application.Authoring.BookValidation;

namespace Gamebook.Editor.Validation;

public sealed record ValidationReportSnapshot(ImmutableArray<ValidationIssue> Issues, long ContentVersion);

using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public abstract record EditorError;

public sealed record EntryAlreadyExists : EditorError
{
    private EntryId _id;

    public EntryAlreadyExists(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get => _id;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            _id = value;
        }
    }
}

public sealed record EntryDoesNotExist : EditorError
{
    private EntryId _id;

    public EntryDoesNotExist(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get => _id;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            _id = value;
        }
    }
}

public sealed record EntryHasInboundReferences : EditorError
{
    private EntryId _id;
    private ImmutableArray<EntryReference> _references;

    public EntryHasInboundReferences(EntryId id, ImmutableArray<EntryReference> references)
    {
        Id = id;
        References = references;
    }

    public EntryId Id
    {
        get => _id;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            _id = value;
        }
    }

    public ImmutableArray<EntryReference> References
    {
        get => _references;
        init
        {
            EditorErrorGuards.ValidateReferences(value, nameof(value));
            _references = value;
        }
    }
}

public sealed record EntryIsConfiguredStart : EditorError
{
    private EntryId _id;

    public EntryIsConfiguredStart(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get => _id;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            _id = value;
        }
    }
}

public sealed record InvalidEntryDraft : EditorError
{
    private ImmutableArray<EntryValidationIssue> _issues;

    public InvalidEntryDraft(ImmutableArray<EntryValidationIssue> issues)
    {
        Issues = issues;
    }

    public ImmutableArray<EntryValidationIssue> Issues
    {
        get => _issues;
        init
        {
            EditorErrorGuards.ValidateIssues(value, nameof(value));
            _issues = value;
        }
    }
}

public sealed record StartEntrySelectionRequired : EditorError;

public sealed record EditorDatabaseFailure(string Message) : EditorError;

file static class EditorErrorGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        try
        {
            _ = entryId.Act;
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException("EntryId must not be default.", paramName, exception);
        }
    }

    public static void ValidateIssues(ImmutableArray<EntryValidationIssue> issues, string paramName)
    {
        if (issues.IsDefault)
        {
            throw new ArgumentException("Collection must not be default.", paramName);
        }

        if (issues.Any(issue => issue is null))
        {
            throw new ArgumentException("Collection must not contain null items.", paramName);
        }
    }

    public static void ValidateReferences(ImmutableArray<EntryReference> references, string paramName)
    {
        if (references.IsDefault)
        {
            throw new ArgumentException("Collection must not be default.", paramName);
        }

        if (references.Any(reference => reference is null))
        {
            throw new ArgumentException("Collection must not contain null items.", paramName);
        }
    }
}

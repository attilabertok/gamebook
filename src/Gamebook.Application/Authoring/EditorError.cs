namespace Gamebook.Application.Authoring;

public abstract record EditorError;

public sealed record EntryAlreadyExists : EditorError
{
    public EntryAlreadyExists(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }
}

public sealed record EntryDoesNotExist : EditorError
{
    public EntryDoesNotExist(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }
}

public sealed record EntryHasInboundReferences : EditorError
{
    public EntryHasInboundReferences(EntryId id, ImmutableArray<EntryReference> references)
    {
        Id = id;
        References = references;
    }

    public EntryId Id
    {
        get;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }

    public ImmutableArray<EntryReference> References
    {
        get;
        init
        {
            EditorErrorGuards.ValidateReferences(value, nameof(value));
            field = value;
        }
    }
}

public sealed record EntryIsConfiguredStart : EditorError
{
    public EntryIsConfiguredStart(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }
}

public sealed record InvalidEntryDraft : EditorError
{
    public InvalidEntryDraft(ImmutableArray<EntryValidationIssue> issues)
    {
        Issues = issues;
    }

    public ImmutableArray<EntryValidationIssue> Issues
    {
        get;
        init
        {
            EditorErrorGuards.ValidateIssues(value, nameof(value));
            field = value;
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

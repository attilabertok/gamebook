# Parameter review

This audit covers production and test declarations in the twelve projects in `Gamebook.slnx` at `9024f23` on 2026-11-27. It includes `Common/`, which the solution references outside `src/`. Source edits belong to the follow-up slices. [Task](../tasks/GBT-001.md) · [Approved design](../superpowers/specs/2026-11-26-parameter-review-design.md) · [Audit plan](../superpowers/plans/2026-11-26-parameter-review.md)

## Coverage and conventions

The [source manifest](2026-11-26-parameter-review-source-manifest.txt) contains 532 paths. Two independent enumerations produced identical sorted paths. The four EF migration designer files and the model snapshot carry generated metadata. Migration bodies remain in scope. The file selection also excludes compiler output and generated `*.g.cs` files.

```powershell
$exclude = @('-g','!**/bin/**','-g','!**/obj/**','-g','!**/*.g.cs','-g','!**/*.Designer.cs','-g','!**/GamebookDbContextModelSnapshot.cs')
rg --files src Common -g '*.cs' @exclude | ForEach-Object { $_.Replace('\','/') } | Sort-Object -CaseSensitive
```

Review signatures with four or more parameters for a cohesive concept at their callers. Look for recurring groups even in shorter signatures. Put defaulted parameters last. The cancellation convention is `CancellationToken cancellationToken = default`. A typed logger constructor parameter uses `ILogger<T>? logger = null` and a `NullLogger<T>.Instance` fallback, directly or through an existing helper. Use named choices for behavioral switches. Record framework contracts, Boolean data, logging payloads and test expectations separately so the reason for keeping a signature remains visible.

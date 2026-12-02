# Deferred Review Follow-Ups

Non-essential review findings intentionally deferred to keep current work
focused. Remove an item when it is completed.

For planned features and their status, see the [feature ledger](feature-ledger.md).

## Persistence

- Add a dynamically selected JSON gamebook persistence provider alongside
  SQLite. Resolve the provider from the opened/saved file type, implement the
  existing reader/authoring/start contracts, define a versioned JSON schema,
  and use atomic whole-file writes with validation to replace SQLite
  transactions and foreign-key guarantees.

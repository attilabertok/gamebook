# OpenTelemetry design

## Status

Approved conversational design; implementation plan follows spec review and
user review.

## Context

The reader and editor already use structured Serilog diagnostics and can send
those logs to a local Seq instance. They do not currently expose metrics or
distributed traces. Both applications are Avalonia desktop processes that must
remain independently runnable and useful offline.

GBT-005 adds OpenTelemetry for actionable timing, outcome, and failure
signals without duplicating the existing logging record or collecting book
content and filesystem data.

## Goals

- Instrument shared reader, editor, persistence, startup, and book-switch
  workflows with stable traces and metrics.
- Keep reader and editor independently runnable.
- Activate OTLP/HTTP export when a valid endpoint is configured.
- Make missing configuration a safe no-op with no network attempt.
- Correlate telemetry with existing Serilog/Seq diagnostics using Activity
  trace and span identifiers.
- Preserve offline behavior, bounded shutdown, and existing error handling.
- Enforce an allow-listed, privacy-safe telemetry schema.
- Document configuration, collector setup, inspection, troubleshooting, and
  privacy guarantees.

## Non-goals

- Replacing Serilog or Seq.
- Exporting every log event as an OTEL span.
- Instrumenting every UI click, paragraph, choice, character, or book
  content value.
- Capturing book content, character names, database paths, user paths, raw
  exception messages, or arbitrary exception/data objects.
- Making a collector or Aspire host a runtime dependency.
- Changing domain behavior or expected error results.

## Architecture

### Shared telemetry contract

Define the shared contract and instrumentation helpers under
`Gamebook.Application`, outside `Gamebook.Domain`. Use the platform
`System.Diagnostics.ActivitySource` and `System.Diagnostics.Metrics` APIs for
the shared names, instruments, tags, and operation helpers. The Domain layer
does not depend on telemetry.

Use stable names for one shared source and meter, with a version supplied by
the application composition root. Keep operation names and tag keys
centralized so reader and editor cannot silently diverge.

### Application composition

Configure OpenTelemetry independently in `Gamebook.Desktop` and
`Gamebook.Editor` during their existing composition startup. Register the
shared ActivitySource and Meter, and add OTLP/HTTP export only when the
configured endpoint is valid. With no endpoint, leave the provider absent or
otherwise no-op so application startup performs no network operation.

The applications remain independently runnable. The shared contract gives
both processes the same semantic names; app-specific startup and cleanup
spans stay in their respective composition roots.

### Package ownership

Centralize all OpenTelemetry package versions in
`Directory.Packages.props`. Reference the hosting/configuration and OTLP
exporter packages only from `Gamebook.Desktop` and `Gamebook.Editor`.
`Gamebook.Domain`, `Gamebook.Application`, and `Gamebook.Infrastructure` must
remain free of exporter dependencies; the shared contract uses the platform
diagnostics APIs already available to the application layer.

## Configuration and exporter

Use the documented environment setting:

```text
GAMEBOOK_OTEL_ENDPOINT
```

A non-empty, valid endpoint enables OTLP over HTTP/protobuf. A missing or
blank setting disables export and makes no network attempt. Invalid endpoint
configuration is written to existing Serilog diagnostics and disables export
without preventing startup.

Accept only absolute `http` and `https` URIs. Reject other schemes, missing
hosts, and malformed values. Normalize the configured endpoint once during
composition; do not attach user paths or credentials to telemetry.

Use a 5-second batch delay, a maximum export batch of 128, a 512-item queue,
a 2-second export timeout, and a 3-second shutdown flush timeout. Do not add
application-level retries; a failed bounded export attempt is logged and
dropped so offline use cannot stall workflows. Exporter failures are isolated
from reader/editor operations and must not throw into Domain or Application
code.

## Privacy and tags

Only allow-listed low-cardinality metadata may be emitted:

- application name and version;
- OS and runtime version;
- operation name;
- duration and result category;
- sanitized exception type;
- anonymized process/session identifier;
- Activity trace and span identifiers for correlation.

Never attach book content, character names, database paths, user paths, raw
exception messages, arbitrary exception objects, or unbounded user input.
Operation names and result categories are fixed code values, not user text.

## Instrumentation

Instrument these boundaries:

- application startup and cleanup;
- book preparation, open, and switch;
- database schema upgrade;
- reader dispatch and effect execution;
- editor validation and save;
- persistence operations where duration or failure is actionable.

Use spans for operation boundaries. Add low-cardinality counters for operation
attempts and failures and histograms for operation duration. Use result
categories `success`, `cancelled`, `expected-failure`, and `failure`.

Do not create spans for every UI click, paragraph, choice, character, or
individual rendered text item.

## Logging integration

Keep Serilog/Seq as the existing structured diagnostic record. Enrich
existing events in `ApplicationLogPolicy` with `TraceId` and `SpanId` from
`Activity.Current` through a Serilog `ILogEventEnricher` (or equivalent
existing policy hook). The enricher is a no-op when no Activity is current.
Do not register an OpenTelemetry log exporter or duplicate every log event as
an OTEL span.
Do not duplicate every log event as an OTEL span. Telemetry helpers may record
operation outcomes and timing, while existing logging retains detailed
diagnostic context subject to its current privacy policy.

## Error handling

Telemetry setup and exporter failures are observable through Serilog but are
not allowed to change reader/editor results. Expected Domain/Application
failures retain their existing `Result`/`Option` paths; instrumentation records
their fixed result category without serializing content.

If a collector is unavailable, export attempts may fail and be logged at the
existing appropriate level, but the application continues operating offline.
Shutdown and flush are bounded and best-effort.

## Testing and acceptance

### Unit tests

Test endpoint parsing and no-op behavior, allow-listed tags, result
classification, stable source/meter/instrument names, and prohibition of
forbidden content/path values.

### Composition tests

Use `Gamebook.Application.Tests` for shared contracts and instrumentation
helpers. Use `Gamebook.Desktop.Tests` for reader composition and add the
smallest editor composition test project/fixture needed to exercise
`Gamebook.Editor` startup without a collector. Verify both Desktop and Editor:

- start without an endpoint and without a collector;
- configure OTLP/HTTP only for a valid endpoint;
- report invalid endpoint configuration without failing startup;
- survive exporter failure;
- shut down within bounded time.

Use an in-memory listener for no-endpoint, privacy, metric, span, and
correlation assertions. Use a disposable local HTTP collector stub in the
application/desktop test harness to verify a successful OTLP request and a
failing/unavailable endpoint without requiring an external service.

### Instrumentation tests

Use in-memory listeners/exporters to verify spans and metrics for core
workflows, result categories, durations, and Activity/log correlation. Exercise
reader, editor preview/playtest-related application paths, persistence, and
book switching without asserting user content into telemetry.

### Documentation

Create `docs/opentelemetry.md` and link it from `README.md`. Document the
`GAMEBOOK_OTEL_ENDPOINT` setting, accepted URI schemes, the OTLP/HTTP collector
configuration, how to inspect traces and metrics, the no-endpoint/offline
behavior, bounded timeout/failure handling, troubleshooting invalid endpoints
and unavailable collectors, the allow-listed metadata, and the fact that logs
remain in Serilog/Seq while OTEL is for metrics/traces.

Acceptance requires independent reader/editor startup without a collector,
successful export to a configured test collector, bounded shutdown, stable
cross-app names, and no telemetry containing book content or filesystem paths.

## Alternatives considered

### Independent per-app telemetry setup

This keeps ownership local but risks divergent source names, tags, privacy
rules, and instrumentation. It also duplicates test and configuration logic.

### Derive telemetry from logging

This avoids OTEL packages but cannot provide proper spans, metrics instruments,
collector interoperability, or reliable duration boundaries.

### Chosen: shared contract with per-app composition

The shared contract gives both applications consistent semantics and privacy
rules while preserving independent startup, endpoint configuration, and
offline behavior.

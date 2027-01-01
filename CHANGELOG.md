# Change Log

All notable changes to the XSLT Debugger extension will be documented in this file.

## [1.3.0] - 2027-01-01

### Fixed

- **Relative `xsl:include` and `xsl:import`**: Both engines now resolve relative paths from the stylesheet's folder. Before, they looked in the adapter's working directory and the stylesheet failed to compile.

### Added

- **`output` launch setting**: Choose where the transform result is written, including the file extension (e.g. `.html`). The CLI's `--launch-config` mode reads it too; `--output` takes precedence.
- **Output extension follows `xsl:output`**: Without `output`, stylesheets with `method="html"` or `"xhtml"` now write `out/<stylesheet>.out.html`, `"text"` writes `.out.txt` and `"json"` writes `.out.json`. These were always `.out.xml` before; everything else still is.

## [1.2.0] - 2026-04-21

### Fixed

- **XSLT 3.0 debug compile error**: Saxon instrumentation no longer inserts `xsl:message` elements between `xsl:param` declarations. Messages for template/function params are now inserted after the last param in the parent, fixing "xsl:param must not be preceded by other instructions" on stylesheets with multi-param templates (e.g. named templates with address params).
- **Saxon instrumented XSLT saved on trace**: SaxonEngine now saves the instrumented stylesheet to `out/<name>.instrumented.xslt` when log level is `trace`, matching the compiled engine behaviour.

### Added

- **Generalized XSLT 3.0 test fixture**: Added `prospect2dossier.xslt` and `prospect-company.xml` — a realistic XSLT 3.0 stylesheet mapping a CRM prospect to a dossier format, with sanitized sample data. Exercises named templates, functions, `for-each-group`, and multi-param instrumentation.

## [1.1.0] - 2026-03-26

### Added

- **LLM skill execution via PostToolUse hook**: The HTTP Transform Bridge enables AI coding assistants (Claude Code, etc.) to automatically trigger XSLT transforms after every stylesheet edit via a `PostToolUse` hook. The full transform output and trace logs are returned synchronously to the LLM, creating a tight feedback loop — edit → run → fix → repeat without human intervention.

## [1.0.3] - 2026-03-26

### Added

- **HTTP Transform Bridge**: Localhost HTTP server starts automatically on extension activation. External tools (Claude Code hooks, scripts) can trigger XSLT transforms via `POST http://127.0.0.1:$(cat ~/.xslt-debugger-port)/run-transform` with a JSON body `{ "stylesheet": "...", "xml": "..." }`. The full transform output and trace logs are returned synchronously in the response body.
- **Auto engine detection**: When no `engine` field is provided, the extension inspects the stylesheet — selects `compiled` if inline C# is detected (`urn:schemas-microsoft-com:xslt` namespace + `language="C#"`), `saxonnet` otherwise.
- **Claude Code hook**: `PostToolUse` hook in `.claude/settings.json` automatically triggers a transform after every `.xslt`/`.xsl` edit, feeding results back to Claude for auto-fix loops.
- **`onStartupFinished` activation event**: Extension now activates on VS Code startup so the HTTP server is always ready.

### Fixed

- HTTP endpoint returns HTTP 500 (not 200) when the transform process exits with a non-zero code.
- E2E test fixed: correct fixture paths (`TestData/Integration/`) and engine value (`compiled`), output asserted from generated file instead of DAP custom event.
- E2E test paths now resolved from `__dirname` instead of `workspaceFolder` to avoid relative-path failures in the test runner.
- HTTP Bridge test suite now sets a 30s timeout to handle dotnet cold-start latency and eliminate flaky 2s default timeout failures.

## [1.0.2] - 2025

### Added

- **XSLT 2.0/3.0 Function Parameter Debugging**: Added `SaxonInstrumentation.cs` helper to instrument `xsl:function` elements with parameter logging.
- Function parameters are now logged during execution with format: `[function functionName] param1=value1, param2=value2, ...`.
- For-each loop instrumentation now works correctly with both Saxon and Compiled engines.

### Changed

- Simplified function instrumentation to only log parameters (removed verbose return statement logging).
- Unified instrumentation approach for XSLT 1.0 across both Saxon and Compiled engines using shared `Xslt1Instrumentation` helper.

### Improved

- Cleaner debug output with reduced verbosity for function calls.

## [1.0.1] - 2025

### Added

- **New Extension Icon**: Professional icon featuring Logic Apps and .NET branding with XSLT (`< XSL >`) brackets and debug bug symbol.

## [1.0.0] - 2025

### Added
- Shared XSLT 1.0 instrumentation helper used by both engines so Saxon can now debug XSLT 1.0 stylesheets that do not rely on `msxsl:script`.
- Version-aware Saxon pipeline that switches to the 1.0-safe probes while retaining the existing XSLT 2.0/3.0 instrumentation.
- Integration coverage for the new Saxon 1.0 path (`SaxonEngine_ShouldCaptureVariables_WhenRunningXslt1Stylesheet`) and console smoke tests for both engines.
- **New `BaseXsltEngine` abstract class** consolidating shared debugging infrastructure (breakpoint management, step mode handling, pause/continue mechanisms).

### Changed

- Reorganised integration samples under `TestData/Integration/xslt/compiled/` and `TestData/Integration/xslt/saxon/` to mirror the engine split.
- XsltCompiledEngine now delegates all 1.0 probe insertion to the shared helper, keeping instrumentation logic in one place.
- Bumped the extension version to `1.0.0` and updated packaging docs to reference the new VSIX build numbers.
- `.gitignore` / `.vscodeignore` now filter generated `out/` folders and `*.out.xml` artifacts across the tree.
- **Refactored engine architecture**: Both `XsltCompiledEngine` and `SaxonEngine` now inherit from `BaseXsltEngine`, eliminating ~150 lines of duplicate code.
- **Removed duplicate methods**: `NormalizePath`, `SetBreakpoints`, and `IsBreakpointHit` now implemented once in base class.
- **Consolidated shared fields**: Synchronization, breakpoint storage, step mode tracking, and call depth management now in base class.
- Made `StepMode` enum public for proper accessibility across engine hierarchy.

### Fixed

- Ensured Saxon 1.0 runs produce the same breakpoint and variable capture behaviour as the compiled engine by reusing the same probe shapes.

### Improved

- Enhanced maintainability by centralizing common debugging logic - changes now made in one location instead of two.
- Added defensive programming documentation for instrumentation safety checks in `Xslt1Instrumentation.cs`.
- Improved code consistency between engines through shared base implementation.
- All 127 tests pass after refactoring, confirming no regression in functionality.

## [0.6.0] - 2025

### Added

- Paired `template-entry`/`template-exit` instrumentation in both engines so call depth is tracked reliably.
- Interactive console `StepIntoTest` highlights template markers while stepping through call-template scenarios.
- Dedicated `StepIntoTests` suite covering step-into, step-over, and step-out flows for compiled and Saxon engines (115 tests total).

### Changed

- Step mode controller records the originating stop location to decide when `Step Over` and `Step Out` should halt.
- Saxon instrumentation always emits probes for `xsl:call-template`, even when sibling probes exist, ensuring the line after the call is reachable.
- Documentation references the 0.6.0 VSIX packages and explains the new stepping behaviour.

### Fixed

- `Step Over` no longer runs the Saxon engine to completion after an `xsl:call-template`; execution now pauses on the next statement.
- `Step Out` consistently returns to the caller template thanks to call-depth unwinding and exit probes.

## [0.0.3] - 2025

### Fixed

- Replaced Saxon-HE 10.9.0 with SaxonHE10Net31Api 10.9.15 (community IKVM build)
- Resolved MissingMethodException errors on .NET 8+ by using modern IKVM-compiled Saxon
- Saxon .NET engine now works on all platforms (Windows, macOS, Linux) without Java

### Changed

- Upgraded project to target .NET 8.0 for better compatibility with modern packages
- Removed Saxon Java engine as .NET Saxon works cross-platform
- Engine options now limited to `"compiled"` (XSLT 1.0) and `"saxonnet"` (XSLT 2.0/3.0)

### Improved

- XSLT 2.0/3.0 support now works reliably cross-platform using pure .NET approach
- Uses similar approach as Azure Logic Apps Data Mapper but with SaxonHE10Net31Api
- Documented architecture and function-debugging workflow (README + docs/function-debugging-guidelines.md)
- Enhanced Saxon instrumentation: `dbg:probe="1"` tagging, safe loop messaging, and accumulator guardrails
- Added advanced Saxon integration tests (XSLT 2.0/3.0 samples) to regression suite
- Packaging scripts (`package-*.sh`) now execute unit tests automatically before producing VSIX bundles

### Credits

- Uses Martin Honnen's community IKVM builds under Mozilla Public License 2.0

## [0.0.1] - 2025

### Fixed

- Fixed inline C# compilation when containing `using` statements that conflicted with generated prelude
- XSLT stylesheets with inline C# code can now safely include standard namespaces

### Changed

- Modified `CompileAndCreateExtensionObject` method to dynamically build prelude
- Checks for existing `using` statements in user code and avoids duplicates

### Added

- Initial release with XSLT debugging support
- Breakpoint support for XSLT files
- Variable inspection for XSLT context and variables
- XPath evaluation in current context
- Inline C# scripting support via `msxsl:script`
- Multiple engine support (compiled XSLT 1.0 and Saxon .NET for XSLT 2.0/3.0)
- Configurable log levels: none, log, trace, traceall
- Stop on entry option
- Debug/non-debug execution modes

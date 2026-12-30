<!-- markdownlint-disable MD013 -->

# Problems panel source positions

## Requirements

The user approved [#225](https://github.com/fuzzzerd/SharpFM/issues/225) alignment and requested full execution. Users need to locate structural and semantic diagnostics in the selected clip. Keep severity ordering, existing validation triggers and formatting. Exclude live validation, quick fixes, persistence, structured editor navigation and special compact XML handling.

## Architecture

`SharpFM.Model.Parsing.ClipParseDiagnostic` carries optional one-based Line and Column properties. `ClipParseLocationResolver` shares source traversal for positions and fallback snippets. Resolve against stored XML with line information. `SharpFM.ViewModels.ProblemRow` labels positions. `ProblemsPanelViewModel` selects source context from `XmlSourceSnippet` or resolves a general problem by path. `SharpFM.MainWindow` owns resizing and fallback editor navigation.

## Decisions

- D1 accepted: use `Clip.Xml`, not clipboard input, so positions match the editor. Never guess missing coordinates.
- D2 accepted: show three lines on either side without reformatting. Keep general problems in the same list rather than a separate view.
- D3 accepted: guard navigation against stale text rather than adding validation triggers.

## Milestones

### Workflow

`docs/plans/225-problems-panel.md` contains requirements, architecture, decisions and progress. Scenarios: `docs/plans/acceptance/225-problems-panel.feature`. Base: master e69c5fc. Full-autonomous, one PR authorized. No blockers. User deferred all manual smoke checks to PR review. Run `dotnet test tests/SharpFM.Tests` for each increment. Aggregate review against master e69c5fc covers all three increments, including the navigation changes in the working tree. No blocking findings. Next: open the PR for human smoke checks. Design checks cover contracts, domain language, invariants, authoritative state, simplicity, root cause, comments and guards.

- M1 done, no dependencies: @m1. `ClipTests` verifies both diagnostic lists and unknown paths. `dotnet test tests/SharpFM.Tests --no-restore`: 2285 passed. Design checks passed: the clip resolves both lists against one line-aware tree only for reports with problems, since strategies return models rather than trees.
- M2 done after M1: @m2. `ProblemsPanelViewModelTests` and `XmlSourceSnippetTests` cover labels, fallback, edits and boundaries. `dotnet test tests/SharpFM.Tests --no-restore`: 2290 passed. Design checks passed: rows derive labels from coordinates and the view owns layout. Resize smoke pending on PR.
- M3 done after M2: @m3. `FallbackXmlEditorTests` covers stale text and invalid coordinates. `dotnet test SharpFM.sln --no-restore`: 2296 app tests and 106 plugin tests passed. Design checks passed: the editor validates positions against its live document and the window owns caret movement. `git diff --check` passed. Plan lint passes. README lint reports formatting violations. Manual navigation smoke pending on PR.

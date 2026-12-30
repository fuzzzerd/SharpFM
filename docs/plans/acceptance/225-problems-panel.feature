@225-problems-panel
Feature: Inspect parse problems
  D1, D2 and D3 define source identity, context and navigation.

  @m1
  Scenario: Locate diagnostics
    Given structural and semantic problems in stored XML
    When the report is read
    Then identifiable elements and attributes have one-based coordinates and unknown locations have none

  @m2
  Scenario: Inspect a problem
    When I select a problem in severity order
    Then I see its position and up to three lines on each side within the document
    And a general problem instead shows Clip and any available XPath context

  @m3
  Scenario: Avoid stale navigation
    When the editor text differs from the diagnostic source
    Then selecting the diagnostic does not move the caret

  @m2 @m3 @smoke
  Scenario: Inspect problems in the desktop application
    When I toggle and resize Problems and select rows across Script, Table and XML clips
    Then the details follow the selection and only located problems in the matching XML editor scroll and move the caret

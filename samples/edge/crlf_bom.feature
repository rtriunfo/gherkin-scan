Feature: Line endings

  Scenario: Windows file
    Given a file saved on Windows
    When it is scanned
    Then it has no violations

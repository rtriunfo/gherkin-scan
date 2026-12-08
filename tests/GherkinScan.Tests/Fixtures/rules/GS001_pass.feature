Feature: GS001 pass

  Background:
    Then the audit log is empty

  Scenario: Outcome in the scenario
    Given a basket with one item
    When the basket is checked out
    Then an order is created

  Scenario: Outcome only in the Background still counts
    Given a basket with one item
    When the basket is checked out

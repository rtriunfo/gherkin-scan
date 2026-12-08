Feature: GS007 fail

  Scenario: Works
    Given a basket with one item
    When the basket is checked out
    Then checkout works

  Scenario: Phrase across And after Then
    Given a basket with one item
    When the basket is checked out
    Then an order is created
    And everything is AS   EXPECTED

  Scenario: Successfully and correctly in one step count once
    Given a basket with one item
    When the basket is checked out
    Then the order is successfully and correctly saved

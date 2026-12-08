Feature: GS004 pass

  Scenario: Given When Then in order
    Given a basket with one item
    When the basket is checked out
    Then an order is created
    And a confirmation email is sent

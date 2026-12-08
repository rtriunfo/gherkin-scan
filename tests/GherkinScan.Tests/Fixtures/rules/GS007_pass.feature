Feature: GS007 pass

  Scenario: Vague words outside Then are fine
    Given the checkout works offline
    When the basket is checked out successfully
    Then an order with 1 item is created

  Scenario: Whole words only
    Given a basket with one item
    When the basket is checked out
    Then the order appears in the artworks gallery and the network is unexpectedly fine

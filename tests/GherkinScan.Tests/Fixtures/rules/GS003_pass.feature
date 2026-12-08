Feature: GS003 pass

  Scenario: One action with extra context
    Given a basket with one item
    And a valid coupon
    When the basket is checked out
    Then an order is created
    And the coupon is marked as used

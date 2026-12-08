Feature: GS003 fail

  Scenario: Two actions joined by And
    Given a basket with one item
    When a second item is added
    And the basket is checked out
    Then an order with two items is created

  Scenario: Second action written as When
    Given a basket with one item
    When a coupon is applied
    Then a discount is shown
    When the basket is checked out
    Then the order is discounted

  Scenario: Three actions are one violation
    Given a basket
    When an item is added
    But a coupon is rejected
    * the basket is checked out
    Then an order is created

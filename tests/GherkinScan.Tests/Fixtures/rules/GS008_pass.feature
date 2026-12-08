Feature: GS008 pass

  Background:
    Given a logged-in customer

  Scenario: Shared background is not compared
    Given a basket with 3 items
    When the basket is checked out
    Then an order is created

  Scenario: Different behaviour
    Given an empty basket
    When the basket is checked out
    Then checkout is refused

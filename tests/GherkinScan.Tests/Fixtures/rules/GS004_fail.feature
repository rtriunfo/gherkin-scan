Feature: GS004 fail

  Scenario: Context after the outcome
    Given a basket with one item
    When the basket is checked out
    Then an order is created
    Given a second basket

  Scenario: Action after an outcome continued by But
    Given a basket with one item
    When the basket is checked out
    Then an order is created
    But the email is not sent
    When the order is cancelled

  Scenario: Star after Then inherits Then, so it is not a violation
    Given a basket with one item
    When the basket is checked out
    Then an order is created
    * the email is sent

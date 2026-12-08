Feature: GS006 fail

  Scenario: Clicking a button
    Given a basket with one item
    When the customer clicks the Checkout button
    Then an order is created

  Scenario: CSS selector in quotes
    Given a basket with one item
    When the customer submits "#checkout-form"
    Then an order is created

  Scenario: XPath in quotes
    Given a basket with one item
    When the customer submits "//form[@id='checkout']"
    Then an order is created

  Scenario: UI word in a table cell
    Given a basket with these controls:
      | control  |
      | dropdown |
    When the basket is checked out
    Then an order is created

  Scenario: UI word in a doc string
    Given a basket with one item
    When the customer follows these instructions:
      """
      Press the big green button
      """
    Then an order is created

  Scenario: Case-insensitive, first offending step wins
    Given the customer CLICKED nothing yet
    When the customer clicking stops
    Then an order is created

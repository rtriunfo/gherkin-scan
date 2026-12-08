Feature: GS006 pass

  Scenario: Business language only
    Given a basket with one item
    When the basket is checked out
    Then an order is created

  Scenario: Whole words only
    Given a clickstream report and a buttonhole stitch
    When the report version ".5" is loaded
    Then the total is "12.50"

  Scenario: UI words in the title are not checked, like this button
    Given a basket with one item
    When the basket is checked out
    Then an order is created

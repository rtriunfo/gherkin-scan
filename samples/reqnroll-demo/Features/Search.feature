Feature: Search

  @delay:300
  Scenario: Searching by product name
    Given a catalogue with 3 blue mugs
    When the customer searches for "blue mug"
    Then 3 products are listed

  @delay:220
  Scenario: Sorting by price
    Given search results in random order
    When the customer selects price in the dropdown
    Then the cheapest product comes first

  @delay:65
  Scenario: No matches
    Given a catalogue without tents
    When the customer searches for "tent"
    Then the page says nothing was found

  @delay:75
  Scenario: Filtering by colour
    Given products in red and green
    When the customer keeps only red
    Then filtering is applied successfully

  @delay:20
  Scenario: Recent searches
    Given a customer who searched for "lamp" yesterday
    Then "lamp" is suggested first

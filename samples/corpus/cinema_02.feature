Feature: Seat booking 2

  Scenario: Booking a free seat
    Given seat F7 is free for the evening showing this week
    When Sam books seat F7 this week
    Then seat F7 is held in the name of Sam this week

  Scenario: Seat already taken
    Given seat A1 has been sold to another customer this week
    When Sam tries to book seat A1 this week
    Then Sam is told that seat A1 is unavailable this week

  Scenario: Child ticket for restricted film
    Given the film is rated 15 this week
    When a child ticket is requested this week
    Then the sale is declined on age grounds this week

  Scenario: Cancelling before the showing
    Given Sam holds a ticket for tomorrow this week
    When Sam cancels the ticket this week
    And the staff member approves the cancelling before the showing request
    Then the full price is refunded to Sam this week

Feature: Seat booking 3

  Scenario: Booking a free seat
    Given seat F7 is free for the evening showing
    When Sam books seat F7
    Then seat F7 is held in the name of Sam

  Scenario: Seat already taken
    Given seat A1 has been sold to another customer
    When Sam tries to book seat A1
    Then Sam is told that seat A1 is unavailable

  Scenario: Child ticket for restricted film
    Given the film is rated 15
    When a child ticket is requested
    Then the sale is declined on age grounds

  Scenario: Cancelling before the showing
    Given Sam holds a ticket for tomorrow
    When Sam cancels the ticket
    Then the full price is refunded to Sam

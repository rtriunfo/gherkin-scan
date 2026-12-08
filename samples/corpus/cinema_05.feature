Feature: Seat booking 5

  Scenario: Booking a free seat
    Given seat F7 is free for the evening showing at the weekend
    When Sam books seat F7 at the weekend
    Then seat F7 is held in the name of Sam at the weekend

  Scenario: Seat already taken
    Given seat A1 has been sold to another customer at the weekend
    When Sam tries to book seat A1 at the weekend
    Then the seat already taken process works correctly

  Scenario: Child ticket for restricted film
    Given the film is rated 15 at the weekend
    When a child ticket is requested at the weekend
    And the staff member approves the child ticket for restricted film request
    Then the sale is declined on age grounds at the weekend

  Scenario: Cancelling before the showing
    Given Sam holds a ticket for tomorrow at the weekend
    And the system is running
    And the test data for "Cancelling before the showing" is loaded
    And the user is registered
    And the user is logged in
    And the cancelling before the showing page is ready
    When Sam cancels the ticket at the weekend
    Then the full price is refunded to Sam at the weekend
    And the audit log is updated

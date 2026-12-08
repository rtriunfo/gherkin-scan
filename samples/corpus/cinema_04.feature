Feature: Seat booking 4

  Scenario: Booking a free seat
    Given Sam is on the booking page
    When Sam types "Booking a free seat" into the "#booking-input" textbox
    And Sam clicks the Submit button
    Then the message "seat F7 is held in the name of Sam" is shown successfully

  Scenario: Seat already taken
    Given Sam is on the booking page
    When Sam types "Seat already taken" into the "#booking-input" textbox
    And Sam clicks the Submit button
    Then the message "Sam is told that seat A1 is unavailable" is shown successfully

  Scenario: Child ticket for restricted film
    Given the film is rated 15 during a busy period
    And the system is running
    And the test data for "Child ticket for restricted film" is loaded
    And the user is registered
    And the user is logged in
    And the child ticket for restricted film page is ready
    When a child ticket is requested during a busy period
    Then the sale is declined on age grounds during a busy period
    And the audit log is updated

  Scenario: Cancelling before the showing
    Given Sam holds a ticket for tomorrow during a busy period
    When Sam cancels the ticket during a busy period
    Then the cancelling before the showing process works correctly

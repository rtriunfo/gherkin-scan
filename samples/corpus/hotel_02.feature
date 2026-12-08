Feature: Room reservations 2

  Scenario: Reserving a double room
    Given a double room is free on 3 May at the weekend
    When Mina reserves it for one night at the weekend
    Then a confirmed reservation is issued to Mina at the weekend

  Scenario: No rooms left
    Given the hotel is fully booked on 4 May at the weekend
    When Mina searches for that date at the weekend
    Then the no rooms left process works correctly

  Scenario: Early check out
    Given Mina has paid for 3 nights at the weekend
    When Mina leaves after 2 nights at the weekend
    And the staff member approves the early check out request
    Then one night is credited back at the weekend

  Scenario: Cancelling inside 24 hours
    Given arrival is 12 hours away at the weekend
    And the system is running
    And the test data for "Cancelling inside 24 hours" is loaded
    And the user is registered
    And the user is logged in
    And the cancelling inside 24 hours page is ready
    When Mina cancels the reservation at the weekend
    Then the first night is charged at the weekend
    And the audit log is updated

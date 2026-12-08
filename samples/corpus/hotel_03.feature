Feature: Room reservations 3

  Scenario: Reserving a double room
    Given Mina is on the reservations page
    When Mina types "Reserving a double room" into the "#reservations-input" textbox
    And Mina clicks the Submit button
    Then the message "a confirmed reservation is issued to Mina" is shown successfully

  Scenario: No rooms left
    Given Mina is on the reservations page
    When Mina types "No rooms left" into the "#reservations-input" textbox
    And Mina clicks the Submit button
    Then the message "no rooms are offered for 4 May" is shown successfully

  Scenario: Early check out
    Given Mina has paid for 3 nights during a busy period
    And the system is running
    And the test data for "Early check out" is loaded
    And the user is registered
    And the user is logged in
    And the early check out page is ready
    When Mina leaves after 2 nights during a busy period
    Then one night is credited back during a busy period
    And the audit log is updated

  Scenario: Cancelling inside 24 hours
    Given arrival is 12 hours away during a busy period
    When Mina cancels the reservation during a busy period
    Then the cancelling inside 24 hours process works correctly

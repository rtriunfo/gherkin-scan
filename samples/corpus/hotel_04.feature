Feature: Room reservations 4

  Scenario: Reserving a double room
    Given Mina opens the reservations screen
    When Mina clicks the "Reserving a double room" dropdown
    Then the reservations screen works
    When Mina clicks the OK button
    Then it is successfully done
    Given a confirmed reservation is issued to Mina

  Scenario: No rooms left
    Given the hotel is fully booked on 4 May for a returning customer
    When Mina searches for that date for a returning customer

  Scenario: Early check out
    Given Mina has paid for 3 nights for a returning customer
    Then it works as expected for early check out

  Scenario: Cancelling inside 24 hours
    Given Mina is on the reservations page
    When Mina types "Cancelling inside 24 hours" into the "#reservations-input" textbox
    And Mina clicks the Submit button
    Then the message "the first night is charged" is shown successfully

  Scenario: Cancelling inside 24 hours again
    Given Mina is on the reservations page
    When Mina types "Cancelling inside 24 hours" into the "#reservations-input" textbox
    And Mina clicks the Submit button
    Then the message "the first night is charged" is shown successfully

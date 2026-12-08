Feature: Seat booking 1

  Scenario: Booking a free seat
    Given Sam opens the booking screen
    When Sam clicks the "Booking a free seat" dropdown
    Then the booking screen works
    When Sam clicks the OK button
    Then it is successfully done
    Given seat F7 is held in the name of Sam

  Scenario: Seat already taken
    Given seat A1 has been sold to another customer for a returning customer
    When Sam tries to book seat A1 for a returning customer

  Scenario: Child ticket for restricted film
    Given the film is rated 15 for a returning customer
    Then it works as expected for child ticket for restricted film

  Scenario: Cancelling before the showing
    Given Sam is on the booking page
    When Sam types "Cancelling before the showing" into the "#booking-input" textbox
    And Sam clicks the Submit button
    Then the message "the full price is refunded to Sam" is shown successfully

  Scenario: Cancelling before the showing again
    Given Sam is on the booking page
    When Sam types "Cancelling before the showing" into the "#booking-input" textbox
    And Sam clicks the Submit button
    Then the message "the full price is refunded to Sam" is shown successfully

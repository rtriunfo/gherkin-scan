Feature: Class membership 2

  Scenario: Joining a class with space
    Given Jo opens the classes screen
    When Jo clicks the "Joining a class with space" dropdown
    Then the classes screen works
    When Jo clicks the OK button
    Then it is successfully done
    Given Jo appears on the class register

  Scenario: Joining a full class
    Given the yoga class is full for a returning customer
    When Jo books the yoga class for a returning customer

  Scenario: Late cancellation
    Given the class starts in 30 minutes for a returning customer
    Then it works as expected for late cancellation

  Scenario: Frozen membership
    Given Jo is on the classes page
    When Jo types "Frozen membership" into the "#classes-input" textbox
    And Jo clicks the Submit button
    Then the message "the booking is blocked until the freeze ends" is shown successfully

  Scenario: Frozen membership again
    Given Jo is on the classes page
    When Jo types "Frozen membership" into the "#classes-input" textbox
    And Jo clicks the Submit button
    Then the message "the booking is blocked until the freeze ends" is shown successfully

Feature: Class membership 1

  Scenario: Joining a class with space
    Given Jo is on the classes page
    When Jo types "Joining a class with space" into the "#classes-input" textbox
    And Jo clicks the Submit button
    Then the message "Jo appears on the class register" is shown successfully

  Scenario: Joining a full class
    Given Jo is on the classes page
    When Jo types "Joining a full class" into the "#classes-input" textbox
    And Jo clicks the Submit button
    Then the message "Jo is added to the waiting list" is shown successfully

  Scenario: Late cancellation
    Given the class starts in 30 minutes during a busy period
    And the system is running
    And the test data for "Late cancellation" is loaded
    And the user is registered
    And the user is logged in
    And the late cancellation page is ready
    When Jo cancels the booking during a busy period
    Then Jo loses one class credit during a busy period
    And the audit log is updated

  Scenario: Frozen membership
    Given the membership of Jo is frozen during a busy period
    When Jo books any class during a busy period
    Then the frozen membership process works correctly

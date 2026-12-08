Feature: Class membership 5

  Scenario: Joining a class with space
    Given the spin class has 2 places left at the weekend
    When Jo books the spin class at the weekend
    Then Jo appears on the class register at the weekend

  Scenario: Joining a full class
    Given the yoga class is full at the weekend
    When Jo books the yoga class at the weekend
    Then the joining a full class process works correctly

  Scenario: Late cancellation
    Given the class starts in 30 minutes at the weekend
    When Jo cancels the booking at the weekend
    And the staff member approves the late cancellation request
    Then Jo loses one class credit at the weekend

  Scenario: Frozen membership
    Given the membership of Jo is frozen at the weekend
    And the system is running
    And the test data for "Frozen membership" is loaded
    And the user is registered
    And the user is logged in
    And the frozen membership page is ready
    When Jo books any class at the weekend
    Then the booking is blocked until the freeze ends at the weekend
    And the audit log is updated

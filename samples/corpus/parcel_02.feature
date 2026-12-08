Feature: Parcel delivery 2

  Scenario: Delivering to a neighbour
    Given Alex is on the tracking page
    When Alex types "Delivering to a neighbour" into the "#tracking-input" textbox
    And Alex clicks the Submit button
    Then the message "the parcel is left with the neighbour" is shown successfully

  Scenario: Redirecting before dispatch
    Given Alex is on the tracking page
    When Alex types "Redirecting before dispatch" into the "#tracking-input" textbox
    And Alex clicks the Submit button
    Then the message "the label carries the new address" is shown successfully

  Scenario: Redirecting after dispatch
    Given the parcel is out for delivery during a busy period
    And the system is running
    And the test data for "Redirecting after dispatch" is loaded
    And the user is registered
    And the user is logged in
    And the redirecting after dispatch page is ready
    When Alex requests a new address during a busy period
    Then the change is rejected as too late during a busy period
    And the audit log is updated

  Scenario: Overweight parcel
    Given a parcel weighs 31 kg during a busy period
    When Alex requests standard delivery during a busy period
    Then the overweight parcel process works correctly

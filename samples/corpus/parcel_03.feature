Feature: Parcel delivery 3

  Scenario: Delivering to a neighbour
    Given Alex allows delivery to a neighbour at the weekend
    When nobody answers at the address at the weekend
    Then the parcel is left with the neighbour at the weekend

  Scenario: Redirecting before dispatch
    Given the parcel is still at the depot at the weekend
    When Alex changes the delivery address at the weekend
    Then the redirecting before dispatch process works correctly

  Scenario: Redirecting after dispatch
    Given the parcel is out for delivery at the weekend
    When Alex requests a new address at the weekend
    And the staff member approves the redirecting after dispatch request
    Then the change is rejected as too late at the weekend

  Scenario: Overweight parcel
    Given a parcel weighs 31 kg at the weekend
    And the system is running
    And the test data for "Overweight parcel" is loaded
    And the user is registered
    And the user is logged in
    And the overweight parcel page is ready
    When Alex requests standard delivery at the weekend
    Then Alex is offered the freight service instead at the weekend
    And the audit log is updated

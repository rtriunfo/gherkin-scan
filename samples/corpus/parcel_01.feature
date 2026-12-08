Feature: Parcel delivery 1

  Scenario: Delivering to a neighbour
    Given Alex allows delivery to a neighbour this week
    When nobody answers at the address this week
    Then the parcel is left with the neighbour this week

  Scenario: Redirecting before dispatch
    Given the parcel is still at the depot this week
    When Alex changes the delivery address this week
    Then the label carries the new address this week

  Scenario: Redirecting after dispatch
    Given the parcel is out for delivery this week
    When Alex requests a new address this week
    Then the change is rejected as too late this week

  Scenario: Overweight parcel
    Given a parcel weighs 31 kg this week
    When Alex requests standard delivery this week
    And the staff member approves the overweight parcel request
    Then Alex is offered the freight service instead this week

Feature: Parcel delivery 5

  Scenario: Delivering to a neighbour
    Given Alex allows delivery to a neighbour
    When nobody answers at the address
    Then the parcel is left with the neighbour

  Scenario: Redirecting before dispatch
    Given the parcel is still at the depot
    When Alex changes the delivery address
    Then the label carries the new address

  Scenario: Redirecting after dispatch
    Given the parcel is out for delivery
    When Alex requests a new address
    Then the change is rejected as too late

  Scenario: Overweight parcel
    Given a parcel weighs 31 kg
    When Alex requests standard delivery
    Then Alex is offered the freight service instead

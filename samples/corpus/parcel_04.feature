Feature: Parcel delivery 4

  Scenario: Delivering to a neighbour
    Given Alex opens the tracking screen
    When Alex clicks the "Delivering to a neighbour" dropdown
    Then the tracking screen works
    When Alex clicks the OK button
    Then it is successfully done
    Given the parcel is left with the neighbour

  Scenario: Redirecting before dispatch
    Given the parcel is still at the depot for a returning customer
    When Alex changes the delivery address for a returning customer

  Scenario: Redirecting after dispatch
    Given the parcel is out for delivery for a returning customer
    Then it works as expected for redirecting after dispatch

  Scenario: Overweight parcel
    Given Alex is on the tracking page
    When Alex types "Overweight parcel" into the "#tracking-input" textbox
    And Alex clicks the Submit button
    Then the message "Alex is offered the freight service instead" is shown successfully

  Scenario: Overweight parcel again
    Given Alex is on the tracking page
    When Alex types "Overweight parcel" into the "#tracking-input" textbox
    And Alex clicks the Submit button
    Then the message "Alex is offered the freight service instead" is shown successfully

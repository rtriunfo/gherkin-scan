Feature: Class membership 4

  Scenario: Joining a class with space
    Given the spin class has 2 places left
    When Jo books the spin class
    Then Jo appears on the class register

  Scenario: Joining a full class
    Given the yoga class is full
    When Jo books the yoga class
    Then Jo is added to the waiting list

  Scenario: Late cancellation
    Given the class starts in 30 minutes
    When Jo cancels the booking
    Then Jo loses one class credit

  Scenario: Frozen membership
    Given the membership of Jo is frozen
    When Jo books any class
    Then the booking is blocked until the freeze ends

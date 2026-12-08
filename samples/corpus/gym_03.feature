Feature: Class membership 3

  Scenario: Joining a class with space
    Given the spin class has 2 places left this week
    When Jo books the spin class this week
    Then Jo appears on the class register this week

  Scenario: Joining a full class
    Given the yoga class is full this week
    When Jo books the yoga class this week
    Then Jo is added to the waiting list this week

  Scenario: Late cancellation
    Given the class starts in 30 minutes this week
    When Jo cancels the booking this week
    Then Jo loses one class credit this week

  Scenario: Frozen membership
    Given the membership of Jo is frozen this week
    When Jo books any class this week
    And the staff member approves the frozen membership request
    Then the booking is blocked until the freeze ends this week

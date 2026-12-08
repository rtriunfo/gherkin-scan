Feature: Room reservations 5

  Scenario: Reserving a double room
    Given a double room is free on 3 May this week
    When Mina reserves it for one night this week
    Then a confirmed reservation is issued to Mina this week

  Scenario: No rooms left
    Given the hotel is fully booked on 4 May this week
    When Mina searches for that date this week
    Then no rooms are offered for 4 May this week

  Scenario: Early check out
    Given Mina has paid for 3 nights this week
    When Mina leaves after 2 nights this week
    Then one night is credited back this week

  Scenario: Cancelling inside 24 hours
    Given arrival is 12 hours away this week
    When Mina cancels the reservation this week
    And the staff member approves the cancelling inside 24 hours request
    Then the first night is charged this week

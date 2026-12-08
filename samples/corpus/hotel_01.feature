Feature: Room reservations 1

  Scenario: Reserving a double room
    Given a double room is free on 3 May
    When Mina reserves it for one night
    Then a confirmed reservation is issued to Mina

  Scenario: No rooms left
    Given the hotel is fully booked on 4 May
    When Mina searches for that date
    Then no rooms are offered for 4 May

  Scenario: Early check out
    Given Mina has paid for 3 nights
    When Mina leaves after 2 nights
    Then one night is credited back

  Scenario: Cancelling inside 24 hours
    Given arrival is 12 hours away
    When Mina cancels the reservation
    Then the first night is charged

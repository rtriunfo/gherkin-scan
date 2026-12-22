Feature: Delivery

  Background:
    Given a paid order

  @delay:1200
  Scenario: Booking a delivery slot
    When the customer books Tuesday morning
    Then the order is due on Tuesday before noon

  @delay:60
  Scenario: Tracking a parcel
    When the courier scans the parcel
    Then tracking works

  @ignore
  Scenario: Delivery by drone
    When the customer picks drone delivery
    Then a landing spot is requested

  Rule: Slots can be changed until the day before

    @delay:350
    Scenario: Changing a slot in time
      Given a slot booked for next week
      When the customer moves it by one day
      And the customer adds a note for the driver
      Then the slot and note are both saved

    @delay:45
    Scenario: Changing a slot too late
      Given a slot booked for today
      When the customer tries to move it
      Then the change is refused because the van has left

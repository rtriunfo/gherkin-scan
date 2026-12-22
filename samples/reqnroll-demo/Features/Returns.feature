Feature: Returns

  @delay:70
  Scenario: Returning an unopened item
    Given an unopened kettle bought 10 days ago
    When the customer returns it
    Then the full price is refunded

  @delay:80
  Scenario: Returning a worn item
    Given shoes worn outdoors
    When the customer returns them
    Then the return is handled correctly

  @delay:450
  Scenario: Refund to the original card
    Given an accepted return paid by card
    When the refund is issued
    Then the card is credited within 5 days
    When the bank rejects the credit
    Then store credit is offered

  @delay:25
  Scenario: Return label
    Given an accepted return
    Then a prepaid label is emailed

  @delay:35 @demo-fails
  Scenario: Return after the deadline
    Given a lamp bought 45 days ago
    When the customer asks to return it
    Then the request is refused as past the 30 day limit

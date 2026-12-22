Feature: Checkout

  @delay:1800
  Scenario: Paying by card
    Given a basket worth 25.00
    When the customer enters valid card details
    And the customer confirms the payment
    Then an order for 25.00 is created

  @delay:400
  Scenario: Card is declined
    Given a card with no available funds
    When the customer pays with that card
    Then the payment is refused with reason "Insufficient funds"

  @delay:50 @demo-fails
  Scenario: Paying with a gift card
    Given a gift card holding 30.00
    When the customer spends 12.00 from it
    Then the gift card balance is 18.00

  @delay:30
  Scenario: Signed-out customer is asked to sign in
    Given a signed-out visitor at the checkout
    When they choose express payment
    Then the prompt appears as expected

  Scenario Outline: Surcharge by payment method
    Given an order paid by <method>
    When the invoice is issued
    Then the surcharge on it is <surcharge>

    @delay:200
    Examples: Without surcharge
      | method | surcharge |
      | debit  | 0.00      |

    @delay:300
    Examples: With surcharge
      | method  | surcharge |
      | invoice | 2.50      |

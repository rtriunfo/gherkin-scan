Feature: Basket

  @delay:20
  Scenario: Adding an item updates the total
    Given an empty basket
    When the customer adds a mug priced 8.00
    Then the basket total is 8.00

  @delay:30
  Scenario: Removing the last item empties the basket
    Given a basket holding one mug
    When the customer removes the mug
    Then the basket works

  @delay:250
  Scenario: Applying a discount code
    Given a basket worth 40.00
    When the customer clicks the discount button
    Then the total falls to 36.00

  Scenario Outline: Quantity limit per product
    Given a product limited to <limit> per order
    When the customer asks for <asked> of it
    Then <allowed> are placed in the basket

    @delay:40
    Examples:
      | limit | asked | allowed |
      | 5     | 4     | 4       |
      | 5     | 5     | 5       |
      | 5     | 6     | 5       |

  @delay:30
  Scenario: Signed-out customer is asked to sign in
    Given a signed-out customer with a saved basket
    When they open the saved basket
    Then they are asked to sign in

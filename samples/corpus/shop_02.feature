Feature: Checkout discounts 2

  Scenario: Free delivery threshold
    Given the basket of Lee totals 50 pounds
    When Lee checks out
    Then delivery costs nothing

  Scenario: Expired voucher
    Given the voucher "SPRING" expired yesterday
    When Lee applies "SPRING"
    Then the total is unchanged and the expiry is explained

  Scenario: Out of stock item
    Given the last kettle has just been sold
    When Lee tries to buy a kettle
    Then the order excludes the kettle

  Scenario: Member discount
    Given Lee is a member
    When Lee buys an item priced at 20 pounds
    Then Lee pays 18 pounds

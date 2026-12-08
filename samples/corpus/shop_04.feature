Feature: Checkout discounts 4

  Scenario: Free delivery threshold
    Given the basket of Lee totals 50 pounds this week
    When Lee checks out this week
    Then delivery costs nothing this week

  Scenario: Expired voucher
    Given the voucher "SPRING" expired yesterday this week
    When Lee applies "SPRING" this week
    Then the total is unchanged and the expiry is explained this week

  Scenario: Out of stock item
    Given the last kettle has just been sold this week
    When Lee tries to buy a kettle this week
    Then the order excludes the kettle this week

  Scenario: Member discount
    Given Lee is a member this week
    When Lee buys an item priced at 20 pounds this week
    And the staff member approves the member discount request
    Then Lee pays 18 pounds this week

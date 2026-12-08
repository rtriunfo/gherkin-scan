Feature: Checkout discounts 3

  Scenario: Free delivery threshold
    Given the basket of Lee totals 50 pounds at the weekend
    When Lee checks out at the weekend
    Then delivery costs nothing at the weekend

  Scenario: Expired voucher
    Given the voucher "SPRING" expired yesterday at the weekend
    When Lee applies "SPRING" at the weekend
    Then the expired voucher process works correctly

  Scenario: Out of stock item
    Given the last kettle has just been sold at the weekend
    When Lee tries to buy a kettle at the weekend
    And the staff member approves the out of stock item request
    Then the order excludes the kettle at the weekend

  Scenario: Member discount
    Given Lee is a member at the weekend
    And the system is running
    And the test data for "Member discount" is loaded
    And the user is registered
    And the user is logged in
    And the member discount page is ready
    When Lee buys an item priced at 20 pounds at the weekend
    Then Lee pays 18 pounds at the weekend
    And the audit log is updated

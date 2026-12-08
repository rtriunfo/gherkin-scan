Feature: Checkout discounts 1

  Scenario: Free delivery threshold
    Given Lee is on the basket page
    When Lee types "Free delivery threshold" into the "#basket-input" textbox
    And Lee clicks the Submit button
    Then the message "delivery costs nothing" is shown successfully

  Scenario: Expired voucher
    Given Lee is on the basket page
    When Lee types "Expired voucher" into the "#basket-input" textbox
    And Lee clicks the Submit button
    Then the message "the total is unchanged and the expiry is explained" is shown successfully

  Scenario: Out of stock item
    Given the last kettle has just been sold during a busy period
    And the system is running
    And the test data for "Out of stock item" is loaded
    And the user is registered
    And the user is logged in
    And the out of stock item page is ready
    When Lee tries to buy a kettle during a busy period
    Then the order excludes the kettle during a busy period
    And the audit log is updated

  Scenario: Member discount
    Given Lee is a member during a busy period
    When Lee buys an item priced at 20 pounds during a busy period
    Then the member discount process works correctly

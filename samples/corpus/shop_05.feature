Feature: Checkout discounts 5

  Scenario: Free delivery threshold
    Given Lee opens the basket screen
    When Lee clicks the "Free delivery threshold" dropdown
    Then the basket screen works
    When Lee clicks the OK button
    Then it is successfully done
    Given delivery costs nothing

  Scenario: Expired voucher
    Given the voucher "SPRING" expired yesterday for a returning customer
    When Lee applies "SPRING" for a returning customer

  Scenario: Out of stock item
    Given the last kettle has just been sold for a returning customer
    Then it works as expected for out of stock item

  Scenario: Member discount
    Given Lee is on the basket page
    When Lee types "Member discount" into the "#basket-input" textbox
    And Lee clicks the Submit button
    Then the message "Lee pays 18 pounds" is shown successfully

  Scenario: Member discount again
    Given Lee is on the basket page
    When Lee types "Member discount" into the "#basket-input" textbox
    And Lee clicks the Submit button
    Then the message "Lee pays 18 pounds" is shown successfully

Feature: Book loans 3

  Scenario: Borrowing an available book
    Given Priya opens the loans screen
    When Priya clicks the "Borrowing an available book" dropdown
    Then the loans screen works
    When Priya clicks the OK button
    Then it is successfully done
    Given "Dune" is on loan to Priya for 21 days

  Scenario: Loan limit reached
    Given Priya already has 6 books on loan for a returning customer
    When Priya asks to borrow another book for a returning customer

  Scenario: Returning a late book
    Given Priya has a book that is 3 days overdue for a returning customer
    Then it works as expected for returning a late book

  Scenario: Reserving a loaned book
    Given Priya is on the loans page
    When Priya types "Reserving a loaned book" into the "#loans-input" textbox
    And Priya clicks the Submit button
    Then the message "Priya is first in the queue for Emma" is shown successfully

  Scenario: Reserving a loaned book again
    Given Priya is on the loans page
    When Priya types "Reserving a loaned book" into the "#loans-input" textbox
    And Priya clicks the Submit button
    Then the message "Priya is first in the queue for Emma" is shown successfully

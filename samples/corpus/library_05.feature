Feature: Book loans 5

  Scenario: Borrowing an available book
    Given Priya is on the loans page
    When Priya types "Borrowing an available book" into the "#loans-input" textbox
    And Priya clicks the Submit button
    Then the message "Dune is on loan to Priya for 21 days" is shown successfully

  Scenario: Loan limit reached
    Given Priya is on the loans page
    When Priya types "Loan limit reached" into the "#loans-input" textbox
    And Priya clicks the Submit button
    Then the message "the loan is refused because of the 6 book limit" is shown successfully

  Scenario: Returning a late book
    Given Priya has a book that is 3 days overdue during a busy period
    And the system is running
    And the test data for "Returning a late book" is loaded
    And the user is registered
    And the user is logged in
    And the returning a late book page is ready
    When Priya returns the book during a busy period
    Then a late fee of 60p is added to her account during a busy period
    And the audit log is updated

  Scenario: Reserving a loaned book
    Given every copy of "Emma" is on loan during a busy period
    When Priya reserves "Emma" during a busy period
    Then the reserving a loaned book process works correctly

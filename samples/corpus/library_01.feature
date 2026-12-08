Feature: Book loans 1

  Scenario: Borrowing an available book
    Given a copy of "Dune" is on the shelf at the weekend
    When Priya borrows "Dune" at the weekend
    Then "Dune" is on loan to Priya for 21 days at the weekend

  Scenario: Loan limit reached
    Given Priya already has 6 books on loan at the weekend
    When Priya asks to borrow another book at the weekend
    Then the loan limit reached process works correctly

  Scenario: Returning a late book
    Given Priya has a book that is 3 days overdue at the weekend
    When Priya returns the book at the weekend
    And the staff member approves the returning a late book request
    Then a late fee of 60p is added to her account at the weekend

  Scenario: Reserving a loaned book
    Given every copy of "Emma" is on loan at the weekend
    And the system is running
    And the test data for "Reserving a loaned book" is loaded
    And the user is registered
    And the user is logged in
    And the reserving a loaned book page is ready
    When Priya reserves "Emma" at the weekend
    Then Priya is first in the queue for "Emma" at the weekend
    And the audit log is updated

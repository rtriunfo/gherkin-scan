Feature: Book loans 2

  Scenario: Borrowing an available book
    Given a copy of "Dune" is on the shelf
    When Priya borrows "Dune"
    Then "Dune" is on loan to Priya for 21 days

  Scenario: Loan limit reached
    Given Priya already has 6 books on loan
    When Priya asks to borrow another book
    Then the loan is refused because of the 6 book limit

  Scenario: Returning a late book
    Given Priya has a book that is 3 days overdue
    When Priya returns the book
    Then a late fee of 60p is added to her account

  Scenario: Reserving a loaned book
    Given every copy of "Emma" is on loan
    When Priya reserves "Emma"
    Then Priya is first in the queue for "Emma"

Feature: Book loans 4

  Scenario: Borrowing an available book
    Given a copy of "Dune" is on the shelf this week
    When Priya borrows "Dune" this week
    Then "Dune" is on loan to Priya for 21 days this week

  Scenario: Loan limit reached
    Given Priya already has 6 books on loan this week
    When Priya asks to borrow another book this week
    Then the loan is refused because of the 6 book limit this week

  Scenario: Returning a late book
    Given Priya has a book that is 3 days overdue this week
    When Priya returns the book this week
    Then a late fee of 60p is added to her account this week

  Scenario: Reserving a loaned book
    Given every copy of "Emma" is on loan this week
    When Priya reserves "Emma" this week
    And the staff member approves the reserving a loaned book request
    Then Priya is first in the queue for "Emma" this week

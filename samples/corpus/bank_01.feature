Feature: Cash withdrawal

  Background:
    Given the account is open

  Rule: Withdrawals cannot exceed the balance

    Scenario Outline: Withdrawal against balance
      Given the balance is <balance> pounds
      When <amount> pounds is requested
      Then the request is <decision>

      Examples:
        | balance | amount | decision |
        | 100     | 100    | approved |
        | 100     | 101    | declined |
        | 0       | 1      | declined |

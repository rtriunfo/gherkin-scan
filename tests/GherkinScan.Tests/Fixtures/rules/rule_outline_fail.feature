Feature: Rules and outlines are checked like scenarios

  Rule: A rule block

    Background:
      Given a rule-level precondition

    Scenario Outline: Outline missing an outcome
      Given <count> items
      When they are counted

      Examples:
        | count |
        | 1     |
        | 2     |

@feature-tag
Feature: Structure fixture

  Background:
    Given a shared starting point

  Scenario: First step continues from the Background
    And another precondition
    When something is done
    * a second action
    Then an outcome
    But not another outcome

  @rule-tag
  Rule: A business rule

    Background:
      Given a rule-level precondition

    @scenario-tag
    Scenario Outline: Outline with examples
      Given <count> items
      When they are counted
      Then the total is <count>

      @examples-tag
      Examples:
        | count |
        | 1     |
        | 2     |

    Scenario Outline: Outline without examples
      Given nothing
      When nothing happens
      Then nothing changes

@scan-ignore:GS001
Feature: Suppressions

  Scenario: Feature-level tag hides GS001
    Given a basket
    When it is checked out

  @scan-ignore:GS003,GS005
  Scenario: One tag can name several rules
    Given step 1
    And step 2
    And step 3
    And step 4
    And step 5
    When step 6
    And step 7
    Then step 8
    And step 9

  @scan-ignore:gs004
  Scenario: Rule IDs in tags are case-insensitive
    Given a basket
    When it is checked out
    Then an order is created
    Given a second basket

  Scenario Outline: Examples tags have no effect
    Given <count> items
    When one is added
    And one is removed
    Then the basket has <count> items

    @scan-ignore:GS003
    Examples:
      | count |
      | 1     |

  @scan-ignore:GS003
  Rule: Rule-level tag

    Scenario: Two actions under the rule
      Given a basket
      When an item is added
      And the basket is checked out
      Then an order is created

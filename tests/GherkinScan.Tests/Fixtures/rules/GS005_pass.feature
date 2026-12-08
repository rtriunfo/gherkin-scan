Feature: GS005 pass

  Background:
    Given background 1
    And background 2
    And background 3

  Scenario: Eight own steps; Background does not count
    Given step 1
    And step 2
    And step 3
    And step 4
    And step 5
    And step 6
    When step 7
    Then step 8

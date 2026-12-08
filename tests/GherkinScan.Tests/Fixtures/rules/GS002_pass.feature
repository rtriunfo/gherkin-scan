Feature: GS002 pass

  Background:
    When the shop opens

  Scenario: Action only in the Background still counts
    Given a basket with one item
    Then the basket total is 5 pounds

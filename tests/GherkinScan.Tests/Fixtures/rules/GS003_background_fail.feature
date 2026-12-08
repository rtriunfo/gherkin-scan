Feature: GS003 counts Background actions

  Background:
    When the customer logs in

  Scenario: One action here plus one in the Background
    Given a basket with one item
    When the basket is checked out
    Then an order is created

Feature: GS008 fail

  Scenario: Original
    Given a basket with 3 items
    When the "SAVE10" coupon is applied
    Then the total is 27 pounds

  Scenario: Same steps, different values
    Given a basket with 5 items
    When the "HALF" coupon is applied
    Then the total is 45 pounds

  Scenario Outline: Same steps with placeholders
    Given a basket with <count> items
    When the "<code>" coupon is applied
    Then the total is <total> pounds

    Examples:
      | count | code | total |
      | 1     | X    | 9     |

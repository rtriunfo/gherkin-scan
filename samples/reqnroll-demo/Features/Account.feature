Feature: Account

  @delay:1500
  Scenario: Registering a new customer
    Given a visitor without an account
    And their name is Ada
    And their email is confirmed
    And their postcode is known
    And their phone number is known
    And they accept the terms
    And they decline marketing emails
    When they register
    Then an account exists for Ada

  @delay:55
  Scenario: Changing the email address
    Given a registered customer
    When they press the save button
    Then a confirmation email is sent to the new address

  @delay:40
  Scenario: Signing in with a wrong password
    Given a registered customer with 2 failed attempts
    When they give a wrong password again
    Then the account is locked for 15 minutes

  @ignore
  Scenario: Signing in with a passkey
    Given a customer with a passkey
    When they sign in
    Then it works

  Scenario Outline: Password strength
    When a visitor proposes the password "<password>"
    Then it is rated <rating>

    @delay:15
    Examples:
      | password             | rating |
      | cat                  | weak   |
      | correct-horse-staple | strong |

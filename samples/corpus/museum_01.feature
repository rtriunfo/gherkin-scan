Feature: Exhibit loans

  Scenario: Cataloguing a historic button
    Given a brass button from 1815 has been donated
    When the curator catalogues it
    Then the button has an accession number

  Scenario: Lending works of art
    Given two works are requested by another museum
    When the loan is approved
    Then both works are marked as off site

Feature: Appointment reminders

  @scan-ignore:GS003
  Scenario: Rescheduling twice
    Given an appointment on Monday
    When it is moved to Tuesday
    And it is moved to Friday
    Then one reminder is queued for Friday

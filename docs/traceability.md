# Таблиця простежуваності

«Історія Jira → тест-кейси → автотести → результат». Результат — запуск `dotnet test ParkUITest.sln`: **Passed: 61, Failed: 0**.

Скорочення: `ST` = SessionTimerTests, `SN` = SessionNotificationServiceTests, `SF` = SessionNotificationFailureTests, `SE` = SessionNotificationExtensionTests, `PF` = ParkingFeeTests, `BT` = BookingTimerTests, `PS` = ParkingSpotTests, `FT` = SpotFilterTests, `PR` = ParkingRepositoryTests, `BI` = BookingServiceIntegrationTests, `EC` = ParkingEdgeCaseTests.

| Історія | Тест-кейс | Автотести | Тип | Результат |
|---|---|---|---|---|
| PLTSP-5 | TC-01, TC-02 | `FT.FindFree_EvFilter_ReturnsOnlyFreeEvSpots` | модульний | Passed |
| PLTSP-5 | TC-03 | `FT.FindFree_AllSpotsOfTypeOccupied_ReturnsEmptyList` | модульний | Passed |
| PLTSP-5 | TC-04 | `FT.FindFree_NoSpots_ReturnsEmptyListWithoutException` | модульний | Passed |
| PLTSP-6 | TC-05 | `PS.StartMaintenance_FreeSpot_ChangesStatusToMaintenance`, `PR.UpdateSpot_StatusChanged_IsPersisted` | модульний, інтеграційний | Passed |
| PLTSP-6 | TC-06 | `PS.Reserve_SpotUnderMaintenance_ThrowsNotAvailable`, `FT.FindFree_SpotUnderMaintenance_IsExcluded` | модульний | Passed |
| PLTSP-6 | TC-07 | `PS.StartMaintenance_ReservedOrOccupied_Throws` (2 набори), `EC.FinishMaintenance_SpotNotUnderMaintenance_Throws` | модульний | Passed |
| PLTSP-7 | TC-08 | `BT.GetExpiresAt_BookingCreated_ReturnsFifteenMinutesLater`, `BI.BookSpot_FreeSpot_PersistsReservedStatusAndBooking`, `PR.AddBooking_ThenRead_StoresExpirationFifteenMinutesLater` | модульний, наскрізний | Passed |
| PLTSP-7 | TC-09 | `BT.IsActive_ElapsedBoundaries_ReturnsExpected` (0, 899 с), `BI.ReleaseExpired_BeforeFifteenMinutes_KeepsReservation` | модульний, наскрізний | Passed |
| PLTSP-7 | TC-10 | `BT.IsActive_ElapsedBoundaries_ReturnsExpected` (900, 901 с), `BI.ReleaseExpired_AfterFifteenMinutes_FreesSpotAndRemovesBooking`, `PS.ReleaseExpiredReservation_ReservedSpot_BecomesFree` | модульний, наскрізний | Passed |
| PLTSP-7 (баг PLTSP-17) | TC-11 | `PS.Reserve_AlreadyReserved_ThrowsAndKeepsStatus`, `BI.BookSpot_SecondAttempt_ThrowsAndDoesNotDuplicateBooking` | модульний, наскрізний | Passed |
| PLTSP-7 | — | `PR.GetBookingsByPeriod_...SortedByCreationTime`, `PR.DeleteBooking_...`, `PR.AddSpot_...`, `PR.DeleteSpot_...` | інтеграційний | Passed |
| PLTSP-8 | TC-12, TC-13, TC-14 | `PF.Calculate_DurationBoundaries_ReturnsFeeForStartedHours` (7 наборів), `PF.Calculate_FractionalRate_KeepsDecimalPrecision` | модульний | Passed |
| PLTSP-8 | TC-15 | `PF.Calculate_NegativeDuration_ThrowsValidationException` | модульний (виняток) | Passed |
| PLTSP-8 | TC-16 | `PF.Calculate_DurationOverMaximum_ThrowsValidationException` | модульний (виняток) | Passed |
| PLTSP-8 | TC-17 | `PF.Calculate_NonPositiveRate_ThrowsValidationException` (2 набори) | модульний (виняток) | Passed |
| PLTSP-9 | TC-18 | `ST.GetStatus_RemainingTimeBoundaries_...` (301 с), `SN.CheckAndNotify_MoreThanFiveMinutesLeft_DoesNotNotify` | модульний, mock | Passed |
| PLTSP-9 | TC-19 | `ST.GetStatus_...` (300 с), `SN.CheckAndNotify_FiveMinutesLeft_SendsNotificationExactlyOnce`, `SN.CheckAndNotify_FiveMinutesLeft_MessageContainsSpotNumber` | модульний, mock | Passed |
| PLTSP-9 | TC-20 | `SN.CheckAndNotify_CalledTwiceInWarningWindow_NotifiesOnlyOnce`, `SE.CheckAndNotify_SessionExtended_NotifiesAgainForNewPaidTime` | mock | Passed |
| PLTSP-9 | TC-21 | `ST.GetStatus_...` (0, −1 с), `SN.CheckAndNotify_SessionExpired_DoesNotNotify` | модульний, mock | Passed |
| PLTSP-9 | TC-22 | `SF.CheckAndNotify_NotifierThrows_DoesNotThrowAndReturnsFalse`, `SF.CheckAndNotify_NotifierFailedOnce_RetriesOnNextCheck` | stub | Passed |
| — | — | `BI.BookSpot_UnknownSpot_ThrowsNotFound`, `EC.*` | граничні/негативні, додані для покриття | Passed |

Усі 22 тест-кейси з `docs/test-cases.md` мають щонайменше один автотест.

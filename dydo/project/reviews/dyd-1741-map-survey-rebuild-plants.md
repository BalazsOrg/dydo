---
area: project
type: reference
---

# DYD-3328 - Red-check record

The plants behind [the map and survey rebuild](./dyd-1741-map-survey-rebuild.md). Each plant is one
exact product edit. A driver kept out of the repository applied it, ran the area (or the one class
the plant reaches) through `run_tests.py` under the gate lock and the 8G cap, listed the rows that
failed, and restored the bytes by hash. Round 1 ran on the working tree over `ffa19b125`; round 2
(the `b` and `c` plants and M15b) over `419bdb38e`. RED: the rows of that behaviour failed for its
reason. PARTIAL: they did, but a row the driver also expected stayed green, and the record explains
why. BUILD: the plant did not compile, and its `b` or `c` form stands in for it.

| Plant | What it breaks | Result | Rows red |
|---|---|---|---|
| M01 | an empty or blank key counts as a key | RED | WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest, WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall |
| M02 | (build error: nullable flow) | BUILD CS8604 | - |
| M03 | help loses the export line | RED | WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall |
| M04 | help loses the settings path | RED | WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall |
| M05 | help saves the key for the process only | RED | WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall |
| M06 | --no-browser ignored. PARTIAL: the driver also expected `AnythingButGet`, which never reads the opener; the no-browser row is red | PARTIAL | WithAKey_ItServesLocalhost_PrintsTheUrl_AndRunsUntilCtrlC |
| M07 | the browser is never opened | RED | WithoutNoBrowser_ItOpensTheServedUrl |
| M08 | the wrong opener runs | RED | WithoutNoBrowser_ItOpensTheServedUrl |
| M09 | the opener gets the host, not the URL | RED | WithoutNoBrowser_ItOpensTheServedUrl |
| M10 | the key is printed | RED | WithAKey_ItServesLocalhost_PrintsTheUrl_AndRunsUntilCtrlC |
| M11 | Ctrl+C exits 2 | RED | WithAKey_ItServesLocalhost_PrintsTheUrl_AndRunsUntilCtrlC, WithoutNoBrowser_ItOpensTheServedUrl |
| M12 | any method but TRACE is answered | RED | AnythingButGet_IsRefused_AndNeverReachesLinear |
| M13 | a missing file answers 200 | RED | AnUnknownPath_IsNotFound_WithoutReadingLinear |
| M14 | an unknown API route answers 200 | RED | AnUnknownPath_IsNotFound_WithoutReadingLinear |
| M15 | control: unpromised wording of the not-built page | GREEN | - |
| M16 | the not-built page stops saying so | RED | TheRootPage_AndHelp_AgreeOnWhetherTheViewerIsBuilt |
| M17 | help stops saying the viewer is not built | RED | TheRootPage_AndHelp_AgreeOnWhetherTheViewerIsBuilt |
| M18 | the bind retry reuses the failed listener (the original bug) | RED | APortTakenBetweenProbeAndBind_IsRetriedOnAnother |
| M19 | (build error: orphaned constant) | BUILD IDE0051 | - |
| A01 | only the first page of any list is read | RED | EveryIssue_IsRead_AcrossPages, Projects_ListTheTeamsProjects_AcrossPages_WithStatusAndDates, Teams_ListsEveryTeam_AcrossPages, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage |
| A02 | a Project's status type is its name | RED | Projects_ListTheTeamsProjects_AcrossPages_WithStatusAndDates |
| A03 | targetDate reads completedAt | RED | Projects_ListTheTeamsProjects_AcrossPages_WithStatusAndDates |
| A04 | projects ignore the team asked for | RED | Projects_ListTheTeamsProjects_AcrossPages_WithStatusAndDates |
| A05 | an empty parameter is accepted | RED | AMissingParameter_Is400_WithoutReadingLinear |
| A06 | a missing parameter is accepted | RED | AMissingParameter_Is400_WithoutReadingLinear |
| A07 | Linear lacking a team or Project is linear_error. PARTIAL: the driver also expected the survey's unknown-Project row, but the survey exits 2 naming the Project either way, as the spec allows | PARTIAL | ATeamOrProjectLinearLacks_IsNotFound, AnOverflowingIssueGoneMidRead_IsNotFound |
| A08 | 'Entity not found' is linear_error | RED | ATeamOrProjectLinearLacks_IsNotFound |
| A09 | /api/graph serves the saved map | RED | AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt, Graph_ReadsLinearAfresh_OnEveryRequest, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap |
| A10 | the key goes as Bearer | RED | ASurvey_OnlyReads_Once_AndWritesNothing, EveryLinearRequest_CarriesTheKeyBare_AsAQuery |
| A11 | an HTTP failure message carries the key | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey, ALinearFailure_Exits2_NamingIt |
| A12 | an auth error is not linear_auth | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey, ALinearFailure_Exits2_NamingIt |
| A13 | RATELIMITED is not linear_rate_limited | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey, ALinearFailure_Exits2_NamingIt |
| A14 | HTTP 429 is not a rate limit | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey |
| A15 | the status is read before errors[] | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey, ALinearFailure_Exits2_NamingIt |
| A16 | a non-JSON body throws | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey |
| A17 | an unexpected shape (KeyNotFound) escapes | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey |
| A18 | an unexpected shape (InvalidOperation) escapes | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey |
| A19 | an unreachable Linear escapes | RED | ALinearFailure_Exits2_NamingIt, AnUnreachableLinear_IsALinearError |
| A20 | any other error is linear_auth | RED | ALinearFailure_AnswersOneErrorCode_WithoutTheKey |
| G01 | an archived Project issue is kept | RED | AnArchivedIssue_IsExcluded_WithEveryRelationTouchingIt |
| G02 | an archived far end is kept | RED | AnArchivedBlocker_IsNoBlocker, AnArchivedIssue_IsExcluded_WithEveryRelationTouchingIt |
| G03 | duplicate relations are kept | RED | OnlyBlocksAndRelated_AreKept_OnceEach |
| G04 | related relations are dropped | RED | FarEndsOutsideTheProject_AreExternal_WithTheirProjectOrNone, OnlyBlocksAndRelated_AreKept_OnceEach, RelationsPastTheFirstPage_AreReadUntilBothListsEnd |
| G05 | a relation seen from both ends is kept twice | RED | AResolvedBlocker_KeepsItsBlocksRelation, OnlyBlocksAndRelated_AreKept_OnceEach |
| G06 | every far end is external, again | RED | AnIssueThatIsNotFree_IsNotUnblocked, AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once, FarEndsOutsideTheProject_AreExternal_WithTheirProjectOrNone, Findings_AreSortedByKind_ThenByKey, OnlyBlocksAndRelated_AreKept_OnceEach, Pickable_IsTheMapsRule_MinusUnblocked, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| G07 | incoming relations point the wrong way | RED | AResolvedBlocker_KeepsItsBlocksRelation, AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once, FarEndsOutsideTheProject_AreExternal_WithTheirProjectOrNone, Findings_AreSortedByKind_ThenByKey, Pickable_IsTheMapsRule_MinusUnblocked, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| G08 | relation overflow is not followed | RED | ATicketGoneMidRead_IsNamed_NotCalledAnUnknownProject, AnOverflowingIssueGoneMidRead_IsNotFound, RelationsPastTheFirstPage_AreReadUntilBothListsEnd, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage |
| G09 | the incoming cursor is the outgoing one | RED | RelationsPastTheFirstPage_AreReadUntilBothListsEnd |
| G10 | a finished list is paged again (equivalent: its page is empty) | GREEN | - |
| G11 | assignee dropped | RED | AnIssueThatIsNotFree_IsNotUnblocked, EachIssue_CarriesItsFields, Pickable_IsTheMapsRule_MinusUnblocked, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| G12 | parentId is the parent's identifier | RED | EachIssue_CarriesItsFields |
| G13 | (build error: orphaned method) | BUILD IDE0051 | - |
| G14 | project is the team | RED | EachIssue_CarriesItsFields, FarEndsOutsideTheProject_AreExternal_WithTheirProjectOrNone |
| G15 | an issue gone mid-read is not not_found | RED | ATicketGoneMidRead_IsNamed_NotCalledAnUnknownProject, AnOverflowingIssueGoneMidRead_IsNotFound |
| C01 | (build error: unused parameter) | BUILD IDE0060 | - |
| C02 | /api/saved reads Linear first | RED | AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt, AFirstVisit_IsAnExplicitMiss_WithoutReadingLinear, AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart, ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, EachProjectKeyAndEndpoint_HasItsOwnSavedMap, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap, TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid |
| C03 | a fresh map is never saved | RED | AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt, AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart, ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap, TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot, TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid |
| C04 | fetchedAt is not UTC | RED | AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt, AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart, ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap, TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot, TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid |
| C05 | fetchedAt is not the fetch time | RED | AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart |
| C06 | (build error: unused key) | BUILD CS9113 | - |
| C07 | (build error: unused endpoint) | BUILD CS9113 | - |
| C08 | (build error: unused parameter) | BUILD IDE0060 | - |
| C09 | (build error: unused parameter) | BUILD IDE0060 | - |
| C10 | the Project id is not canonical | RED | TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid |
| C11 | the cache path carries the key | RED | TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot |
| C12 | DYDO_MAP_CACHE_DIR ignored | RED | AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap, TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot |
| C13 | a corrupt file throws | RED | ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads |
| C14 | an unreadable file throws | RED | ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads |
| C15 | an unwritable root throws | RED | AFirstVisit_IsAnExplicitMiss_WithoutReadingLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, EachProjectKeyAndEndpoint_HasItsOwnSavedMap |
| C16 | any envelope version is read | RED | AnUnusableCache_IsAMiss_AndAFreshMapStillLoads |
| C17 | same-Project reads not serialised (crude: release without wait) | RED | AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt, AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart, ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, EachProjectKeyAndEndpoint_HasItsOwnSavedMap, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap, TheCache_HoldsTheMap_NeverTheKey_OnlyUnderItsRoot, TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid |
| C18 | a request ignores shutdown | RED | ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear |
| C19 | one gate for all fresh reads (red only through a race in the row, since fixed; C19b replaces it) | RED | ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear |
| C20 | saved reads behind a gate fresh reads never take (equivalent) | GREEN | - |
| S01 | a braced UUID is accepted | RED | AnythingElse_IsAUsageError_BeforeAnyRequest |
| S02 | an upper-case slugId is accepted | RED | AnythingElse_IsAUsageError_BeforeAnyRequest |
| S03 | an 11- or 13-character slugId is accepted | RED | AnythingElse_IsAUsageError_BeforeAnyRequest |
| S04 | any host is accepted | RED | AnythingElse_IsAUsageError_BeforeAnyRequest |
| S05 | any path kind is accepted (no row before the team-URL row) | GREEN | - |
| S06 | a URL slug segment is taken whole | RED | AProjectReference_IsReadAsThatProject |
| S07 | extra arguments are ignored | RED | AnythingElse_IsAUsageError_BeforeAnyRequest |
| S08 | survey prints its own key help | RED | WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest |
| S09 | a blank key counts | RED | WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest |
| S10 | an unknown Project is not named | RED | AnUnknownProject_IsAUsageError_NamingIt |
| S11 | Linear failures escape | RED | ALinearFailure_Exits2_NamingIt, ATicketGoneMidRead_IsNamed_NotCalledAnUnknownProject, AnUnknownProject_IsAUsageError_NamingIt |
| S12 | an unexpected shape escapes | RED | ALinearFailure_Exits2_NamingIt |
| S13 | a ticket gone mid-read is called a Project (the browser row failed through its opener race, since fixed) | RED | ATicketGoneMidRead_IsNamed_NotCalledAnUnknownProject, WithoutNoBrowser_ItOpensTheServedUrl |
| S14 | the header time is not UTC | RED | ARead_Exits0_WithAHeader_AndOneLinePerFinding |
| S15 | the count is off by one | RED | ARead_Exits0_WithAHeader_AndOneLinePerFinding |
| S16 | the header names the Project id | RED | ARead_Exits0_WithAHeader_AndOneLinePerFinding |
| S17 | the finding separator changes | RED | ALinkedIssue_WhoseBlockersInTheGraphAreClosed_IsUnblocked, ARead_Exits0_WithAHeader_AndOneLinePerFinding, AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| S18 | the survey writes a file | RED | ASurvey_OnlyReads_Once_AndWritesNothing |
| S19 | the survey reads twice | RED | ASurvey_OnlyReads_Once_AndWritesNothing, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage |
| S20 | DYD-530 Ctrl+C is reported as Linear not answering | RED | ACancelledRun_PrintsNoDigest, ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear |
| S21 | every priority reads as none | RED | AnOpenQuestion_WithNoPriority_IsListed |
| S22 | the body is not read (equivalent: only the retired ledger kinds read it) | GREEN | - |
| R01 | duplicate is open | RED | AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once |
| R02 | canceled is open | RED | AnIssueThatIsNotFree_IsNotUnblocked, AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once |
| R03 | triage is closed | RED | AnOpenIssue_WhoseEveryBlockerIsClosed_IsUnblocked_Once |
| R04 | no blocker counts as all closed | RED | ARead_Exits0_WithAHeader_AndOneLinePerFinding, AnArchivedBlocker_IsNoBlocker, AnIssueThatIsNotFree_IsNotUnblocked, Findings_AreSortedByKind_ThenByKey, Offers_AreOnlyForCaptainHeldTypes, Pickable_IsTheMapsRule_MinusUnblocked, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage |
| R05 | an assigned issue is unblocked | RED | AnIssueThatIsNotFree_IsNotUnblocked |
| R06 | a closed issue is unblocked | RED | AnIssueThatIsNotFree_IsNotUnblocked |
| R07 | related counts as blocking | RED | AnIssueThatIsNotFree_IsNotUnblocked |
| R08 | (build error: unused parameter) | BUILD IDE0060 | - |
| R09 | linked issues are never unblocked | RED | ALinkedIssue_WhoseBlockersInTheGraphAreClosed_IsUnblocked |
| R10 | pickable keeps unblocked issues | RED | Findings_AreSortedByKind_ThenByKey, Pickable_IsTheMapsRule_MinusUnblocked |
| R11 | pickable takes any state but backlog | RED | Pickable_IsTheMapsRule_MinusUnblocked, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| R12 | pickable takes assigned issues | RED | Pickable_IsTheMapsRule_MinusUnblocked |
| R13 | pickable ignores open blockers | RED | Pickable_IsTheMapsRule_MinusUnblocked, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage |
| R14 | linked issues count as Project issues | RED | ALinkedIssue_WhoseBlockersInTheGraphAreClosed_IsUnblocked, AnOpenQuestion_WithNoPriority_IsListed, Pickable_IsTheMapsRule_MinusUnblocked, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| R15 | triage is uncontracted | RED | Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| R16 | uncontracted takes assigned issues | RED | Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| R17 | uncontracted ignores open blockers | RED | Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| R18 | the uncontracted reason changes | RED | Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| R19 | a prioritised Question is listed | RED | AnOpenQuestion_WithNoPriority_IsListed |
| R20 | a closed Question is listed | RED | AnOpenQuestion_WithNoPriority_IsListed |
| R21 | only a first-label Question counts | RED | AnOpenQuestion_WithNoPriority_IsListed |
| R22 | Review is not offered | RED | Offers_AreOnlyForCaptainHeldTypes |
| R23 | Merge is offered | RED | Offers_AreOnlyForCaptainHeldTypes |
| R24 | a nit is offered | RED | Offers_AreOnlyForCaptainHeldTypes |
| R25 | Type labels match only in one case | RED | Offers_AreOnlyForCaptainHeldTypes |
| R26 | keys sort as text | RED | Findings_AreSortedByKind_ThenByKey |
| R27 | kinds are not sorted | RED | Findings_AreSortedByKind_ThenByKey |
| R28 | (build error: orphaned set) | BUILD IDE0052 | - |
| M02b | the key check never fires | RED | WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest, WithoutAKey_ItPrintsHowToCreateOne_AndExits2BeforeAnyNetworkCall |
| M19b | no bind retry | RED | APortTakenBetweenProbeAndBind_IsRetriedOnAnother |
| G13b | labels dropped | RED | ARead_Exits0_WithAHeader_AndOneLinePerFinding, AnArchivedBlocker_IsNoBlocker, AnOpenQuestion_WithNoPriority_IsListed, EachIssue_CarriesItsFields, Findings_AreSortedByKind_ThenByKey, Offers_AreOnlyForCaptainHeldTypes, Pickable_IsTheMapsRule_MinusUnblocked, TheSurvey_ReadsEveryIssuePage_AndEveryRelationPage, Uncontracted_IsAnUnassignedBacklogIssue_WithNoOpenBlocker |
| C01b | /api/saved always misses | RED | AFailedFetch_KeepsTheSavedMap_AndASuccessfulOne_ReplacesIt, AFreshMap_IsSaved_WithItsUtcTime_AndOutlivesARestart, ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear, SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap, TheSavedMap_IsFound_ByAnySpellingOfTheProjectUuid |
| C06b | the partition ignores the key | RED | EachProjectKeyAndEndpoint_HasItsOwnSavedMap |
| C07b | the partition ignores the endpoint | RED | EachProjectKeyAndEndpoint_HasItsOwnSavedMap |
| C08b | one file for every Project (the envelope check still holds; defence in depth) | GREEN | - |
| C08c | one file for every Project, and no envelope check | RED | AnUnusableCache_IsAMiss_AndAFreshMapStillLoads, EachProjectKeyAndEndpoint_HasItsOwnSavedMap |
| C09b | no envelope Project check | RED | AnUnusableCache_IsAMiss_AndAFreshMapStillLoads |
| C17b | same-Project reads not serialised | RED | SimultaneousReadsOfOneProject_TakeTurns_AndLeaveOneCompleteMap |
| C19b | saved reads wait behind any fresh read | RED | ASavedMap_AnswersWhileAnotherFetchWaits_AndShutdownDoesNotWaitForLinear |
| R08b | a linked issue gets the Project-issue reason | RED | ALinkedIssue_WhoseBlockersInTheGraphAreClosed_IsUnblocked |
| S05b | any path kind is accepted | RED | AnythingElse_IsAUsageError_BeforeAnyRequest |
| R28b | every Type is offered | RED | Offers_AreOnlyForCaptainHeldTypes |
| M15b | control: no-op edit of the not-built page | GREEN | - |

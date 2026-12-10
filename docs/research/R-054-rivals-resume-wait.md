# R-054: Rivals, does Resume wait for an unfinished request

Task: T-147. Date: 2026-12-10. Work in progress.

## Question
R-053's lead: leaving a pause screen first waits for all open background menu requests to
finish, and the matchmaking operation of our Rivals game never finishes. Is that why Resume
does nothing (R-052)? If so, can the request be finished or ended within REQ-054 and
ADR-0009? Then: play to the end and record the reports.

## So far
**The lead holds.** At Resume in Rivals the game enters the wait (`0x5590cc0`, which the
binary names `WaitForServiceRequestToCleanup`) with one request still open, parks the resume
and stays there. The open request is the one the setup screen sent when Ready was pressed, for
`nhl:online:game-setup:matchmaking:custom:start`. In Squad Battles the wait is entered with
nothing open and the resume function runs 41 ms later.

Next: server notifications that could end it.

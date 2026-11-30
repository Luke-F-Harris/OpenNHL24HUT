# R-022: The Blaze login reply and what must follow it

Task: T-058. Date: 2026-11-30. Time spent: 1 session (static reading inside a build task).
Unknowns addressed: U2.

## Question
Which reply does the game need to Authentication `login` (component 1, command 10), what
makes it send Util `postAuth`, and what does it wait for before the local user counts as
logged in?

## Method
Static reading of the 1.60 binary only; the game is not changed. Message layouts with
the tool of R-007 (`.local\research\t034\extract.py`). The game's own name tables give
the notification numbers; its dispatch code gives each notification's message type; the
registration code gives the function that handles it. Working files under
`.local\research\t058\`.

## Evidence

### 1. The reply to `login`
The send routine (`0x77c2dc0`) puts command 10 on the Authentication component. Its
callback (`0x77c3000`):

| Case | What it does |
|---|---|
| Error code not 0 | stores the code, tells its listeners (the failure seen so far) |
| Success | stores the code, then copies four values of the `LoginResponse` into the login data: `SPAM`, `UNDR`, `ANON` and, inside `SESS`, `PAAI`. Nothing else, and no further step is started |

So the reply needs only to be a success. What moves the login on comes separately.

`LoginResponse` (4 fields): `ANON` isAnonymous (bool), `SESS` userLoginInfo
(`UserLoginInfo`), `SPAM` isOfLegalContactAge (bool), `UNDR` isUnderage (bool).

### 2. Notifications of UserSessions (component 30722)
Name table at `0xa7b9a60` (`0x76d3bd0`), dispatch at `0x76d3c30`, handlers registered at
`0x6b78b96` onwards.

| Number | Name | Message type | Handler |
|---|---|---|---|
| 1 | `UserSessionExtendedDataUpdate` | `UserSessionExtendedDataUpdate` | `0x7749bf0` |
| 2 | `UserAdded` | `NotifyUserAdded` | `0x7749d90` |
| 3 | `UserRemoved` | not read | |
| 5 | `UserUpdated` | `UserStatus` | not read |
| 8 | `UserAuthenticated` | `UserSessionLoginInfo` | `0x774a100` |
| 9 | `UserUnauthenticated` | not read to its name | |

Numbers and the types of 1, 2, 5 and 8: confirmed (code).

### 3. `UserAuthenticated` sends `postAuth`
The handler (`0x774a100`) finds or creates the user from the message (it reads the
blaze id `BUID`, the platform data `AIDS`, namespace `NASP`, name `DSNM`, `ALOC`,
`CNTY`), creates the local user for the notification's user index, and sends Util
`postAuth` (command 8, `PostAuthRequest`: `DSUI`, `KEY2`, `UDID`). No check of an earlier
login reply was found in it.

### 4. What completes the login
The `postAuth` callback (`0x7749270`) does nothing on an error. On success it copies
`TELE`, `TICK` and `UROP` and marks the local user. The login is then reported complete
(call at `0x77493f4`) only if the user has "extended data". Extended data is stored
(`0x7748dd0`) by the handlers of `UserAdded` (its `DATA`, for the user named in `USER`)
and `UserSessionExtendedDataUpdate` (for a user already known). If it arrives after the
`postAuth` reply, the local user completes then (`0x7744340`). So the order of `postAuth`
reply and extended data does not matter.

`UserAdded` reads from `USER` (`UserIdentification`): `ID`, `NAME`, `AIDS`, `NASP`,
`ISPP`, `ALOC`, `CNTY`.

## Conclusion
| Question | Answer | Confidence |
|---|---|---|
| Reply to `login` | a success; four values are copied | confirmed (code) |
| What triggers `postAuth` | notification 30722.8 `UserAuthenticated` | confirmed (code) |
| What completes the local user | a successful `postAuth` reply and extended data for the same blaze id (30722.2 or 30722.1) | confirmed (code) |
| Order | reply, `UserAuthenticated`, `UserAdded` works with the code read; the order EA uses is unknown | likely |
| Frame of a notification | kind 2, the number in the command field, message number 0, the request's user index | inferred (a run must show it) |
| Emulator change or patch | none needed | likely |

Unknown:
- Which values EA sends, and which of them the game uses later (session key, namespace,
  locale, telemetry and ticker settings, extended data fields).
- What a session key of 34 characters or more is used for (a branch at `0x774a5e5`); ours
  is shorter.
- Whether other parts of the game wait for `UserUpdated` or further notifications.
- What follows a completed login.

## Consequences
For T-058: answer `login` with `ANON`, `SPAM`, `UNDR` and `SESS.PAAI`; then send
`UserAuthenticated` and `UserAdded` for one local user; answer `postAuth` with `UROP`.

## Not done
- Nothing was run for this finding; the run is T-058's manual step.
- `UserRemoved`, `UserUpdated` and `UserUnauthenticated` handlers were not read.

## Follow-up: the running game (T-058, 2026-11-30)

One run by the agent with the answer of "Consequences": protocol log session
`20261130-172205Z-a520d1`, emulator log `20261130-172208-327Z.log`.

| Observation | Confidence |
|---|---|
| The game takes the login reply and `UserAuthenticated`: it sends `postAuth` about 30 ms later | confirmed |
| The notification framing (kind 2, message number 0, user index 0) is accepted | confirmed |
| After the `postAuth` reply it sends the further requests listed in `docs/protocol.md` | confirmed |
| That the local user completed (so `UserAdded` was processed) | likely: the requests follow; the completion itself is not visible in a log we read |
| The screen stays on "CONNECTING" for over three minutes; circle and cross change nothing; no crash | confirmed |
| What it waits for | unknown |

The strict network report passed and the game folder was unchanged.

Before this change the game showed an error here and returned to the main menu. Now it
does not leave the "CONNECTING" screen, so with the server running the menus cannot be
reached after the title screen.

### Proposed follow-up (approved 2026-11-30: added as T-071)
A spike: by the method of this finding, what the game waits for on that screen, and the
request and reply layouts of the requests listed in `docs/protocol.md`, "Requests after
the login". Then build tasks for the replies it shows are needed.
